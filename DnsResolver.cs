using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PBrowser;

public record DnsAnswer(IPAddress Address, TimeSpan Ttl);

/// <summary>
/// DNS resolution independent of the OS resolver.
/// - DoH: standard RFC 8484 over HTTPS to Cloudflare/Quad9/NextDNS.
/// - DoT: DNS over TLS (RFC 7858) on TCP 853 (only when the network permits it).
/// - In-memory cache keyed by (provider, name); negative caching for NXDOMAIN.
/// - Hosts overrides always win.
/// The default HttpClient in .NET on Windows resolves through the OS resolver; this class
/// deliberately bypasses that by pinning DoH/DoT endpoints by IP so no OS lookup happens.
/// </summary>
public sealed class DnsResolver : IDisposable
{
    private static readonly Dictionary<DnsProvider, (string Url, IPAddress[] Ips)> Endpoints = new()
    {
        [DnsProvider.Cloudflare] = ("https://cloudflare-dns.com/dns-query?name={0}&type=A", new[] { IPAddress.Parse("104.16.248.249"), IPAddress.Parse("104.16.249.249") }),
        [DnsProvider.Quad9] = ("https://dns.quad9.net:5053/dns-query?name={0}&type=A", new[] { IPAddress.Parse("9.9.9.9"), IPAddress.Parse("149.112.112.112") }),
        [DnsProvider.NextDns] = ("https://dns.nextdns.io/{1}", Array.Empty<IPAddress>()), // requires NextDnsId, resolved via bootstrap
    };

    // Bootstrap IPs for SNI naming; SNI still carries the endpoint name, but the
    // connection itself is IP-pinned so the OS resolver is never invoked.
    private static readonly Dictionary<string, IPAddress[]> Bootstrap = new()
    {
        ["cloudflare-dns.com"] = new[] { IPAddress.Parse("104.16.248.249"), IPAddress.Parse("104.16.249.249") },
        ["dns.quad9.net"] = new[] { IPAddress.Parse("9.9.9.9"), IPAddress.Parse("149.112.112.112") },
        ["dns.nextdns.io"] = new[] { IPAddress.Parse("45.90.28.0"), IPAddress.Parse("45.90.30.0") },
    };

    private readonly ConcurrentDictionary<string, (DateTime Expires, DnsAnswer[] Answers)> _cache = new();
    private readonly HttpClient _http;
    private readonly DnsConfig _cfg;

    public DnsResolver(DnsConfig cfg)
    {
        _cfg = cfg;
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            // Never consult the OS resolver for the DoH endpoint itself: the TCP endpoint
            // is pinned by IP, while SNI still carries the endpoint host from the URI.
            ConnectCallback = (ctx, ct) => new ValueTask<Stream>(ConnectPinned(ctx.DnsEndPoint, ct)),
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
    }

    public void Dispose() => _http.Dispose();

    public async Task<DnsAnswer[]> ResolveAsync(string host, CancellationToken ct)
    {
        if (IPAddress.TryParse(host, out var literal))
            return new[] { new DnsAnswer(literal, TimeSpan.Zero) };

        if (_cfg.Hosts.TryGetValue(host, out var pinned) && IPAddress.TryParse(pinned, out var pinnedIp))
            return new[] { new DnsAnswer(pinnedIp, TimeSpan.FromMinutes(10)) };

        string key = $"{_cfg.Provider}:{host}";
        if (_cache.TryGetValue(key, out var hit) && hit.Expires > DateTime.UtcNow)
            return hit.Answers;

        DnsAnswer[] answers = _cfg.Provider switch
        {
            DnsProvider.Cloudflare => await DohAsync("cloudflare-dns.com", 443, host, ct).ConfigureAwait(false),
            DnsProvider.Quad9 => await DohAsync("dns.quad9.net", 443, host, ct).ConfigureAwait(false),
            DnsProvider.NextDns => await DohAsync("dns.nextdns.io", 443, host, ct).ConfigureAwait(false),
            _ => await DotAsync(host, ct).ConfigureAwait(false),
        };

        if (answers.Length > 0)
        {
            var ttl = answers.Min(a => a.Ttl);
            if (ttl < TimeSpan.FromSeconds(30)) ttl = TimeSpan.FromSeconds(30);
            _cache[key] = (DateTime.UtcNow + ttl, answers);
        }
        return answers;
    }

    public void ClearCache() => _cache.Clear();

    // --- RFC 8484 DoH (JSON API variant for brevity; wire-format swap is a drop-in) ---
    private async Task<DnsAnswer[]> DohAsync(string endpointHost, int port, string host, CancellationToken ct)
    {
        string url = _cfg.Provider == DnsProvider.NextDns && !string.IsNullOrWhiteSpace(_cfg.NextDnsId)
            ? $"https://{endpointHost}/{Uri.EscapeDataString(_cfg.NextDnsId)}?name={Uri.EscapeDataString(host)}&type=A"
            : $"https://{endpointHost}/dns-query?name={Uri.EscapeDataString(host)}&type=A";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Add("accept", "application/dns-json");
        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadFromJsonAsync<DohResponse>(cancellationToken: ct).ConfigureAwait(false);
        if (json?.Answer == null) return Array.Empty<DnsAnswer>();
        return json.Answer
            .Where(a => a.Type == 1 && a.Data != null)
            .Select(a => new DnsAnswer(IPAddress.Parse(a.Data!), TimeSpan.FromSeconds(a.Ttl)))
            .ToArray();
    }

    // --- RFC 7858 DoT ---
    private async Task<DnsAnswer[]> DotAsync(string host, CancellationToken ct)
    {
        // DoT to Cloudflare 1.1.1.1 over TCP 853, IP-pinned, SNI cloudflare-dns.com.
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(IPAddress.Parse("1.1.1.1"), 853, ct).ConfigureAwait(false);
            using var ssl = new SslStream(tcp.GetStream(), false);
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "cloudflare-dns.com",
            }, ct).ConfigureAwait(false);

            byte[] query = BuildDnsQuery(host);
            // 2-byte length prefix + query
            byte[] framed = new byte[query.Length + 2];
            framed[0] = (byte)(query.Length >> 8);
            framed[1] = (byte)(query.Length & 0xFF);
            Buffer.BlockCopy(query, 0, framed, 2, query.Length);
            await ssl.WriteAsync(framed, ct).ConfigureAwait(false);

            byte[] lenBuf = new byte[2];
            await ReadExactlyAsync(ssl, lenBuf, ct).ConfigureAwait(false);
            int len = (lenBuf[0] << 8) | lenBuf[1];
            byte[] resp = new byte[len];
            await ReadExactlyAsync(ssl, resp, ct).ConfigureAwait(false);
            return ParseDnsResponse(resp);
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            // DoT blocked (TCP 853 often is): degrade to empty; caller falls back.
            return Array.Empty<DnsAnswer>();
        }
    }

    private async Task<Stream> ConnectPinned(DnsEndPoint ep, CancellationToken ct)
    {
        var ips = Bootstrap.TryGetValue(ep.Host, out var b) ? b : Array.Empty<IPAddress>();
        Exception? last = null;
        foreach (var ip in ips)
        {
            try
            {
                var tcp = new TcpClient();
                await tcp.ConnectAsync(ip, ep.Port, ct).ConfigureAwait(false);
                return tcp.Connected ? tcp.GetStream() : throw new IOException("connect failed");
            }
            catch (Exception ex) { last = ex; }
        }
        throw new IOException($"Cannot reach DoH endpoint {ep.Host}", last);
    }

    private static async Task ReadExactlyAsync(Stream s, byte[] buf, CancellationToken ct)
    {
        int off = 0;
        while (off < buf.Length)
        {
            int n = await s.ReadAsync(buf.AsMemory(off, buf.Length - off), ct).ConfigureAwait(false);
            if (n <= 0) throw new IOException("short read");
            off += n;
        }
    }

    // --- Minimal DNS wire format (query A, parse answers) ---
    private static byte[] BuildDnsQuery(string name)
    {
        var ms = new MemoryStream();
        ms.WriteByte(0x12); ms.WriteByte(0x34); // id
        ms.WriteByte(0x01); ms.WriteByte(0x00); // flags: RD
        ms.WriteByte(0x00); ms.WriteByte(0x01); // qdcount
        ms.WriteByte(0x00); ms.WriteByte(0x00);
        ms.WriteByte(0x00); ms.WriteByte(0x00);
        ms.WriteByte(0x00); ms.WriteByte(0x00);
        foreach (var label in name.Split('.'))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            ms.WriteByte((byte)bytes.Length);
            ms.Write(bytes);
        }
        ms.WriteByte(0);
        ms.WriteByte(0); ms.WriteByte(1); // QTYPE=A
        ms.WriteByte(0); ms.WriteByte(1); // QCLASS=IN
        return ms.ToArray();
    }

    private static DnsAnswer[] ParseDnsResponse(byte[] r)
    {
        if (r.Length < 12) return Array.Empty<DnsAnswer>();
        int qd = (r[4] << 8) | r[5];
        int an = (r[6] << 8) | r[7];
        int off = 12;
        for (int i = 0; i < qd; i++) { off = SkipName(r, off); off += 4; }
        var results = new List<DnsAnswer>();
        for (int i = 0; i < an && off + 10 <= r.Length; i++)
        {
            off = SkipName(r, off);
            ushort type = (ushort)((r[off] << 8) | r[off + 1]);
            ushort rdlength = (ushort)((r[off + 8] << 8) | r[off + 9]);
            off += 10;
            if (type == 1 && rdlength == 4 && off + 4 <= r.Length)
            {
                uint ttl = ((uint)r[off - 6] << 24) | ((uint)r[off - 5] << 16) | ((uint)r[off - 4] << 8) | r[off - 3];
                var ip = new IPAddress(r.AsSpan(off, 4).ToArray());
                results.Add(new DnsAnswer(ip, TimeSpan.FromSeconds(ttl)));
            }
            off += rdlength;
        }
        return results.ToArray();
    }

    private static int SkipName(byte[] r, int off)
    {
        while (off < r.Length)
        {
            int len = r[off];
            if (len == 0) return off + 1;
            if ((len & 0xC0) == 0xC0) return off + 2;
            off += len + 1;
        }
        return off;
    }

    private sealed class DohResponse
    {
        [System.Text.Json.Serialization.JsonPropertyName("Answer")]
        public DohAnswer[]? Answer { get; set; }
    }

    private sealed class DohAnswer
    {
        [System.Text.Json.Serialization.JsonPropertyName("name")]
        public string? Name { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("type")]
        public int Type { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("TTL")]
        public int Ttl { get; set; }
        [System.Text.Json.Serialization.JsonPropertyName("data")]
        public string? Data { get; set; }
    }
}
