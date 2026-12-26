using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PBrowser;

/// <summary>
/// Chrome-style side panel: network path (proxy / PAC / DNS / site rules), trust mode explanation
/// and the connection diagnostics readout.
/// </summary>
public sealed class SettingsPanel : Panel
{
    private readonly Label _title = new();
    private readonly TextBox _proxyBox = new();
    private readonly TextBox _pacBox = new();
    private readonly CheckBox _systemProxy = new();
    private readonly ComboBox _dns = new();
    private readonly TextBox _nextDns = new();
    private readonly CheckBox _dot = new();
    private readonly TextBox _hosts = new();
    private readonly TextBox _siteBox = new();
    private readonly Button _runDiag = new();
    private readonly Button _clearSession = new();
    private readonly Button _save = new();
    private readonly Label _diag = new();
    private readonly Label _modeNote = new();

    public event Action? SaveRequested;
    public event Action? ClearSessionRequested;
    public event Func<Task>? DiagnosticsRequested;

    public SettingsPanel()
    {
        DoubleBuffered = true;
        AutoScroll = true;
        BackColor = Theme.PanelBg;
        Width = 392;

        _title.Text = "Network & trust";
        _title.Font = Theme.UiFont(13f);
        _title.ForeColor = Theme.Text;
        _title.AutoSize = true;
        _title.Location = new Point(18, 16);
        Controls.Add(_title);

        int y = 52;
        AddLabel("Network path", 18, y, bold: true);
        y += 24;

        _systemProxy.Text = "Use the system proxy / PAC from Windows";
        _systemProxy.Font = Theme.UiFont();
        _systemProxy.AutoSize = true;
        _systemProxy.Location = new Point(20, y);
        Controls.Add(_systemProxy);
        y += 30;

        AddLabel("Proxy server (http:// or socks5://)", 18, y);
        y += 20;
        StyleBox(_proxyBox, 18, y, 356, "http://proxy.example:8080");
        y += 38;

        AddLabel("PAC override URL", 18, y);
        y += 20;
        StyleBox(_pacBox, 18, y, 356, "http://proxy.example/proxy.pac");
        y += 38;

        AddLabel("Built-in DNS", 18, y);
        y += 20;
        _dns.DropDownStyle = ComboBoxStyle.DropDownList;
        _dns.Font = Theme.UiFont();
        _dns.Items.AddRange(new object[] { "System resolver (network filtered)", "Cloudflare DoH", "Quad9 DoH", "NextDNS DoH" });
        _dns.SetBounds(18, y, 200, 26);
        Controls.Add(_dns);

        _dot.Text = "Prefer DoT";
        _dot.Font = Theme.UiFont();
        _dot.AutoSize = true;
        _dot.Location = new Point(228, y + 4);
        Controls.Add(_dot);

        _nextDns.Font = Theme.UiFont();
        _nextDns.BorderStyle = BorderStyle.FixedSingle;
        _nextDns.SetBounds(292, y, 82, 24);
        _nextDns.PlaceholderText = "NextDNS id";
        Controls.Add(_nextDns);
        y += 36;

        AddLabel("Hosts overrides (host=ip, comma separated)", 18, y);
        y += 20;
        StyleBox(_hosts, 18, y, 356, "intranet.school=10.0.0.10");
        y += 38;

        AddLabel("Per-site rules (host=proxy | host=direct)", 18, y);
        y += 20;
        StyleBox(_siteBox, 18, y, 356, "example.com=direct ; *.internal=proxy");
        y += 40;

        _runDiag.Text = "Run connection diagnostics";
        StyleButton(_runDiag, 18, y, 190);
        _runDiag.Click += async (_, _) => { if (DiagnosticsRequested != null) await DiagnosticsRequested.Invoke(); };
        y += 40;

        _clearSession.Text = "Clear session";
        StyleButton(_clearSession, 18, y, 120);
        _clearSession.Click += (_, _) => ClearSessionRequested?.Invoke();
        y += 40;

        _save.Text = "Save profile";
        StyleButton(_save, 18, y, 120, primary: true);
        _save.Click += (_, _) => SaveRequested?.Invoke();
        y += 50;

        _modeNote.AutoSize = false;
        _modeNote.Font = Theme.UiFont(8.8f);
        _modeNote.ForeColor = Theme.MutedText;
        _modeNote.SetBounds(18, y, 356, 96);
        Controls.Add(_modeNote);

        _diag.AutoSize = false;
        _diag.Font = new Font("Consolas", 8.2f);
        _diag.ForeColor = Theme.Text;
        _diag.SetBounds(18, y + 100, 356, 220);
        _diag.Text = "";
        Controls.Add(_diag);
    }

    private void AddLabel(string text, int x, int y, bool bold = false)
    {
        var l = new Label
        {
            Text = text,
            Font = Theme.UiFont(9f, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = bold ? Theme.Text : Theme.MutedText,
            AutoSize = true,
            Location = new Point(x, y)
        };
        Controls.Add(l);
    }

    private static void StyleBox(TextBox box, int x, int y, int w, string placeholder)
    {
        box.Font = Theme.UiFont();
        box.BorderStyle = BorderStyle.FixedSingle;
        box.SetBounds(x, y, w, 26);
        box.PlaceholderText = placeholder;
    }

    private static void StyleButton(Button b, int x, int y, int w, bool primary = false)
    {
        b.SetBounds(x, y, w, 30);
        b.FlatStyle = FlatStyle.Flat;
        b.Font = Theme.UiFont(9f, primary ? FontStyle.Bold : FontStyle.Regular);
        b.FlatAppearance.BorderColor = primary ? Theme.Accent : Theme.Border;
        b.BackColor = primary ? Theme.Accent : Color.White;
        b.ForeColor = primary ? Color.White : Theme.Text;
    }

    public void LoadFrom(ProfileConfig cfg)
    {
        _systemProxy.Checked = cfg.Proxy.UseSystemProxy;
        _proxyBox.Text = cfg.Proxy.Server;
        _pacBox.Text = cfg.Proxy.PacUrl;
        _dns.SelectedIndex = Math.Clamp((int)cfg.Dns.Provider, 0, _dns.Items.Count - 1);
        _dot.Checked = cfg.Dns.UseDot;
        _nextDns.Text = cfg.Dns.NextDnsId;
        _hosts.Text = string.Join(", ", cfg.Dns.Hosts.Select(kv => $"{kv.Key}={kv.Value}"));
        _siteBox.Text = string.Join(" ; ", cfg.SiteRules.Select(kv => $"{kv.Key}={kv.Value}"));

        _modeNote.Text = cfg.Mode == TrustMode.Compatibility
            ? "Compatibility mode uses the Windows certificate store, so an inspecting proxy root installed by the network is trusted and HTTPS loads normally. DNS and proxy follow the Windows configuration unless overridden here."
            : "Detection mode validates every certificate against a bundled public root store instead of the Windows store. An intercepting proxy root is not trusted, so its certificates are reported in the banner and diagnostics rather than accepted.";
    }

    public ProfileConfig ReadInto(ProfileConfig baseCfg)
    {
        var cfg = new ProfileConfig
        {
            Mode = baseCfg.Mode,
            HomePage = baseCfg.HomePage,
            Proxy = new ProxyConfig
            {
                UseSystemProxy = _systemProxy.Checked,
                Server = _proxyBox.Text.Trim(),
                PacUrl = _pacBox.Text.Trim(),
                Username = baseCfg.Proxy.Username,
                Password = baseCfg.Proxy.Password
            },
            Dns = new DnsConfig
            {
                Provider = (DnsProvider)Math.Max(0, _dns.SelectedIndex),
                UseDot = _dot.Checked,
                NextDnsId = _nextDns.Text.Trim(),
                Hosts = new Dictionary<string, string>()
            },
            SiteRules = new Dictionary<string, string>()
        };

        foreach (var entry in _hosts.Text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = entry.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0)
                cfg.Dns.Hosts[parts[0]] = parts[1];
        }

        foreach (var entry in _siteBox.Text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = entry.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Length > 0)
                cfg.SiteRules[parts[0]] = parts[1].ToLowerInvariant();
        }

        return cfg;
    }

    public void ShowDiagnostics(string text)
    {
        _diag.Text = text;
    }

    public void SetDiagnosticsBusy(bool busy)
    {
        _runDiag.Enabled = !busy;
        if (busy) _diag.Text = "Probing DNS, transport and certificate chain…";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawLine(pen, 0, 0, 0, Height);
    }

    protected override void OnScroll(ScrollEventArgs se)
    {
        base.OnScroll(se);
        Invalidate();
    }
}
