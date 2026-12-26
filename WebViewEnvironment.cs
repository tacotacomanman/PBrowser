using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;

namespace PBrowser;

/// <summary>
/// Translates a profile's proxy / DNS / PAC / per-site configuration into WebView2 environment options.
/// Only documented Chromium command-line switches are used. DNS-over-TLS has no direct switch in
/// Chromium, so DoT preference is handled by the diagnostics probe; the engine uses the provider's
/// DoH template when one is selected. Hosts overrides map to host-resolver-rules.
/// </summary>
internal static class WebViewEnvironment
{
    public static CoreWebView2EnvironmentOptions BuildOptions(ProfileConfig cfg)
    {
        var args = new List<string>();
        var bypass = BypassList(cfg);

        // --- Proxy / PAC -----------------------------------------------------
        if (!string.IsNullOrWhiteSpace(cfg.Proxy.Server) && Uri.TryCreate(cfg.Proxy.Server, UriKind.Absolute, out var proxyUri))
        {
            args.Add($"--proxy-server={proxyUri.Scheme}://{proxyUri.Host}:{proxyUri.Port}");
            args.Add($"--proxy-bypass-list={string.Join(";", bypass)}");
        }
        else if (!string.IsNullOrWhiteSpace(cfg.Proxy.PacUrl))
        {
            args.Add($"--proxy-pac-url={cfg.Proxy.PacUrl}");
            args.Add($"--proxy-bypass-list={string.Join(";", bypass)}");
        }
        else if (!cfg.Proxy.UseSystemProxy)
        {
            args.Add("--no-proxy-server");
        }

        // --- Secure DNS ------------------------------------------------------
        string doh = cfg.Dns.Provider switch
        {
            DnsProvider.Cloudflare => "https://cloudflare-dns.com/dns-query",
            DnsProvider.Quad9 => "https://dns.quad9.net/dns-query",
            DnsProvider.NextDns when !string.IsNullOrWhiteSpace(cfg.Dns.NextDnsId) =>
                $"https://dns.nextdns.io/{cfg.Dns.NextDnsId}",
            _ => ""
        };
        if (doh.Length > 0)
        {
            args.Add($"--dns-over-https-templates={doh}");
            args.Add("--dns-over-https-mode=secure");
            args.Add("--enable-features=DnsOverHttps");
        }

        // Hosts overrides -> Chromium host-resolver-rules.
        if (cfg.Dns.Hosts.Count > 0)
        {
            var rules = new List<string>();
            foreach (var kv in cfg.Dns.Hosts)
                rules.Add($"MAP {kv.Key} {kv.Value}");
            args.Add($"--host-resolver-rules=\"{string.Join(", ", rules)}\"");
        }

        return new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = string.Join(" ", args),
            Language = "en-US"
        };
    }

    private static List<string> BypassList(ProfileConfig cfg)
    {
        var list = new List<string> { "<local>" };
        foreach (var kv in cfg.SiteRules)
        {
            if (kv.Value.Equals("direct", StringComparison.OrdinalIgnoreCase))
                list.Add(kv.Key);
        }
        return list;
    }
}
