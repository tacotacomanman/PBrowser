using System;
using System.Drawing;
using System.Windows.Forms;

namespace PBrowser;

/// <summary>Small personal about card for Taco Browser.</summary>
public sealed class AboutDialog : Form
{
    public AboutDialog()
    {
        Text = "About Taco Browser";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(440, 344);
        BackColor = Color.White;
        Font = Theme.UiFont();
        Icon = Theme.AppIcon;

        var logo = new PictureBox
        {
            Image = Theme.BrandBitmap(64),
            Size = new Size(64, 64),
            Location = new Point(28, 24),
            SizeMode = PictureBoxSizeMode.Zoom
        };
        Controls.Add(logo);
        FormClosed += (_, _) => logo.Image?.Dispose();

        var title = new Label
        {
            Text = "Taco Browser",
            Font = Theme.UiFont(18f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(108, 26)
        };
        Controls.Add(title);

        string version = typeof(AboutDialog).Assembly.GetName().Version?.ToString(3) ?? "0.2.0";
        var sub = new Label
        {
            Text = "Version " + version + "  ·  Portable Chromium shell",
            Font = Theme.UiFont(9f),
            ForeColor = Theme.MutedText,
            AutoSize = true,
            Location = new Point(110, 58)
        };
        Controls.Add(sub);

        var blurb = new Label
        {
            Text = "A fast, personal browser that runs from a folder with no installer. Compatibility mode trusts your network's certificates; Detection mode checks them against bundled roots and warns you about interception. Each mode keeps its own profile, cookies and cache.",
            Font = Theme.UiFont(9.5f),
            ForeColor = Theme.Text,
            Location = new Point(28, 112),
            Size = new Size(388, 108)
        };
        Controls.Add(blurb);

        var keys = new Label
        {
            Text = "Shortcuts\nCtrl+T  New tab        Ctrl+W  Close tab\nCtrl+L  Address bar     Ctrl+Shift+N  Network & trust",
            Font = Theme.UiFont(8.8f),
            ForeColor = Theme.MutedText,
            Location = new Point(28, 224),
            Size = new Size(388, 54)
        };
        Controls.Add(keys);

        var made = new Label
        {
            Text = "Made for Taco",
            Font = Theme.UiFont(9f, FontStyle.Bold),
            ForeColor = Theme.BrandWarm,
            AutoSize = true,
            Location = new Point(28, 296)
        };
        Controls.Add(made);

        var ok = new Button
        {
            Text = "Close",
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Accent,
            ForeColor = Color.White,
            Font = Theme.UiFont(9.5f, FontStyle.Bold),
            Size = new Size(100, 34),
            Location = new Point(316, 286)
        };
        ok.FlatAppearance.BorderSize = 0;
        Controls.Add(ok);

        AcceptButton = ok;
        CancelButton = ok;
    }
}
