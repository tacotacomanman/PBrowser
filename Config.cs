using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PBrowser;

public enum TrustMode
{
    Compatibility,
    Detection
}

public enum DnsProvider
{
    System,
    Cloudflare,
    Quad9,
    NextDns
}

public sealed class DnsConfig
{
    public DnsProvider Provider { get; set; } = DnsProvider.System;

    /// <summary>For NextDNS: the profile id. Ignored for other providers.</summary>
    public string NextDnsId { get; set; } = "";

    /// <summary>Use DNS-over-TLS instead of DNS-over-HTTPS for the built-in resolver.</summary>
    public bool UseDot { get; set; } = false;

    /// <summary>Host overrides, hosts-file style: "example.com": "10.0.0.5".</summary>
    public Dictionary<string, string> Hosts { get; set; } = new();
}

public sealed class ProxyConfig
{
    /// <summary>"http://host:port" or "socks5://host:port". Empty = direct / system.</summary>
    public string Server { get; set; } = "";

    /// <summary>Optional PAC URL overriding the OS/PAC configuration.</summary>
    public string PacUrl { get; set; } = "";

    /// <summary>Use the OS/PAC configuration when no override is set.</summary>
    public bool UseSystemProxy { get; set; } = true;

    /// <summary>Used by connection diagnostics when probing through an http:// proxy.</summary>
    public string Username { get; set; } = "";

    public string Password { get; set; } = "";
}

public sealed class ProfileConfig
{
    public TrustMode Mode { get; set; } = TrustMode.Compatibility;
    public string HomePage { get; set; } = "pbrowser://newtab";
    public DnsConfig Dns { get; set; } = new();
    public ProxyConfig Proxy { get; set; } = new();

    /// <summary>Per-site rules: host -> "proxy" | "direct" (simple, user editable).</summary>
    public Dictionary<string, string> SiteRules { get; set; } = new();
}

/// <summary>
/// Stores config and browser data under a per-mode profile directory so compatibility and
/// detection profiles never share cookies, cache or network state.
/// </summary>
public static class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ProfileRoot(string baseDir, TrustMode mode)
    {
        string dir = Path.Combine(baseDir, "profiles", mode == TrustMode.Compatibility ? "compat" : "detect");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string WebViewDataDir(string baseDir, TrustMode mode)
    {
        string dir = Path.Combine(ProfileRoot(baseDir, mode), "webview");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string ConfigPath(string baseDir, TrustMode mode) =>
        Path.Combine(ProfileRoot(baseDir, mode), "profile.json");

    public static string LocalPagePath(string baseDir, TrustMode mode) =>
        Path.Combine(ProfileRoot(baseDir, mode), "newtab.html");

    public static string NewTabUrl(string baseDir, TrustMode mode)
    {
        string path = LocalPagePath(baseDir, mode);
        if (!File.Exists(path) || File.ReadAllText(path) != NewTabPage.Html)
            File.WriteAllText(path, NewTabPage.Html);
        return new Uri(path).AbsoluteUri;
    }

    public static ProfileConfig Load(string baseDir, TrustMode mode)
    {
        string path = ConfigPath(baseDir, mode);
        if (File.Exists(path))
        {
            try
            {
                var cfg = JsonSerializer.Deserialize<ProfileConfig>(File.ReadAllText(path), JsonOptions);
                if (cfg != null)
                {
                    cfg.Mode = mode;
                    return cfg;
                }
            }
            catch (JsonException)
            {
                // Corrupt config: fall back to defaults without deleting the file for inspection.
            }
        }

        var fresh = new ProfileConfig { Mode = mode };
        if (mode == TrustMode.Detection)
        {
            // Detection mode does not rely on the system proxy or the OS resolver.
            fresh.Proxy.UseSystemProxy = false;
            fresh.Dns.Provider = DnsProvider.Cloudflare;
        }
        Save(baseDir, fresh);
        return fresh;
    }

    public static void Save(string baseDir, ProfileConfig cfg)
    {
        string path = ConfigPath(baseDir, cfg.Mode);
        File.WriteAllText(path, JsonSerializer.Serialize(cfg, JsonOptions));
    }

    /// <summary>
    /// Clears session data (cookies, cache, storage) for a mode, keeping settings. Only call while
    /// the engine for that mode is not running; WebView2 deletes the rest when its last window closes.
    /// </summary>
    public static void ClearSession(string baseDir, TrustMode mode)
    {
        string webview = WebViewDataDir(baseDir, mode);
        string eb = Path.Combine(webview, "EBWebView");
        string defaultDir = Path.Combine(eb, "Default");
        foreach (string sub in new[]
                 {
                     "Cache", "Code Cache", "GPUCache", "Local Storage", "Session Storage",
                     "Network", "Service Worker", "IndexedDB"
                 })
        {
            string target = Path.Combine(defaultDir, sub);
            try
            {
                if (Directory.Exists(target)) Directory.Delete(target, true);
                else if (File.Exists(target)) File.Delete(target);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
