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
        Application.ThreadException += (_, e) => ReportFatal("PBrowser error", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportFatal("PBrowser fatal error", e.ExceptionObject as Exception);

        try
        {
            BaseDir = ResolveDataDirectory();
            Log("Starting PBrowser from " + AppContext.BaseDirectory);
            ApplicationConfiguration.Initialize();
            Log("Application initialized");
            Application.Run(new MainForm(BaseDir));
        }
        catch (Exception ex)
        {
            ReportFatal("PBrowser could not start", ex);
        }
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
            _logPath = Path.Combine(exeDir, "PBrowser-startup.log");
            return exeDir;
        }
        catch
        {
            // The folder may be read-only (for example Program Files). Keep the browser usable by
            // storing profiles and the startup log under LocalAppData instead.
            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PBrowserData");
            Directory.CreateDirectory(Path.Combine(fallback, "profiles"));
            _logPath = Path.Combine(fallback, "PBrowser-startup.log");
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
            string path = _logPath ?? Path.Combine(Path.GetTempPath(), "PBrowser-startup.log");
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
