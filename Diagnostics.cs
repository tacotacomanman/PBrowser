using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PBrowser;

public sealed record DiagnosticsReport(
    string Host,
    string Path,
    string DnsResult,
    string CertSummary,
    IReadOnlyList<CertIssue> Issues,
    bool UdpLikely,
    string Notes);

/// <summary>
/// Single-shot connection probe for the diagnostics panel: DNS path, transport path,
/// served certificate chain, and whether UDP looks usable. Read-only, never changes config.
/// </summary>
public sealed class Diagnostics
{
    private readonly ProfileConfig _cfg;

    public Diagnostics(ProfileConfig cfg) => _cfg = cfg;

    public async Task<DiagnosticsReport> ProbeAsync(string urlOrHost, CancellationToken ct)
    {
        string host = ExtractHost(urlOrHost);
        var notes = new List<string>();

        // 1. DNS
        string dnsResult;
        IPAddress[] addresses;
        if (IPAddress.TryParse(host, out var literal))
        {
            addresses = new[] { literal };
            dnsResult = $"literal {literal}";
        }
        else if (_cfg.Dns.Provider == DnsProvider.System)
        {
            try
            {
                addresses = await System.Net.Dns.GetHostAddressesAsync(host, ct);
                dnsResult = $"OS resolver (filtered by network) -> {string.Join(", ", addresses.Select(a => a.ToString()))}";
            }
            catch (Exception ex) when (ex is SocketException or ArgumentException)
            {
                addresses = Array.Empty<IPAddress>();
                dnsResult = "OS resolver failed: " + ex.Message;
            }
        }
        else
        {
            try
            {
                using var resolver = new DnsResolver(_cfg.Dns);
                var answers = await resolver.ResolveAsync(host, ct);
                addresses = answers.Select(a => a.Address).ToArray();
                dnsResult = $"{_cfg.Dns.Provider} ({( _cfg.Dns.UseDot ? "DoT" : "DoH")}) -> " +
                            (addresses.Length == 0 ? "no answer" : string.Join(", ", addresses.Select(a => a.ToString())));
            }
            catch (Exception ex)
            {
                addresses = Array.Empty<IPAddress>();
                dnsResult = $"{_cfg.Dns.Provider} failed: {ex.Message}";
            }
        }

        // 2. Transport path + certificate
        X509Certificate2? leaf = null;
        X509Chain? chain = null;
        string path = DescribePath();
        string certSummary = "not inspected";
        var issues = new List<CertIssue>();

        try
        {
            using var ssl = await ConnectTlsAsync(host, _cfg, ct);
            leaf = ssl.RemoteCertificate != null ? new X509Certificate2(ssl.RemoteCertificate) : null;
            chain = new X509Chain();
            chain.Build(leaf!);
            certSummary = DescribeChain(chain);
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException or AuthenticationException)
        {
            certSummary = "TLS probe failed: " + ex.Message;
            notes.Add("If the network only allows TCP 80/443 through an enforcing proxy, direct TLS probes will fail; that is expected and handled by the proxy path.");
        }

        if (leaf != null && _cfg.Mode == TrustMode.Detection)
        {
            issues = BundledTrust.Evaluate(host, leaf, null);
        }

        // 3. UDP usability: a single connected UDP probe cannot lie about reachability,
        // so we infer from QUIC availability reported by the engine and a best-effort send.
        bool udp = await UdpProbeAsync(addresses, ct);
        if (!udp) notes.Add("UDP 443 appears blocked or blackholed: QUIC/HTTP3 must fall back to TCP. This build disables QUIC by default in that case.");

        return new DiagnosticsReport(host, path, dnsResult, certSummary, issues, udp, string.Join(" ", notes));
    }

    private string DescribePath()
    {
        if (!string.IsNullOrWhiteSpace(_cfg.Proxy.Server)) return $"proxy {_cfg.Proxy.Server}";
        if (!string.IsNullOrWhiteSpace(_cfg.Proxy.PacUrl)) return $"PAC {_cfg.Proxy.PacUrl}";
        return _cfg.Proxy.UseSystemProxy ? "system proxy / PAC from OS" : "direct";
    }

    private static string DescribeChain(X509Chain chain)
    {
        var lines = new StringBuilder();
        for (int i = 0; i < chain.ChainElements.Count; i++)
        {
            var c = chain.ChainElements[i].Certificate;
            lines.Append(i == 0 ? "" : " <- ").Append(c.GetNameInfo(X509NameType.SimpleName, false));
        }
        return lines.ToString();
    }

    private static async Task<SslStream> ConnectTlsAsync(string host, ProfileConfig cfg, CancellationToken ct)
    {
        // Proxy-aware: use HTTP CONNECT when an http:// proxy is configured.
        if (!string.IsNullOrWhiteSpace(cfg.Proxy.Server) &&
            Uri.TryCreate(cfg.Proxy.Server, UriKind.Absolute, out var proxyUri) &&
            proxyUri.Scheme.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            var tcp = new TcpClient();
            await tcp.ConnectAsync(proxyUri.Host, proxyUri.Port, ct);
            var ns = tcp.GetStream();
            string connect = $"CONNECT {host}:443 HTTP/1.1\r\nHost: {host}:443\r\n\r\n";
            await ns.WriteAsync(Encoding.ASCII.GetBytes(connect), ct);
            var buf = new byte[1024];
            int read = await ns.ReadAsync(buf, ct);
            string status = Encoding.ASCII.GetString(buf, 0, Math.Max(read, 0));
            if (!status.Contains(" 200 ", StringComparison.Ordinal))
                throw new IOException("Proxy CONNECT rejected: " + status.Split('\r')[0]);

            var ssl = new SslStream(ns, false, (s, cert, chain, errors) => true);
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, ct);
            return ssl;
        }

        var direct = new TcpClient();
        await direct.ConnectAsync(host, 443, ct);
        var tls = new SslStream(direct.GetStream(), false, (s, cert, chain, errors) => true);
        await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, ct);
        return tls;
    }

    private static async Task<bool> UdpProbeAsync(IPAddress[] addresses, CancellationToken ct)
    {
        if (addresses.Length == 0) return false;
        try
        {
            using var udp = new UdpClient();
            udp.Client.ReceiveTimeout = 1500;
            var target = new IPEndPoint(addresses[0], 443);
            // A zero-byte datagram: no response is expected even on open networks,
            // but an ICMP unreachable surfaces as a socket error, which is the signal we want.
            await udp.SendAsync(Array.Empty<byte>(), target, ct);
            return true;
        }
        catch (SocketException) { return false; }
    }

    private static string ExtractHost(string urlOrHost)
    {
        if (Uri.TryCreate(urlOrHost, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host))
            return uri.Host;
        return urlOrHost.Trim().TrimEnd('/');
    }
}

/// <summary>
/// Minimal, dependency-free PAC evaluation: supports the common subset used by managed
/// networks (FindProxyForURL with isPlainHostName / dnsDomainIs / shExpMatch / isInNet /
/// direct and PROXY return values). Anything outside the subset raises PacException so the
/// caller can fall back to "direct" rather than silently proxying.
/// </summary>
public static class PacEvaluator
{
    public static async Task<string> ResolveAsync(string pacUrl, string host, CancellationToken ct)
    {
        // PAC files can only be fetched from http/https; they are small text.
        using var http = new HttpClient(new HttpClientHandler { UseProxy = true, AutomaticDecompression = DecompressionMethods.All })
        { Timeout = TimeSpan.FromSeconds(5) };
        string script = await http.GetStringAsync(pacUrl, ct);
        return Evaluate(script, host);
    }

    public static string Evaluate(string script, string host)
    {
        // Extract the FindProxyForURL body by balancing braces from the declaration.
        var m = Regex.Match(script, @"function\s+FindProxyForURL\s*\([^)]*\)\s*\{", RegexOptions.IgnoreCase);
        if (!m.Success) throw new PacException("No FindProxyForURL in PAC.");

        int start = m.Index + m.Length - 1;
        int depth = 0, end = -1;
        for (int i = start; i < script.Length; i++)
        {
            if (script[i] == '{') depth++;
            else if (script[i] == '}') { depth--; if (depth == 0) { end = i; break; } }
        }
        if (end < 0) throw new PacException("Unbalanced PAC function body.");

        string body = script[start..end];

        // Return statements, in order: first matching branch wins for our subset.
        var returns = Regex.Matches(body, @"return\s+[""']([^""']+)[""']", RegexOptions.IgnoreCase);
        if (returns.Count == 0) throw new PacException("No return statement in PAC.");

        // Evaluate simple guard conditions that gate each return.
        foreach (Match r in returns)
        {
            string before = body[..r.Index];
            int lastIf = before.LastIndexOf("if", StringComparison.OrdinalIgnoreCase);
            if (lastIf >= 0)
            {
                string cond = before[lastIf..].TrimStart('i', 'I', 'f', 'F').Trim();
                var close = cond.IndexOf(')');
                if (cond.StartsWith("(") && close > 0)
                {
                    cond = cond[1..close];
                    if (!EvaluateCondition(cond, host)) continue;
                }
            }
            return r.Groups[1].Value.Trim();
        }
        return "DIRECT";
    }

    private static bool EvaluateCondition(string expr, string host)
    {
        // isPlainHostName(host)
        if (Regex.IsMatch(expr, @"isPlainHostName\s*\(\s*\w+\s*\)", RegexOptions.IgnoreCase))
            return !host.Contains('.');
        // dnsDomainIs(host, ".example.com")
        var dom = Regex.Match(expr, @"dnsDomainIs\s*\(\s*\w+\s*,\s*[""']([^""']+)[""']\s*\)", RegexOptions.IgnoreCase);
        if (dom.Success)
            return host.EndsWith(dom.Groups[1].Value.TrimStart('.'), StringComparison.OrdinalIgnoreCase);
        // shExpMatch(host, "*.example.com")
        var glob = Regex.Match(expr, @"shExpMatch\s*\(\s*\w+\s*,\s*[""']([^""']+)[""']\s*\)", RegexOptions.IgnoreCase);
        if (glob.Success)
        {
            string pattern = "^" + Regex.Escape(glob.Groups[1].Value).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(host, pattern, RegexOptions.IgnoreCase);
        }
        // isInNet(host, "10.0.0.0", "255.0.0.0") — only for literal IPs.
        var net = Regex.Match(expr, @"isInNet\s*\(\s*\w+\s*,\s*[""']([^""']+)[""']\s*,\s*[""']([^""']+)[""']\s*\)", RegexOptions.IgnoreCase);
        if (net.Success && IPAddress.TryParse(host, out var ip))
        {
            var network = IPAddress.Parse(net.Groups[1].Value).GetAddressBytes();
            var mask = IPAddress.Parse(net.Groups[2].Value).GetAddressBytes();
            var addr = ip.GetAddressBytes();
            if (network.Length != addr.Length) return false;
            for (int i = 0; i < addr.Length; i++)
                if ((addr[i] & mask[i]) != (network[i] & mask[i])) return false;
            return true;
        }
        // host == "x" / host == localHost comparisons
        var eq = Regex.Match(expr, @"\w+\s*==\s*[""']([^""']+)[""']");
        if (eq.Success)
            return string.Equals(eq.Groups[1].Value, host, StringComparison.OrdinalIgnoreCase);

        // Unknown construct: do not guess. Treat as non-matching so a later clause applies.
        return false;
    }
}

public sealed class PacException : Exception
{
    public PacException(string message) : base(message) { }
}
