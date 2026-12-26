using System;
using System.IO;
using System.Windows.Forms;

namespace PBrowser;

internal static class Program
{
    internal static string BaseDir { get; private set; } = "";
    private static string? _logPath;

    [STAThread]
    private static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportFatal("Vela error", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportFatal("Vela fatal error", e.ExceptionObject as Exception);

        try
        {
            BaseDir = ResolveDataDirectory();
            Log("Starting Vela from " + AppContext.BaseDirectory);
            ApplicationConfiguration.Initialize();
            Log("Application initialized");
            EnsureWebView2Runtime();
            Application.Run(new MainForm(BaseDir));
        }
        catch (Exception ex)
        {
            ReportFatal("Vela could not start", ex);
        }
    }

    private static void EnsureWebView2Runtime()
    {
        if (WebView2Runtime.IsAvailable()) return;
        Log("WebView2 Runtime not detected");

        var answer = MessageBox.Show(
            "Vela needs the Microsoft WebView2 Runtime, which is missing on this PC.\n\n" +
            "Install it now for this user? It takes about a minute and does not require administrator rights.",
            "Vela setup",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Information);
        if (answer != DialogResult.OK)
        {
            Log("WebView2 installation cancelled by user");
            return;
        }

        Log("Installing WebView2 Runtime for current user");
        if (WebView2Runtime.InstallForCurrentUser(out string error))
        {
            Log("WebView2 Runtime installed");
            return;
        }

        Log("WebView2 Runtime installation failed: " + error);
        MessageBox.Show(
            "Vela could not install the WebView2 Runtime automatically.\n\n" + error +
            "\n\nInstall the WebView2 Runtime from Microsoft, then start Vela again.",
            "Vela setup",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private static string ResolveDataDirectory()
    {
        string exeDir = AppContext.BaseDirectory;
        try
        {
            Directory.CreateDirectory(Path.Combine(exeDir, "profiles"));
            string probe = Path.Combine(exeDir, "profiles", ".write-test");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            _logPath = Path.Combine(exeDir, "Vela-startup.log");
            return exeDir;
        }
        catch
        {
            // The folder may be read-only (for example Program Files). Keep the browser usable by
            // storing profiles and the startup log under LocalAppData instead.
            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VelaData");
            Directory.CreateDirectory(Path.Combine(fallback, "profiles"));
            _logPath = Path.Combine(fallback, "Vela-startup.log");
            return fallback;
        }
    }

    private static void Log(string message)
    {
        try
        {
            if (_logPath != null)
                File.AppendAllText(_logPath, $"[{DateTime.Now:u}] {message}\r\n");
        }
        catch
        {
            // Logging must never prevent startup.
        }
    }

    private static void ReportFatal(string title, Exception? ex)
    {
        string detail = ex?.ToString() ?? "Unknown error";
        try
        {
            string path = _logPath ?? Path.Combine(Path.GetTempPath(), "Vela-startup.log");
            File.AppendAllText(path, $"[{DateTime.Now:u}] {title}\r\n{detail}\r\n\r\n");
            detail += "\r\n\r\nA log was saved to:\r\n" + path;
        }
        catch
        {
            Log(title + "\r\n" + detail);
        }
        try
        {
            MessageBox.Show(detail, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch
        {
        }
    }
}
