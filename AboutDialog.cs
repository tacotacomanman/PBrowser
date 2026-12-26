using System;
using System.Drawing;
using System.Windows.Forms;

namespace PBrowser;

/// <summary>Clean modern about card for Vela.</summary>
public sealed class AboutDialog : Form
{
    public AboutDialog()
    {
        Text = "About " + Theme.AppName;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(440, 376);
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
            Text = Theme.AppName,
            Font = Theme.UiFont(18f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(108, 26)
        };
        Controls.Add(title);

        string version = typeof(AboutDialog).Assembly.GetName().Version?.ToString(3) ?? "0.3.0";
        var sub = new Label
        {
            Text = "Version " + version + "  ·  Fast portable browser",
            Font = Theme.UiFont(9f),
            ForeColor = Theme.MutedText,
            AutoSize = true,
            Location = new Point(110, 58)
        };
        Controls.Add(sub);

        var blurb = new Label
        {
            Text = "A fast, modern browser that runs from a folder with no installer. Compatibility mode trusts your network's certificates; Detection mode checks them against bundled roots and warns you about interception. Each mode keeps its own profile, cookies and cache.",
            Font = Theme.UiFont(9.5f),
            ForeColor = Theme.Text,
            Location = new Point(28, 112),
            Size = new Size(388, 104)
        };
        Controls.Add(blurb);

        var brand = new Label
        {
            Text = "Fast · Clean · Focused",
            Font = Theme.UiFont(9f, FontStyle.Bold),
            ForeColor = Theme.Brand,
            AutoSize = true,
            Location = new Point(28, 224)
        };
        Controls.Add(brand);

        var keys = new Label
        {
            Text = "Ctrl+T  New tab        Ctrl+W  Close tab\nCtrl+L  Address bar     Ctrl+Shift+N  Network & trust",
            Font = Theme.UiFont(8.8f),
            ForeColor = Theme.MutedText,
            Location = new Point(28, 258),
            Size = new Size(388, 54)
        };
        Controls.Add(keys);

        var ok = new Button
        {
            Text = "Close",
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Brand,
            ForeColor = Color.White,
            Font = Theme.UiFont(9.5f, FontStyle.Bold),
            Size = new Size(100, 34),
            Location = new Point(316, 306)
        };

        var made = new Label
        {
            Text = "Portable · No installer · No admin",
            Font = Theme.UiFont(8.5f),
            ForeColor = Theme.MutedText,
            AutoSize = true,
            Location = new Point(28, 314)
        };
        Controls.Add(made);

        ok.FlatAppearance.BorderSize = 0;
        Controls.Add(ok);

        AcceptButton = ok;
        CancelButton = ok;
    }
}
