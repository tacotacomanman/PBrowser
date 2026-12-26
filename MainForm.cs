using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PBrowser;

public sealed class MainForm : Form
{
    private const int WmNcLButtonDown = 0x00A1;
    private const int WmNcHitTest = 0x0084;
    private const int HtCaption = 2;
    private const int ResizeBorder = 5;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private readonly string _baseDir;
    private ProfileConfig _cfg;
    private CoreWebView2Environment? _env;
    private bool _engineReady;

    private readonly TabStrip _tabStrip = new();
    private readonly Panel _frame = new();
    private readonly Panel _top = new();
    private readonly BrowserToolbar _toolbar = new();
    private readonly ToolbarButton _minButton = new();
    private readonly ToolbarButton _maxButton = new();
    private readonly ToolbarButton _closeButton = new();
    private readonly Panel _banner = new();
    private readonly Label _bannerText = new();
    private readonly ToolbarButton _bannerClose = new();
    private readonly Panel _contentHost = new();
    private readonly SettingsPanel _settings = new();
    private readonly ToolbarButton _settingsClose = new();

    private int _active;
    private bool _switching;
    private bool _closing;

    private sealed class TabSession
    {
        public WebView2? View;
        public bool Created;
    }

    private readonly List<TabSession> _sessions = new();

    public MainForm(string baseDir)
    {
        _baseDir = baseDir;
        _cfg = ConfigStore.Load(baseDir, TrustMode.Compatibility);

        Text = Theme.AppName;
        Icon = Theme.AppIcon;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280, 860);
        MinimumSize = new Size(820, 560);
        BackColor = Theme.Frame;
        KeyPreview = true;
        DoubleBuffered = true;
        Padding = new Padding(ResizeBorder, ResizeBorder, ResizeBorder, ResizeBorder);

        BuildLayout();
        UpdateModeUi();

        Load += async (_, _) =>
        {
            try
            {
                await EnsureEngineAsync();
            }
            catch
            {
                return;
            }
            if (!_switching) await NewTabAsync(activate: true, navigateHome: true);
        };

        FormClosing += OnFormClosing;
        Shown += (_, _) => { Activate(); };
        KeyDown += OnFormKeyDown;
    }

    // ------------------------------------------------------------------ layout

    private void BuildLayout()
    {
        _frame.Dock = DockStyle.Fill;
        _frame.BackColor = Theme.Frame;
        Controls.Add(_frame);

        foreach (var (b, glyph) in new[]
                 {
                     (_minButton, "\uE921"),
                     (_maxButton, "\uE922"),
                     (_closeButton, "\uE8BB")
                 })
        {
            b.Glyph = glyph;
            b.GlyphSize = 9.5f;
            b.HoverRadius = 0;
            b.Size = new Size(46, 40);
            b.TabStop = false;
            _frame.Controls.Add(b);
            b.BringToFront();
        }
        _closeButton.HoverBackColor = Color.FromArgb(0xC4, 0x2B, 0x1C);
        _closeButton.HoverGlyphColor = Color.White;

        _minButton.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maxButton.Click += (_, _) => ToggleMaximize();
        _closeButton.Click += (_, _) => Close();

        var top = _top;
        top.BackColor = Theme.Frame;
        top.Controls.Add(_toolbar);
        top.Controls.Add(_tabStrip);
        _frame.Controls.Add(top);

        _tabStrip.TabSelected += index => SelectTab(index);
        _tabStrip.TabCloseRequested += index => _ = CloseTab(index);
        _tabStrip.NewTabRequested += async () => await NewTabAsync(activate: true, navigateHome: true);
        _tabStrip.ToggleMaximizeRequested += ToggleMaximize;

        _toolbar.Back.Click += (_, _) => { if (ActiveSession() is { Created: true, View: { } v } && v.CanGoBack) v.GoBack(); };
        _toolbar.Forward.Click += (_, _) => { if (ActiveSession() is { Created: true, View: { } v } && v.CanGoForward) v.GoForward(); };
        _toolbar.Reload.Click += (_, _) => ToggleReload();
        _toolbar.Home.Click += (_, _) => Navigate(ConfigStore.NewTabUrl(_baseDir, _cfg.Mode));
        _toolbar.Omnibox.Submitted += (_, _) => NavigateFromOmnibox();
        _toolbar.ModeChipClicked += async () => await ToggleModeAsync();
        _toolbar.MenuClicked += ShowMenu;

        _banner.BackColor = Theme.BannerWarn;
        _banner.Visible = false;
        _bannerText.TextAlign = ContentAlignment.MiddleLeft;
        _bannerText.Padding = new Padding(16, 0, 36, 0);
        _bannerText.Font = Theme.UiFont();
        _bannerText.ForeColor = Theme.BannerWarnText;
        _banner.Controls.Add(_bannerText);
        _bannerClose.Glyph = "\uE8BB";
        _bannerClose.GlyphSize = 7.5f;
        _bannerClose.Size = new Size(28, 28);
        _bannerClose.HoverRadius = 14;
        _bannerClose.Click += (_, _) => { _banner.Visible = false; LayoutMain(); };
        _banner.Controls.Add(_bannerClose);
        _bannerClose.BringToFront();

        _contentHost.BackColor = Color.White;
        _contentHost.Padding = new Padding(0);

        _frame.Controls.Add(_contentHost);
        _frame.Controls.Add(_banner);
        _frame.Controls.Add(top);

        _settings.Visible = false;
        _settings.SaveRequested += async () => await SaveSettingsAsync();
        _settings.ClearSessionRequested += ClearSession;
        _settings.DiagnosticsRequested += RunDiagnosticsAsync;
        _frame.Controls.Add(_settings);

        _settingsClose.Glyph = "\uE8BB";
        _settingsClose.GlyphSize = 7.5f;
        _settingsClose.Size = new Size(28, 28);
        _settingsClose.HoverRadius = 14;
        _settingsClose.SurfaceColor = Theme.PanelBg;
        _settingsClose.TabStop = false;
        _settingsClose.Visible = false;
        _settingsClose.Click += (_, _) => HideSettings();
        _frame.Controls.Add(_settingsClose);
        _settingsClose.BringToFront();

        _closeButton.BringToFront();
        _maxButton.BringToFront();
        _minButton.BringToFront();

        LayoutMain();
    }

    private void LayoutMain()
    {
        if (_frame == null) return;
        int w = Math.Max(0, _frame.ClientSize.Width);
        int h = Math.Max(0, _frame.ClientSize.Height);
        const int topH = 86;
        int bannerH = _banner.Visible ? 36 : 0;
        int settingsW = _settings.Visible ? _settings.Width : 0;

        _top.SetBounds(0, 0, w, topH);
        _tabStrip.SetBounds(0, 0, w, 40);
        _toolbar.SetBounds(0, 40, w, 46);

        _banner.SetBounds(0, topH, w, 36);
        _bannerClose.Location = new Point(Math.Max(0, w - 36), 4);

        int bodyY = topH + bannerH;
        int bodyH = Math.Max(0, h - bodyY);
        _contentHost.SetBounds(0, bodyY, Math.Max(0, w - settingsW), bodyH);
        _settings.SetBounds(Math.Max(0, w - settingsW), bodyY, settingsW, bodyH);
        _settingsClose.Visible = _settings.Visible;
        _settingsClose.Location = new Point(Math.Max(0, w - 42), bodyY + 10);
        if (_settings.Visible) _settingsClose.BringToFront();

        _closeButton.Location = new Point(Math.Max(0, w - 46), 0);
        _maxButton.Location = new Point(Math.Max(0, _closeButton.Left - 46), 0);
        _minButton.Location = new Point(Math.Max(0, _maxButton.Left - 46), 0);

        _tabStrip.Relayout();
        _toolbar.LayoutChildren();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutMain();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            // Windows 11 rounds the frameless window; older Windows ignores the attribute.
            int preference = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(Handle, 33, ref preference, sizeof(int));
        }
        catch
        {
        }
    }

    // ------------------------------------------------------------------ engine

    private async Task EnsureEngineAsync()
    {
        if (_engineReady) return;
        string dataDir = ConfigStore.WebViewDataDir(_baseDir, _cfg.Mode);
        var options = WebViewEnvironment.BuildOptions(_cfg);
        try
        {
            _env = await CoreWebView2Environment.CreateAsync(null, dataDir, options);
            _engineReady = true;
        }
        catch (Exception ex)
        {
            ShowBanner("The WebView2 runtime is missing or could not start (" + ex.Message + "). " +
                       "Run MicrosoftEdgeWebView2Setup.exe from this folder, then restart " + Theme.AppName + ".", error: true);
            throw;
        }
    }

    private async Task EnsureSessionAsync(TabSession s)
    {
        if (s.View != null) return;
        await EnsureEngineAsync();

        var view = new WebView2
        {
            Dock = DockStyle.Fill,
            Visible = false
        };
        _contentHost.Controls.Add(view);
        try
        {
            await view.EnsureCoreWebView2Async(_env);
        }
        catch (Exception ex)
        {
            RemoveTabSilently(s);
            ShowBanner("Browser engine failed to start: " + ex.Message, error: true);
            return;
        }

        var core = view.CoreWebView2;
        s.View = view;
        s.Created = true;

        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = true;
        core.Settings.IsStatusBarEnabled = false;

        BindTabEvents(s);
    }

    private void BindTabEvents(TabSession s)
    {
        var core = s.View!.CoreWebView2;

        core.NavigationStarting += (_, e) =>
        {
            var item = TabItemFor(s);
            if (item != null)
            {
                item.Loading = true;
                _tabStrip.Invalidate();
            }
            if (IsActive(s)) ApplyNavState();
            if (e.Uri.StartsWith("http", StringComparison.OrdinalIgnoreCase)) ClearBanner();
        };

        core.NavigationCompleted += async (_, e) =>
        {
            var item = TabItemFor(s);
            if (item == null) return;
            item.Loading = false;
            item.Url = core.Source;
            _tabStrip.Invalidate();

            if (IsActive(s))
            {
                _toolbar.Omnibox.SetUrlIfIdle(core.Source);
                ApplyNavState();
                if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    ShowBanner($"This page could not be loaded ({e.WebErrorStatus}). Check the proxy, DNS and mode in Settings.", error: true);
            }

            if (e.IsSuccess && core.Source.StartsWith("http", StringComparison.OrdinalIgnoreCase) && _cfg.Mode == TrustMode.Detection)
                await EvaluateAndReportAsync(core.Source);
        };

        core.DocumentTitleChanged += (_, _) =>
        {
            var item = TabItemFor(s);
            if (item == null) return;
            item.Title = string.IsNullOrEmpty(core.DocumentTitle) ? "New Tab" : core.DocumentTitle;
            _tabStrip.Invalidate();
            if (IsActive(s)) Text = $"{item.Title} - {Theme.AppName}";
        };

        core.SourceChanged += (_, _) =>
        {
            var item = TabItemFor(s);
            if (item == null) return;
            item.Url = core.Source;
            if (IsActive(s)) _toolbar.Omnibox.SetUrlIfIdle(core.Source);
            _tabStrip.Invalidate();
        };

        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            string url = e.Uri;
            BeginInvoke(async () =>
            {
                await NewTabAsync(activate: true, navigateTo: url);
            });
        };
    }

    private TabSession? ActiveSession() => _active >= 0 && _active < _sessions.Count ? _sessions[_active] : null;

    private bool IsActive(TabSession s) => ActiveSession() == s;

    private TabStrip.TabItem? TabItemFor(TabSession s)
    {
        int i = _sessions.IndexOf(s);
        return i >= 0 && i < _tabStrip.Tabs.Count ? _tabStrip.Tabs[i] : null;
    }

    private void ApplyNavState()
    {
        var s = ActiveSession();
        var view = s is { Created: true } ? s.View : null;
        bool loading = s != null && _tabStrip.Tabs.Count > _active && _tabStrip.Tabs[_active].Loading;
        _toolbar.SetNavState(
            view != null && view.CanGoBack,
            view != null && view.CanGoForward,
            loading);
    }

    // ------------------------------------------------------------------ tabs

    private async Task NewTabAsync(bool activate, bool navigateHome = false, string? navigateTo = null)
    {
        // Reuse an untouched new tab instead of piling up blank tabs.
        for (int i = 0; i < _sessions.Count; i++)
        {
            if (_sessions[i].View == null && _tabStrip.Tabs[i].IsNewTabPage)
            {
                if (activate) SelectTab(i);
                if (navigateTo != null) await NavigateInActiveAsync(navigateTo);
                else if (navigateHome) await EnsureSessionAsync(_sessions[i]);
                return;
            }
        }

        var session = new TabSession();
        int index = _sessions.Count;
        _sessions.Add(session);
        _tabStrip.Tabs.Add(new TabStrip.TabItem { Title = "New Tab", IsNewTabPage = true, Url = "" });
        _tabStrip.Relayout();

        if (activate || _active < 0) SelectTab(index, ensure: false);
        await EnsureSessionAsync(session);

        if (IsActive(session))
        {
            if (navigateTo != null) await NavigateInActiveAsync(navigateTo);
            else if (navigateHome) Navigate(ConfigStore.NewTabUrl(_baseDir, _cfg.Mode));
        }

        ActivateTabView(ActiveSession());
    }

    private void SelectTab(int index, bool ensure = true)
    {
        if (index < 0 || index >= _sessions.Count) return;
        _active = index;
        _tabStrip.ActiveIndex = index;
        _tabStrip.Invalidate();

        var s = _sessions[index];
        ActivateTabView(s);
        var item = _tabStrip.Tabs[index];
        Text = $"{item.Title} - {Theme.AppName}";
        _toolbar.Omnibox.Url = item.IsNewTabPage && s.View == null ? "" : item.Url;
        ApplyNavState();

        if (ensure && !s.Created) _ = EnsureSessionAsync(s);
    }

    private void ActivateTabView(TabSession? s)
    {
        foreach (var ss in _sessions)
            if (ss.View != null && ss != s)
                ss.View.Visible = false;
        if (s?.View != null) s.View.Visible = true;
    }

    private async Task CloseTab(int index)
    {
        if (index < 0 || index >= _sessions.Count) return;
        if (_sessions.Count == 1)
        {
            Close();
            return;
        }

        var s = _sessions[index];
        _sessions.RemoveAt(index);
        _tabStrip.Tabs.RemoveAt(index);
        DisposeSession(s);

        if (_active >= _sessions.Count) _active = _sessions.Count - 1;
        if (index < _active) _active--;
        _tabStrip.Relayout();
        SelectTab(_active);
        await Task.CompletedTask;
    }

    private void RemoveTabSilently(TabSession s)
    {
        int i = _sessions.IndexOf(s);
        if (i < 0) return;
        _sessions.RemoveAt(i);
        _tabStrip.Tabs.RemoveAt(i);
        _tabStrip.Relayout();
        if (_active >= _sessions.Count) _active = _sessions.Count - 1;
        _tabStrip.ActiveIndex = _active;
        _tabStrip.Invalidate();
    }

    private void DisposeSession(TabSession s)
    {
        if (s.View != null)
        {
            var v = s.View;
            s.View = null;
            try
            {
                _contentHost.Controls.Remove(v);
                v.Dispose();
            }
            catch { }
        }
        s.Created = false;
    }

    // ------------------------------------------------------------------ navigation

    private async Task NavigateInActiveAsync(string url)
    {
        var s = ActiveSession();
        if (s == null) return;
        await EnsureSessionAsync(s);
        if (s.View?.CoreWebView2 == null) return;
        var item = TabItemFor(s);
        if (item != null)
        {
            item.IsNewTabPage = false;
            item.Url = url;
        }
        s.View.CoreWebView2.Navigate(url);
    }

    private void Navigate(string url)
    {
        var s = ActiveSession();
        if (s == null) return;
        if (!s.Created)
        {
            _ = NavigateInActiveAsync(url);
            return;
        }
        if (s.View?.CoreWebView2 == null) return;
        s.View.CoreWebView2.Navigate(url);
    }

    private void NavigateFromOmnibox()
    {
        string text = _toolbar.Omnibox.Url.Trim();
        if (text.Length == 0) return;

        string target;
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
        {
            target = text;
        }
        else if (!text.Contains(' ') && (text.Contains('.') || text.Equals("localhost", StringComparison.OrdinalIgnoreCase)))
        {
            target = "https://" + text;
        }
        else
        {
            target = "https://www.google.com/search?q=" + Uri.EscapeDataString(text);
        }

        _toolbar.Omnibox.Url = target;
        Navigate(target);
        _toolbar.Omnibox.FocusUrl();
    }

    private void ToggleReload()
    {
        var s = ActiveSession();
        if (s is { Created: true, View: { } v })
        {
            if (_tabStrip.Tabs.Count > _active && _tabStrip.Tabs[_active].Loading) v.CoreWebView2.Stop();
            else v.CoreWebView2.Reload();
        }
        else
        {
            _ = NavigateInActiveAsync(ConfigStore.NewTabUrl(_baseDir, _cfg.Mode));
        }
    }

    // ------------------------------------------------------------------ modes

    private async Task ToggleModeAsync()
    {
        if (_switching) return;
        _switching = true;
        Cursor = Cursors.WaitCursor;
        try
        {
            TrustMode next = _cfg.Mode == TrustMode.Compatibility ? TrustMode.Detection : TrustMode.Compatibility;

            // Save any edits into the current mode's profile first.
            if (_settings.Visible) _cfg = _settings.ReadInto(_cfg);
            ConfigStore.Save(_baseDir, _cfg);

            await CloseAllSessionsAndEnvironmentAsync();
            _cfg = ConfigStore.Load(_baseDir, next);
            _settings.LoadFrom(_cfg);
            UpdateModeUi();

            await EnsureEngineAsync();
            await NewTabAsync(activate: true, navigateHome: true);
        }
        catch (Exception ex)
        {
            ShowBanner("Could not switch trust mode: " + ex.Message, error: true);
        }
        finally
        {
            Cursor = Cursors.Default;
            _switching = false;
        }
    }

    private void UpdateModeUi()
    {
        _toolbar.ModeChip.Detection = _cfg.Mode == TrustMode.Detection;
        if (_cfg.Mode == TrustMode.Detection)
            ShowBanner("Detection mode: certificates are validated against the bundled public roots, not the Windows store. Interception is reported in the banner and diagnostics instead of being trusted.", error: false);
        else
            ClearBanner();
    }

    private void DisposeAllSessions()
    {
        foreach (var s in _sessions)
            DisposeSession(s);
        _sessions.Clear();
        _tabStrip.Tabs.Clear();
        _tabStrip.ActiveIndex = -1;
        _active = -1;
    }

    private async Task CloseAllSessionsAndEnvironmentAsync()
    {
        DisposeAllSessions();
        _engineReady = false;
        _env = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        // Give the WebView2 browser process a moment to release its user data folder.
        await Task.Delay(250);
    }

    // ------------------------------------------------------------------ banner

    private void ShowBanner(string message, bool error)
    {
        _banner.BackColor = error ? Theme.BannerError : Theme.BannerWarn;
        _bannerText.ForeColor = error ? Theme.BannerErrorText : Theme.BannerWarnText;
        _bannerText.Text = message;
        _banner.Visible = true;
        LayoutMain();
    }

    private void ClearBanner()
    {
        _banner.Visible = false;
        _bannerText.Text = "";
        LayoutMain();
    }

    // ------------------------------------------------------------------ detection

    private async Task EvaluateAndReportAsync(string url)
    {
        try
        {
            var d = new Diagnostics(_cfg);
            var rep = await d.ProbeAsync(url, new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token);
            if (_cfg.Mode == TrustMode.Detection)
            {
                if (rep.Issues.Count > 0)
                    ShowBanner("TLS interception detected for " + rep.Host + ": " + rep.Issues[0].Reason + " Issuer: " + rep.Issues[0].Issuer, error: true);
                else
                    ClearBanner();
            }
        }
        catch { }
    }

    // ------------------------------------------------------------------ settings

    private async Task SaveSettingsAsync()
    {
        try
        {
            _cfg = _settings.ReadInto(_cfg);
            ConfigStore.Save(_baseDir, _cfg);
            BannerInfo("Profile saved. Restarting the browser engine to apply the network settings…");
            await CloseAllSessionsAndEnvironmentAsync();
            _settings.LoadFrom(_cfg);
            UpdateModeUi();
            await NewTabAsync(activate: true, navigateHome: true);
        }
        catch (Exception ex)
        {
            ShowBanner("Could not apply settings: " + ex.Message, error: true);
        }
    }

    private async void ClearSession()
    {
        try
        {
            if (_settings.Visible) { _cfg = _settings.ReadInto(_cfg); ConfigStore.Save(_baseDir, _cfg); }
            await CloseAllSessionsAndEnvironmentAsync();
            ConfigStore.ClearSession(_baseDir, _cfg.Mode);
            BannerInfo("Session data cleared for the " + _cfg.Mode + " profile.");
            await NewTabAsync(activate: true, navigateHome: true);
        }
        catch (Exception ex)
        {
            ShowBanner("Could not clear session: " + ex.Message, error: true);
        }
    }

    private void BannerInfo(string message) => ShowBanner(message, error: false);

    private async Task RunDiagnosticsAsync()
    {
        _settings.SetDiagnosticsBusy(true);
        try
        {
            _cfg = _settings.ReadInto(_cfg);
            ConfigStore.Save(_baseDir, _cfg);

            string probe = _toolbar.Omnibox.Url.Trim();
            if (probe.Length == 0 || !probe.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                string s = ActiveSession()?.View?.CoreWebView2?.Source ?? "";
                probe = s.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? s : _cfg.HomePage;
            }
            if (!probe.StartsWith("http", StringComparison.OrdinalIgnoreCase)) probe = "https://example.com/";

            var d = new Diagnostics(_cfg);
            var rep = await d.ProbeAsync(probe, new CancellationTokenSource(TimeSpan.FromSeconds(12)).Token);

            string summary = $"Host: {rep.Host}\r\n" +
                             $"Mode: {_cfg.Mode}\r\n" +
                             $"Path: {rep.Path}\r\n" +
                             $"DNS: {rep.DnsResult}\r\n" +
                             $"Cert: {rep.CertSummary}\r\n" +
                             $"UDP/QUIC: {(rep.UdpLikely ? "looks reachable" : "blocked or unreliable; the engine uses TCP")}";

            if (rep.Issues.Count > 0)
                summary += "\r\n\r\nINTERCEPTION DETECTED: " + rep.Issues[0].Reason + " Issuer: " + rep.Issues[0].Issuer;
            if (rep.Notes.Length > 0)
                summary += "\r\n\r\n" + rep.Notes;

            _settings.ShowDiagnostics(summary);

            if (rep.Issues.Count > 0)
                ShowBanner("MITM warning: " + rep.Issues[0].Reason + " (" + rep.Issues[0].Issuer + ")", error: true);
            else if (rep.Notes.Contains("UDP 443 appears blocked", StringComparison.Ordinal))
                ShowBanner("UDP 443 appears blocked; QUIC is unavailable and the browser will use TCP 443.", error: false);
        }
        catch (Exception ex)
        {
            _settings.ShowDiagnostics("Diagnostics error: " + ex.Message);
        }
        finally
        {
            _settings.SetDiagnosticsBusy(false);
        }
    }

    // ------------------------------------------------------------------ menu

    private void ShowMenu()
    {
        var menu = new ContextMenuStrip
        {
            Font = Theme.UiFont(9.5f),
            Renderer = new ToolStripProfessionalRenderer(new ChromeColorTable()),
            ShowImageMargin = false,
            Padding = new Padding(4),
            DropShadowEnabled = true
        };
        var net = menu.Items.Add("Network && trust");
        net.Click += (_, _) => ToggleSettings();

        menu.Items.Add(new ToolStripSeparator());

        var diag = menu.Items.Add("Connection diagnostics…");
        diag.Click += (_, _) => { ShowSettings(); _ = RunDiagnosticsAsync(); };

        var clear = menu.Items.Add("Clear this profile's session");
        clear.Click += (_, _) => ClearSession();

        var switchMode = menu.Items.Add("Switch mode");
        switchMode.Click += async (_, _) => await ToggleModeAsync();

        menu.Items.Add(new ToolStripSeparator());

        var newTab = menu.Items.Add("New tab");
        newTab.Click += async (_, _) => await NewTabAsync(activate: true, navigateHome: true);

        var full = menu.Items.Add(WindowState == FormWindowState.Maximized ? "Restore window" : "Maximize window");
        full.Click += (_, _) => ToggleMaximize();

        menu.Items.Add(new ToolStripSeparator());

        var about = menu.Items.Add("About " + Theme.AppName + "…");
        about.Click += (_, _) => ShowAbout();

        var exit = menu.Items.Add("Exit");
        exit.Click += (_, _) => Close();

        menu.Show(_toolbar.Menu, new Point(_toolbar.Menu.Width, _toolbar.Menu.Height + 4), ToolStripDropDownDirection.BelowLeft);
    }

    private void ShowAbout()
    {
        using var dialog = new AboutDialog();
        dialog.ShowDialog(this);
    }

    private void ToggleSettings()
    {
        if (_settings.Visible) HideSettings();
        else ShowSettings();
    }

    private void ShowSettings()
    {
        _settings.LoadFrom(_cfg);
        _settings.Visible = true;
        LayoutMain();
    }

    private void HideSettings()
    {
        _settings.Visible = false;
        LayoutMain();
    }

    // ------------------------------------------------------------------ window chrome

    private void ToggleMaximize()
    {
        if (WindowState == FormWindowState.Maximized)
        {
            WindowState = FormWindowState.Normal;
            Padding = new Padding(ResizeBorder, ResizeBorder, ResizeBorder, ResizeBorder);
        }
        else
        {
            MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
            WindowState = FormWindowState.Maximized;
            Padding = new Padding(0);
        }
        RepositionWindowButtons();
    }

    private void RepositionWindowButtons()
    {
        LayoutMain();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmNcHitTest && WindowState == FormWindowState.Normal)
        {
            base.WndProc(ref m);
            if ((int)m.Result == 1) // HTCLIENT
            {
                int lp = (int)m.LParam;
                int sx = (short)(lp & 0xFFFF);
                int sy = (short)((lp >> 16) & 0xFFFF);
                Point p = PointToClient(new Point(sx, sy));
                int w = ClientSize.Width;
                int h = ClientSize.Height;
                int b = ResizeBorder;
                bool left = p.X < b, right = p.X >= w - b;
                bool top = p.Y < b, bottom = p.Y >= h - b;
                int hit = 0;
                if (top && left) hit = 13;        // HTTOPLEFT
                else if (top && right) hit = 14;  // HTTOPRIGHT
                else if (bottom && left) hit = 16; // HTBOTTOMLEFT
                else if (bottom && right) hit = 17; // HTBOTTOMRIGHT
                else if (left) hit = 10;          // HTLEFT
                else if (right) hit = 11;         // HTRIGHT
                else if (top) hit = 12;           // HTTOP
                else if (bottom) hit = 15;        // HTBOTTOM
                if (hit != 0) m.Result = (IntPtr)hit;
            }
            return;
        }
        if (m.Msg == WmNcLButtonDown && (int)m.WParam == HtCaption && WindowState == FormWindowState.Maximized)
        {
            // Chrome restores a maximized window when its tab strip is dragged.
            Point p = PointToClient(Cursor.Position);
            if (p.Y < Padding.Top + _tabStrip.Height)
            {
                ToggleMaximize();
                return;
            }
        }
        base.WndProc(ref m);
    }

    private async void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_closing) return;
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            _closing = true;
            try
            {
                if (_settings.Visible) { _cfg = _settings.ReadInto(_cfg); ConfigStore.Save(_baseDir, _cfg); }
                DisposeAllSessions();
            }
            catch { }
            BeginInvoke(new Action(() => Close()));
        }
    }

    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            if (_settings.Visible)
            {
                HideSettings();
                e.Handled = true;
                return;
            }
            if (ActiveSession() is { Created: true, View: { } v } &&
                _tabStrip.Tabs.Count > _active && _tabStrip.Tabs[_active].Loading)
            {
                v.CoreWebView2.Stop();
                e.Handled = true;
                return;
            }
        }
        if (e.Control && e.KeyCode == Keys.T) { _ = NewTabAsync(true, true); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.W) { _ = CloseTab(_active); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.L) { _toolbar.Omnibox.FocusUrl(); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.R) { ToggleReload(); e.Handled = true; }
        else if (e.Control && e.Shift && e.KeyCode == Keys.N) { ShowSettings(); e.Handled = true; }
        else if (e.KeyCode == Keys.F5) { ToggleReload(); e.Handled = true; }
        else if (e.Alt && e.KeyCode == Keys.Left) { _toolbar.Back.PerformClick(); e.Handled = true; }
        else if (e.Alt && e.KeyCode == Keys.Right) { _toolbar.Forward.PerformClick(); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.Tab && e.Shift) { SelectTab((_active - 1 + Math.Max(1, _sessions.Count)) % Math.Max(1, _sessions.Count)); e.Handled = true; }
        else if (e.Control && (e.KeyCode == Keys.Tab || e.KeyCode == Keys.PageDown)) { SelectTab((_active + 1) % Math.Max(1, _sessions.Count)); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.PageUp) { SelectTab((_active - 1 + Math.Max(1, _sessions.Count)) % Math.Max(1, _sessions.Count)); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.D1) { SelectTab(0); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.D2) { SelectTab(1); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.D3) { SelectTab(2); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.D4) { SelectTab(3); e.Handled = true; }
        else if (e.Control && e.KeyCode == Keys.D5) { SelectTab(4); e.Handled = true; }
    }
}
