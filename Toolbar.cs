using System;
using System.Drawing;
using System.Windows.Forms;

namespace PBrowser;

/// <summary>Chrome-style navigation toolbar: back, forward, reload, home, omnibox, mode chip, menu.</summary>
public sealed class BrowserToolbar : Panel
{
    public ToolbarButton Back { get; } = new() { Glyph = "\uE72B", GlyphSize = 11f };
    public ToolbarButton Forward { get; } = new() { Glyph = "\uE72A", GlyphSize = 11f };
    public ToolbarButton Reload { get; } = new() { Glyph = "\uE72C", GlyphSize = 11f };
    public ToolbarButton Home { get; } = new() { Glyph = "\uE80F", GlyphSize = 11f };
    public Omnibox Omnibox { get; } = new();
    public ModeChip ModeChip { get; } = new();
    public ToolbarButton Menu { get; } = new() { Glyph = "\uE712", GlyphSize = 11f };

    public BrowserToolbar()
    {
        BackColor = Theme.ToolbarBg;
        Height = 46;
        Padding = new Padding(6, 6, 6, 6);

        Controls.Add(Back);
        Controls.Add(Forward);
        Controls.Add(Reload);
        Controls.Add(Home);
        Controls.Add(Omnibox);
        Controls.Add(ModeChip);
        Controls.Add(Menu);

        ModeChip.Click += (_, _) => ModeChipClicked?.Invoke();
        Menu.Click += (_, _) => MenuClicked?.Invoke();
        Resize += (_, _) => LayoutChildren();
    }

    public event Action? ModeChipClicked;
    public event Action? MenuClicked;

    public void SetNavState(bool canBack, bool canForward, bool loading)
    {
        Back.Enabled = canBack;
        Forward.Enabled = canForward;
        Reload.Glyph = loading ? "\uE711" : "\uE72C";
        Reload.GlyphSize = loading ? 9.5f : 11f;
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        LayoutChildren();
    }

    public void LayoutChildren()
    {
        const int btn = 34;
        const int gap = 2;
        int y = (Height - btn) / 2;
        int x = 8;

        foreach (var b in new[] { Back, Forward, Reload, Home })
        {
            b.SetBounds(x, y, btn, btn);
            x += btn + gap;
        }

        int right = Width - 8;
        int menuSize = 34;
        int chipW = 126;

        Menu.SetBounds(right - menuSize, y, menuSize, menuSize);
        int chipX = Menu.Left - 8 - chipW;
        ModeChip.SetBounds(chipX, y + 2, chipW, 30);

        int omniLeft = x + 2;
        int omniRight = chipX - 10;
        int omniW = Math.Max(80, omniRight - omniLeft);
        Omnibox.SetBounds(omniLeft, y + 1, omniW, 32);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
    }
}
