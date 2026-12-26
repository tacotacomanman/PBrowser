using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace PBrowser;

public sealed record CertIssue(string Subject, string Issuer, string NotBefore, string NotAfter, string Reason);

/// <summary>
/// Independent trust evaluation: validates the leaf against a bundled Mozilla root store
/// (curl CA bundle, embedded from assets/cacert.pem), so a TLS-intercepting proxy root in
/// the OS store is NOT trusted here — detection mode reports it instead.
/// </summary>
public static class BundledTrust
{
    private static X509Certificate2Collection? _roots;

    public static X509Certificate2Collection Roots
    {
        get
        {
            if (_roots == null)
            {
                _roots = new X509Certificate2Collection();
                using var stream = typeof(BundledTrust).Assembly.GetManifestResourceStream("PBrowser.assets.cacert.pem")
                    ?? throw new InvalidOperationException("Bundled CA bundle missing from assembly.");
                using var reader = new StreamReader(stream);
                var pem = new X509Certificate2Collection();
                pem.ImportFromPem(reader.ReadToEnd());
                _roots = pem;
            }
            return _roots;
        }
    }

    /// <summary>
    /// Validates the served chain against the bundled roots only (no OS store, no system proxy trust).
    /// Returns issues found; empty list means the chain is trusted independently.
    /// </summary>
    public static List<CertIssue> Evaluate(string host, X509Certificate2 leaf, X509Certificate2Collection? extraChain)
    {
        var issues = new List<CertIssue>();

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Clear();
        chain.ChainPolicy.CustomTrustStore.AddRange(new X509Certificate2Collection(Roots.Cast<X509Certificate2>().ToArray()));
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = false;
        chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;

        // Validate the full chain if extra intermediates are available, else the leaf alone.
        if (extraChain != null)
            chain.ChainPolicy.ExtraStore.AddRange(extraChain);

        bool built = chain.Build(new X509Certificate2(leaf));
        bool untrusted = chain.ChainStatus.Any(s => (s.Status & X509ChainStatusFlags.UntrustedRoot) != 0) ||
                         chain.ChainStatus.Any(s => (s.Status & X509ChainStatusFlags.PartialChain) != 0);

        if (!built || untrusted || chain.ChainElements.Count <= 1)
        {
            var issuer = leaf.Issuer ?? "";
            issues.Add(new CertIssue(
                leaf.Subject,
                issuer,
                leaf.NotBefore.ToString("u"),
                leaf.NotAfter.ToString("u"),
                "Leaf was not anchored to the bundled root store. A TLS-intercepting proxy (MITM) is present on this path."
            ));
        }

        // Expiry / validity window.
        var now = DateTime.UtcNow;
        if (now < leaf.NotBefore || now > leaf.NotAfter)
        {
            issues.Add(new CertIssue(leaf.Subject, leaf.Issuer ?? "", leaf.NotBefore.ToString("u"), leaf.NotAfter.ToString("u"),
                "Certificate is outside its validity window."));
        }

        // Hostname match (simple: SAN DNS entries; falls back to CN).
        if (!MatchesHost(leaf, host))
        {
            issues.Add(new CertIssue(leaf.Subject, leaf.Issuer ?? "", leaf.NotBefore.ToString("u"), leaf.NotAfter.ToString("u"),
                $"Certificate does not cover host '{host}'."));
        }

        return issues;
    }

    private static bool MatchesHost(X509Certificate2 cert, string host)
    {
        try
        {
            var san = cert.Extensions.OfType<System.Security.Cryptography.X509Certificates.X509SubjectAlternativeNameExtension>()
                .FirstOrDefault();
            if (san != null)
            {
                foreach (var name in san.EnumerateDnsNames())
                {
                    if (name.StartsWith("*."))
                    {
                        string suffix = name[1..]; // ".example.com"
                        if (host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) &&
                            host.Count(c => c == '.') == suffix.Count(c => c == '.') + 1)
                            return true;
                    }
                    else if (string.Equals(name, host, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            if (cert.GetNameInfo(X509NameType.DnsName, false) is { Length: > 0 } cn &&
                string.Equals(cn, host, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        catch (CryptographicException) { }
        return false;
    }
}
