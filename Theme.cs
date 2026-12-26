using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PBrowser;

/// <summary>
/// Chrome-inspired light theme, warm Taco accents and drawing helpers used by the custom chrome.
/// </summary>
internal static class Theme
{
    public const string IconFamily = "Segoe MDL2 Assets";
    public const string AppName = "Taco Browser";

    public static readonly Color Frame = Color.FromArgb(0xDE, 0xE1, 0xE6);
    public static readonly Color ToolbarBg = Color.White;
    public static readonly Color Hover = Color.FromArgb(0xF1, 0xF3, 0xF4);
    public static readonly Color TabActive = Color.White;
    public static readonly Color TabHover = Color.FromArgb(0xD3, 0xD7, 0xDC);
    public static readonly Color TabText = Color.FromArgb(0x20, 0x21, 0x24);
    public static readonly Color TabTextInactive = Color.FromArgb(0x3C, 0x40, 0x43);
    public static readonly Color Text = Color.FromArgb(0x20, 0x21, 0x24);
    public static readonly Color MutedText = Color.FromArgb(0x5F, 0x63, 0x68);
    public static readonly Color DisabledText = Color.FromArgb(0xB0, 0xB3, 0xB8);
    public static readonly Color Accent = Color.FromArgb(0x1A, 0x73, 0xE8);
    public static readonly Color AccentSoft = Color.FromArgb(0xE8, 0xF0, 0xFE);
    public static readonly Color BrandWarm = Color.FromArgb(0xE8, 0x5D, 0x1A);
    public static readonly Color OmniboxBg = Color.FromArgb(0xF1, 0xF3, 0xF4);
    public static readonly Color OmniboxFocusBg = Color.White;
    public static readonly Color Border = Color.FromArgb(0xDA, 0xDC, 0xE0);
    public static readonly Color BannerWarn = Color.FromArgb(0xFE, 0xF7, 0xE0);
    public static readonly Color BannerWarnText = Color.FromArgb(0x7A, 0x4B, 0x00);
    public static readonly Color BannerError = Color.FromArgb(0xFC, 0xE8, 0xE6);
    public static readonly Color BannerErrorText = Color.FromArgb(0xA5, 0x0E, 0x0E);
    public static readonly Color PanelBg = Color.FromArgb(0xF8, 0xF9, 0xFA);

    private static Icon? _appIcon;

    public static Icon AppIcon => _appIcon ??= CreateAppIcon();

    public static Font UiFont(float size = 9.5f, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static Font IconFont(float size = 10f) =>
        new(IconFamily, size, FontStyle.Regular, GraphicsUnit.Point);

    /// <summary>Draws the Taco Browser mark: a warm rounded tile with a clean white T.</summary>
    public static Bitmap BrandBitmap(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        float inset = Math.Max(1f, size * 0.035f);
        var rect = new RectangleF(inset, inset, size - inset * 2, size - inset * 2);
        using var path = RoundedRectF(rect, size * 0.27f);
        using (var fill = new LinearGradientBrush(rect, Color.FromArgb(0xFF, 0xB7, 0x4D), Color.FromArgb(0xE8, 0x5D, 0x1A), 45f))
            g.FillPath(fill, path);

        using (var sheen = new LinearGradientBrush(new RectangleF(0, 0, size, size * 0.55f),
                   Color.FromArgb(64, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
            g.FillPath(sheen, path);

        using var font = new Font("Segoe UI", size * 0.54f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var text = new SolidBrush(Color.White);
        g.DrawString("T", font, text, new RectangleF(0, size * 0.025f, size, size), sf);
        return bmp;
    }

    private static Icon CreateAppIcon()
    {
        using var bmp = BrandBitmap(64);
        IntPtr handle = bmp.GetHicon();
        return Icon.FromHandle(handle);
    }

    public static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        return RoundedRectF(new RectangleF(r.X, r.Y, r.Width, r.Height), radius);
    }

    public static GraphicsPath RoundedRectF(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0) return path;
        float d = Math.Min(Math.Min(radius * 2, r.Width), r.Height);
        if (d <= 0)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static GraphicsPath TopRoundedRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0) return path;
        int d = Math.Min(Math.Min(radius * 2, r.Width), r.Height);
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        path.CloseFigure();
        return path;
    }
}

/// <summary>Clean white menu colours matching the custom browser chrome.</summary>
public sealed class ChromeColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Color.White;
    public override Color MenuBorder => Theme.Border;
    public override Color MenuItemBorder => Color.Transparent;
    public override Color MenuItemSelected => Theme.AccentSoft;
    public override Color MenuItemSelectedGradientBegin => Theme.AccentSoft;
    public override Color MenuItemSelectedGradientEnd => Theme.AccentSoft;
    public override Color MenuItemPressedGradientBegin => Theme.Hover;
    public override Color MenuItemPressedGradientEnd => Theme.Hover;
    public override Color ImageMarginGradientBegin => Color.White;
    public override Color ImageMarginGradientMiddle => Color.White;
    public override Color ImageMarginGradientEnd => Color.White;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Color.White;
}
