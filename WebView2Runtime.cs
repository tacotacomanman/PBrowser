using Microsoft.Web.WebView2.Core;
using System;
using System.Diagnostics;
using System.IO;

namespace PBrowser;

/// <summary>
/// Detects the Evergreen WebView2 Runtime and, when it is missing, installs it per-user from the
/// bootstrapper embedded in the single-file executable. No administrator rights are required.
/// </summary>
internal static class WebView2Runtime
{
    public static bool IsAvailable()
    {
        try
        {
            string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
            return !string.IsNullOrWhiteSpace(version);
        }
        catch
        {
            return false;
        }
    }

    public static bool InstallForCurrentUser(out string error)
    {
        error = "";
        string workDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vela");
        try
        {
            Directory.CreateDirectory(workDir);
            string setup = Path.Combine(workDir, "MicrosoftEdgeWebView2Setup.exe");
            using (var resource = typeof(WebView2Runtime).Assembly.GetManifestResourceStream("PBrowser.assets.WebView2Bootstrapper.exe"))
            {
                if (resource == null)
                {
                    error = "The WebView2 installer is not embedded in this build.";
                    return false;
                }
                using var file = File.Create(setup);
                resource.CopyTo(file);
            }

            var start = new ProcessStartInfo(setup, "/silent /install")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workDir
            };
            using var process = Process.Start(start);
            if (process == null)
            {
                error = "Could not start the WebView2 installer.";
                return false;
            }
            if (!process.WaitForExit(180000))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                error = "The WebView2 installer timed out.";
                return false;
            }
            if (IsAvailable())
                return true;

            error = process.ExitCode != 0
                ? "The WebView2 installer exited with code " + process.ExitCode + "."
                : "The installer finished, but the WebView2 Runtime is still unavailable.";
            return false;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
