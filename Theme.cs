using System.Drawing;
using System.Drawing.Drawing2D;

namespace PBrowser;

/// <summary>
/// Chrome-style light theme colours, fonts and rounded-rectangle helpers used by the custom chrome.
/// </summary>
internal static class Theme
{
    public const string IconFamily = "Segoe MDL2 Assets";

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
    public static readonly Color OmniboxBg = Color.FromArgb(0xF1, 0xF3, 0xF4);
    public static readonly Color OmniboxFocusBg = Color.White;
    public static readonly Color Border = Color.FromArgb(0xDA, 0xDC, 0xE0);
    public static readonly Color BannerWarn = Color.FromArgb(0xFE, 0xF7, 0xE0);
    public static readonly Color BannerWarnText = Color.FromArgb(0x7A, 0x4B, 0x00);
    public static readonly Color BannerError = Color.FromArgb(0xFC, 0xE8, 0xE6);
    public static readonly Color BannerErrorText = Color.FromArgb(0xA5, 0x0E, 0x0E);
    public static readonly Color PanelBg = Color.FromArgb(0xF8, 0xF9, 0xFA);

    public static Font UiFont(float size = 9.5f, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static Font IconFont(float size = 10f) =>
        new(IconFamily, size, FontStyle.Regular, GraphicsUnit.Point);

    public static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        if (r.Width <= 0 || r.Height <= 0) return path;
        int d = System.Math.Min(System.Math.Min(radius * 2, r.Width), r.Height);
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
        int d = System.Math.Min(System.Math.Min(radius * 2, r.Width), r.Height);
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        path.CloseFigure();
        return path;
    }
}
