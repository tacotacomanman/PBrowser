using Microsoft.Web.WebView2.WinForms;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PBrowser;

internal sealed class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}

/// <summary>Round icon button used for toolbar and window controls.</summary>
public sealed class ToolbarButton : Control
{
    private bool _hover;
    private bool _down;
    private string _glyph = "";

    public string Glyph
    {
        get => _glyph;
        set { _glyph = value; Invalidate(); }
    }

    public float GlyphSize { get; set; } = 10f;
    public Color GlyphColor { get; set; } = Theme.Text;
    public Color HoverBackColor { get; set; } = Theme.Hover;
    public Color HoverGlyphColor { get; set; } = Color.Empty;
    public Color? SurfaceColor { get; set; }
    public int HoverRadius { get; set; } = 16;

    public ToolbarButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        Cursor = Cursors.Hand;
        Size = new Size(32, 32);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    public void PerformClick()
    {
        if (Enabled) OnClick(EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(SurfaceColor ?? Parent?.BackColor ?? BackColor);

        bool hot = Enabled && (_hover || _down);
        if (hot)
        {
            using var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), HoverRadius);
            using var br = new SolidBrush(HoverBackColor);
            g.FillPath(br, path);
        }

        Color color = !Enabled
            ? Theme.DisabledText
            : (hot && !HoverGlyphColor.IsEmpty ? HoverGlyphColor : GlyphColor);

        using var font = Theme.IconFont(GlyphSize);
        using var brush = new SolidBrush(color);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(Glyph, font, brush, new RectangleF(0, 0, Width, Height), sf);
    }
}

/// <summary>Chrome-style rounded omnibox with a lock/site icon and a borderless text field.</summary>
public sealed class Omnibox : Control
{
    private readonly TextBox _box;
    private bool _focused;

    public event EventHandler? Submitted;

    public string Placeholder
    {
        get => _box.PlaceholderText;
        set => _box.PlaceholderText = value;
    }

    public Omnibox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 34;
        Font = Theme.UiFont(10.5f);

        _box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.OmniboxBg,
            ForeColor = Theme.Text,
            Font = Theme.UiFont(10.5f),
            PlaceholderText = "Search Google or type a URL"
        };
        _box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Submitted?.Invoke(this, EventArgs.Empty);
            }
        };
        _box.GotFocus += (_, _) =>
        {
            _focused = true;
            _box.BackColor = Theme.OmniboxFocusBg;
            Invalidate();
        };
        _box.LostFocus += (_, _) =>
        {
            _focused = false;
            _box.BackColor = Theme.OmniboxBg;
            Invalidate();
        };
        Controls.Add(_box);
    }

    public bool IsEditing => _box.Focused;

    public string Url
    {
        get => _box.Text;
        set => _box.Text = value ?? "";
    }

    public void SetUrlIfIdle(string url)
    {
        if (!_box.Focused) _box.Text = url ?? "";
    }

    public void FocusUrl()
    {
        _box.Focus();
        _box.SelectAll();
    }

    protected override void OnClick(EventArgs e)
    {
        FocusUrl();
        base.OnClick(e);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutBox();
    }

    private void LayoutBox()
    {
        int x = 36;
        int w = Math.Max(20, Width - x - 12);
        int h = _box.PreferredHeight;
        _box.SetBounds(x, (Height - h) / 2, w, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BackColor);

        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        using var path = Theme.RoundedRect(rect, Height / 2);
        using (var br = new SolidBrush(_focused ? Theme.OmniboxFocusBg : Theme.OmniboxBg))
            g.FillPath(br, path);

        if (_focused)
        {
            using var pen = new Pen(Theme.Accent, 2f);
            g.DrawPath(pen, path);
        }

        using var font = Theme.IconFont(9.5f);
        using var brush = new SolidBrush(_focused ? Theme.Text : Theme.MutedText);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("\uE72E", font, brush, new RectangleF(8, 2, 24, Height - 4), sf);
    }
}

/// <summary>One-click trust-mode switch drawn as a pill.</summary>
public sealed class ModeChip : Control
{
    private bool _hover;
    private bool _detection;

    public bool Detection
    {
        get => _detection;
        set { _detection = value; Invalidate(); }
    }

    public ModeChip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Font = Theme.UiFont(9f, FontStyle.Bold);
        TabStop = false;
        Cursor = Cursors.Hand;
        Size = new Size(124, 30);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BackColor);

        Color bg = _detection ? Color.FromArgb(0xFE, 0xF7, 0xE0) : Theme.AccentSoft;
        Color fg = _detection ? Color.FromArgb(0xB0, 0x60, 0x00) : Theme.Accent;
        if (_hover) bg = _detection ? Color.FromArgb(0xFB, 0xEE, 0xC8) : Color.FromArgb(0xD2, 0xE3, 0xFC);

        using var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2);
        using var br = new SolidBrush(bg);
        g.FillPath(br, path);

        string text = _detection ? "Detection" : "Compatibility";
        TextRenderer.DrawText(g, text, Font, ClientRectangle, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Chrome-style tab strip: tabs, close buttons, new-tab button, and window drag handling.</summary>
public sealed class TabStrip : Control
{
    public sealed class TabItem
    {
        public string Title { get; set; } = "New Tab";
        public string Url { get; set; } = "";
        public bool Loading { get; set; }
        public bool IsNewTabPage { get; set; }
        public WebView2? View { get; set; }
        public Rectangle Bounds { get; set; }
        public Rectangle CloseBounds { get; set; }
    }

    private const int WindowControlsWidth = 138;
    private const int TabTop = 5;
    private const int TabHeight = 35;

    private static readonly Color[] FaviconPalette =
    {
        Color.FromArgb(0x1A, 0x73, 0xE8), Color.FromArgb(0xD9, 0x30, 0x25), Color.FromArgb(0x18, 0x80, 0x38),
        Color.FromArgb(0xF9, 0xAB, 0x00), Color.FromArgb(0x84, 0x3A, 0x0B), Color.FromArgb(0x93, 0x4F, 0xB8),
        Color.FromArgb(0x00, 0x89, 0x7E), Color.FromArgb(0x39, 0x4A, 0xB5), Color.FromArgb(0xE8, 0x71, 0x0A)
    };

    public List<TabItem> Tabs { get; } = new();
    public int ActiveIndex { get; set; } = -1;

    public event Action<int>? TabSelected;
    public event Action<int>? TabCloseRequested;
    public event Action? NewTabRequested;
    public event Action? ToggleMaximizeRequested;

    private Rectangle _newTabBounds;
    private int _hoverTab = -1;
    private bool _hoverClose;
    private bool _hoverNewTab;
    private bool _dragging;
    private Point _dragCursorStart;
    private Point _dragFormStart;

    public TabStrip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Frame;
        Height = 40;
    }

    public void Relayout()
    {
        int usable = Math.Max(0, Width - WindowControlsWidth - 4);
        int tabArea = Math.Max(0, usable - 36);
        int count = Tabs.Count;
        int tabW = 0;
        if (count > 0)
        {
            tabW = Math.Clamp(tabArea / count, 44, 240);
            if (tabW * count > tabArea) tabW = Math.Max(24, tabArea / count);
        }

        int x = 4;
        foreach (var t in Tabs)
        {
            var r = new Rectangle(x, TabTop, tabW, TabHeight);
            t.Bounds = r;
            t.CloseBounds = new Rectangle(r.Right - 28, r.Top + (TabHeight - 16) / 2, 16, 16);
            x += tabW;
        }

        int ntX = count == 0 ? 6 : Math.Min(x + 4, Math.Max(0, usable - 32));
        _newTabBounds = new Rectangle(ntX, 6, 28, 28);
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Relayout();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoverTab != -1 || _hoverClose || _hoverNewTab)
        {
            _hoverTab = -1;
            _hoverClose = false;
            _hoverNewTab = false;
            Invalidate();
        }
        Cursor = Cursors.Default;
        base.OnMouseLeave(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
        {
            var form = FindForm();
            if (form != null && form.WindowState == FormWindowState.Normal)
            {
                var cur = System.Windows.Forms.Cursor.Position;
                form.Location = new Point(
                    _dragFormStart.X + (cur.X - _dragCursorStart.X),
                    _dragFormStart.Y + (cur.Y - _dragCursorStart.Y));
            }
            base.OnMouseMove(e);
            return;
        }

        int hit = HitTab(e.Location);
        bool overClose = hit >= 0 && Tabs[hit].CloseBounds.Contains(e.Location);
        bool overNew = _newTabBounds.Contains(e.Location);
        if (hit != _hoverTab || overClose != _hoverClose || overNew != _hoverNewTab)
        {
            _hoverTab = hit;
            _hoverClose = overClose;
            _hoverNewTab = overNew;
            Invalidate();
        }
        Cursor = (overClose || overNew) ? Cursors.Hand : Cursors.Default;
        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            int hit = HitTab(e.Location);
            if (e.Clicks == 2 && hit < 0 && !_newTabBounds.Contains(e.Location))
            {
                ToggleMaximizeRequested?.Invoke();
                base.OnMouseDown(e);
                return;
            }
            if (_newTabBounds.Contains(e.Location))
            {
                NewTabRequested?.Invoke();
                return;
            }
            if (hit >= 0)
            {
                if (Tabs[hit].CloseBounds.Contains(e.Location))
                    TabCloseRequested?.Invoke(hit);
                else
                    TabSelected?.Invoke(hit);
                return;
            }

            // Empty strip area: drag the window like Chrome's tab strip.
            var form = FindForm();
            if (form != null && form.WindowState == FormWindowState.Normal)
            {
                _dragging = true;
                _dragCursorStart = System.Windows.Forms.Cursor.Position;
                _dragFormStart = form.Location;
                Capture = true;
            }
        }
        else if (e.Button == MouseButtons.Middle)
        {
            int hit = HitTab(e.Location);
            if (hit >= 0) TabCloseRequested?.Invoke(hit);
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture) _dragging = false;
        base.OnMouseCaptureChanged(e);
    }

    private int HitTab(Point p)
    {
        for (int i = 0; i < Tabs.Count; i++)
            if (Tabs[i].Bounds.Contains(p)) return i;
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Frame);

        using var uiFont = Theme.UiFont(9.2f);

        for (int i = 0; i < Tabs.Count; i++)
        {
            var tab = Tabs[i];
            bool active = i == ActiveIndex;
            bool hover = i == _hoverTab;
            var r = tab.Bounds;

            if (active)
            {
                using var path = Theme.TopRoundedRect(r, 8);
                using var br = new SolidBrush(Theme.TabActive);
                g.FillPath(br, path);
            }
            else if (hover)
            {
                using var path = Theme.TopRoundedRect(r, 8);
                using var br = new SolidBrush(Theme.TabHover);
                g.FillPath(br, path);
            }

            if (!active && !hover && i > 0 && i - 1 != ActiveIndex && i - 1 != _hoverTab)
            {
                using var pen = new Pen(Color.FromArgb(0xAE, 0xB4, 0xBD));
                g.DrawLine(pen, r.Left, r.Top + 12, r.Left, r.Top + r.Height - 12);
            }

            var iconRect = new Rectangle(r.Left + 11, r.Top + (r.Height - 16) / 2 - 1, 16, 16);
            DrawFavicon(g, tab, iconRect);

            bool showClose = active || hover;
            int titleLeft = iconRect.Right + 8;
            int titleRight = showClose ? tab.CloseBounds.Left - 4 : r.Right - 8;
            var titleRect = new Rectangle(titleLeft, r.Top, Math.Max(0, titleRight - titleLeft), r.Height - 1);
            if (titleRect.Width > 4)
            {
                TextRenderer.DrawText(g, tab.Title, uiFont, titleRect,
                    active ? Theme.TabText : Theme.TabTextInactive,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            if (showClose)
            {
                bool closeHot = hover && _hoverClose && _hoverTab == i;
                if (closeHot)
                {
                    using var cbr = new SolidBrush(Color.FromArgb(0xAE, 0xB4, 0xBD));
                    g.FillEllipse(cbr, tab.CloseBounds);
                }
                using var iconFont = Theme.IconFont(6.5f);
                using var ibr = new SolidBrush(Theme.TabText);
                using var isf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("\uE8BB", iconFont, ibr,
                    new RectangleF(tab.CloseBounds.X, tab.CloseBounds.Y + 1, tab.CloseBounds.Width, tab.CloseBounds.Height), isf);
            }
        }

        if (_hoverNewTab)
        {
            using var p = Theme.RoundedRect(_newTabBounds, 14);
            using var br = new SolidBrush(Color.FromArgb(0xCF, 0xD3, 0xD9));
            g.FillPath(br, p);
        }
        using (var iconFont = Theme.IconFont(10f))
        using (var ibr = new SolidBrush(Theme.TabTextInactive))
        using (var isf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.DrawString("\uE710", iconFont, ibr,
                new RectangleF(_newTabBounds.X, _newTabBounds.Y, _newTabBounds.Width, _newTabBounds.Height), isf);
        }
    }

    private static void DrawFavicon(Graphics g, TabItem tab, Rectangle r)
    {
        string key = tab.IsNewTabPage ? "newtab" : (string.IsNullOrEmpty(tab.Url) ? tab.Title : tab.Url);
        int hash = 0;
        foreach (char c in key ?? "") hash = (hash * 31 + c) & 0x7FFFFFFF;
        Color bg = FaviconPalette[hash % FaviconPalette.Length];

        using var br = new SolidBrush(bg);
        using var path = Theme.RoundedRect(r, 8);
        g.FillPath(br, path);

        string label = Initial(tab);
        using var font = Theme.UiFont(7.5f, FontStyle.Bold);
        using var tb = new SolidBrush(Color.White);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(label, font, tb, new RectangleF(r.X, r.Y + 1, r.Width, r.Height), sf);
    }

    private static string Initial(TabItem tab)
    {
        if (tab.IsNewTabPage) return "P";
        string src = tab.Url;
        if (Uri.TryCreate(src, UriKind.Absolute, out var u) && u.Host.Length > 0) src = u.Host;
        else if (string.IsNullOrEmpty(src)) src = tab.Title;
        foreach (char c in src)
            if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
        return "P";
    }
}
