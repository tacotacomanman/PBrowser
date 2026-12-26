using System;
using System.IO;
using System.Windows.Forms;

namespace PBrowser;

internal static class Program
{
    internal static string BaseDir { get; private set; } = "";

    [STAThread]
    private static void Main()
    {
        // Portable layout: data lives next to PBrowser.exe (expected under %LOCALAPPDATA%\PBrowser).
        BaseDir = AppContext.BaseDirectory;
        Directory.CreateDirectory(Path.Combine(BaseDir, "profiles"));

        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.Run(new MainForm(BaseDir));
    }
}
