using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Browser;

public sealed class MainForm : Form
{
    private sealed class BrowserTab
    {
        public required WebView2 View { get; init; }
        public required Button Button { get; init; }
        public string Title { get; set; } = "Новая вкладка";
        public string Url { get; set; } = string.Empty;
    }

    private readonly Panel _topBar = new() { Dock = DockStyle.Top, Height = 46, BackColor = Color.FromArgb(31, 25, 43) };
    private readonly FlowLayoutPanel _tabStrip = new() { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.FromArgb(31, 25, 43), Padding = new Padding(8, 4, 0, 3) };
    private readonly Panel _addressBar = new() { Dock = DockStyle.Top, Height = 54, BackColor = Color.FromArgb(29, 25, 40), Padding = new Padding(12, 8, 12, 8) };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 25) };
    private readonly TextBox _address = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5f), BackColor = Color.FromArgb(43, 47, 56), ForeColor = Color.White, PlaceholderText = "Введите адрес или поисковый запрос" };
    private readonly Button _back = MakeButton("‹", "Назад");
    private readonly Button _forward = MakeButton("›", "Вперёд");
    private readonly Button _reload = MakeButton("⟳", "Обновить");
    private readonly Button _home = MakeButton("⌂", "Новая вкладка");
    private readonly Button _newTab = MakeButton("+", "Новая вкладка");
    private readonly Button _closeAll = MakeButton("××", "Закрыть все вкладки");
    private readonly Button _settingsButton = MakeButton("⚙", "Настройки");
    private readonly FlowLayoutPanel _nav = new() { Dock = DockStyle.Left, Width = 226, WrapContents = false, Padding = new Padding(3, 0, 3, 0), BackColor = Color.Transparent };
    private readonly BrowserSettings _settings = BrowserSettings.Load();
    private readonly Button _minimize = MakeButton("—", "Свернуть");
    private readonly Button _maximize = MakeButton("□", "Развернуть");
    private readonly Button _closeWindow = MakeButton("×", "Закрыть окно");
    private readonly Label _appMark = new() { Text = "◈", ForeColor = Color.FromArgb(180, 155, 255), Font = new Font("Segoe UI", 15, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Width = 36, Dock = DockStyle.Left };
    private readonly FlowLayoutPanel _windowButtons = new() { Dock = DockStyle.Right, Width = 138, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0), BackColor = Color.FromArgb(25, 27, 33) };
    private readonly List<BrowserTab> _tabs = new();
    private BrowserTab? _active;
    private const int PreparingDelayMs = 400;

    private static Task<CoreWebView2Environment>? _environmentTask;
    private bool _changingAddress;
    private const int WmNcHitTest = 0x84;
    private const int HtLeft = 10, HtRight = 11, HtTop = 12, HtTopLeft = 13, HtTopRight = 14, HtBottom = 15, HtBottomLeft = 16, HtBottomRight = 17;

    [DllImport("user32.dll")] private static extern short GetKeyState(int keyCode);
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    public MainForm()
    {
        Text = "Browser";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(800, 520);
        Size = new Size(1280, 800);
        KeyPreview = true;
        BuildChrome();
        Controls.Add(_content);
        Controls.Add(_addressBar);
        Controls.Add(_topBar);

        _newTab.Click += async (_, _) => await CreateTabAsync();
        _closeAll.Click += async (_, _) => await CloseAllTabsAsync();
        _back.Click += (_, _) => NavigateHistory(-1);
        _forward.Click += (_, _) => NavigateHistory(1);
        _reload.Click += (_, _) => _active?.View.CoreWebView2?.Reload();
        _home.Click += (_, _) => GoHome();
        _settingsButton.Click += (_, _) => OpenSettings();
        _address.KeyDown += AddressKeyDown;
        KeyDown += MainFormKeyDown;
        _minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maximize.Click += (_, _) => ToggleMaximize();
        _closeWindow.Click += (_, _) => Close();
        Shown += async (_, _) => await CreateTabAsync();
        FormClosed += (_, _) =>
        {
            foreach (var tab in _tabs) tab.View.Dispose();
        };
    }

    private void BuildChrome()
    {
        _tabStrip.Controls.Add(_newTab);
        _tabStrip.Controls.Add(_closeAll);
        _topBar.Controls.Add(_tabStrip);
        _topBar.Controls.Add(_appMark);
        _windowButtons.Controls.AddRange(new Control[] { _minimize, _maximize, _closeWindow });
        _topBar.Controls.Add(_windowButtons);
        foreach (var control in new Control[] { _appMark, _tabStrip })
        {
            control.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } };
        }

        _nav.Controls.AddRange(new Control[] { _back, _forward, _reload, _home, _settingsButton });
        var addressFrame = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(49, 39, 67), Padding = new Padding(16, 9, 16, 7), Margin = new Padding(10, 3, 10, 3) };
        addressFrame.Controls.Add(_address);
        _addressBar.Controls.Add(addressFrame);
        _addressBar.Controls.Add(_nav);
        _topBar.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(_topBar.ClientRectangle,
                Color.FromArgb(43, 31, 65), Color.FromArgb(26, 28, 40), 0f);
            e.Graphics.FillRectangle(brush, _topBar.ClientRectangle);
        };
        _addressBar.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(_addressBar.ClientRectangle,
                Color.FromArgb(37, 31, 53), Color.FromArgb(25, 28, 39), 0f);
            e.Graphics.FillRectangle(brush, _addressBar.ClientRectangle);
        };
        ApplyRoundedRegion(addressFrame, 18);
        ApplyRoundedRegion(_address, 10);
        foreach (var button in new[] { _back, _forward, _reload, _home, _newTab, _closeAll, _settingsButton })
            ApplyRoundedRegion(button, 11);
        ApplyTheme();
    }

    private static void ApplyRoundedRegion(Control control, int radius)
    {
        void UpdateRegion()
        {
            if (control.Width < 2 || control.Height < 2) return;
            var diameter = Math.Min(radius * 2, Math.Min(control.Width, control.Height));
            using var path = new GraphicsPath();
            path.AddArc(0, 0, diameter, diameter, 180, 90);
            path.AddArc(control.Width - diameter, 0, diameter, diameter, 270, 90);
            path.AddArc(control.Width - diameter, control.Height - diameter, diameter, diameter, 0, 90);
            path.AddArc(0, control.Height - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            control.Region = new Region(path);
        }
        UpdateRegion();
        control.Resize += (_, _) => UpdateRegion();
    }

    private static Button MakeButton(string text, string tooltip)
    {
        var button = new Button { Text = text, Width = 42, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(38, 31, 52), ForeColor = Color.FromArgb(240, 233, 255), Font = new Font("Segoe UI", 11), Margin = new Padding(2), Cursor = Cursors.Hand, TabStop = false };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(79, 57, 108);
        button.AccessibleDescription = tooltip;
        var tip = new ToolTip();
        tip.SetToolTip(button, tooltip);
        return button;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmNcHitTest)
        {
            base.WndProc(ref m);
            if ((int)m.Result == 1)
            {
                var p = PointToClient(new Point(m.LParam.ToInt32() & 0xFFFF, (m.LParam.ToInt32() >> 16) & 0xFFFF));
                const int grip = 7;
                if (p.X <= grip && p.Y <= grip) m.Result = (IntPtr)HtTopLeft;
                else if (p.X >= Width - grip && p.Y <= grip) m.Result = (IntPtr)HtTopRight;
                else if (p.X <= grip && p.Y >= Height - grip) m.Result = (IntPtr)HtBottomLeft;
                else if (p.X >= Width - grip && p.Y >= Height - grip) m.Result = (IntPtr)HtBottomRight;
                else if (p.X <= grip) m.Result = (IntPtr)HtLeft;
                else if (p.X >= Width - grip) m.Result = (IntPtr)HtRight;
                else if (p.Y <= grip) m.Result = (IntPtr)HtTop;
                else if (p.Y >= Height - grip) m.Result = (IntPtr)HtBottom;
            }
            return;
        }
        base.WndProc(ref m);
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        _maximize.Text = WindowState == FormWindowState.Maximized ? "❐" : "□";
    }

    private async Task CreateTabAsync(string? address = null, bool activate = true)
    {
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(18, 20, 25), Visible = false };
        var tabButton = new Button { Text = "🌐  Новая вкладка   ×", Width = 184, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(35, 31, 48), ForeColor = Color.FromArgb(238, 233, 250), Font = new Font("Segoe UI", 9), TextAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText, ImageAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 8, 0), Margin = new Padding(3, 2, 3, 2), Cursor = Cursors.Hand, Tag = null };
        tabButton.FlatAppearance.BorderSize = 0;
        tabButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(67, 52, 91);
        ApplyRoundedRegion(tabButton, 11);
        var tab = new BrowserTab { View = view, Button = tabButton };
        tabButton.Tag = tab;
        tabButton.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Middle) { CloseTab(tab); return; }
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= tabButton.Width - 38) CloseTab(tab);
            else SelectTab(tab);
        };
        tabButton.MouseEnter += (_, _) => StyleTab(tab, true);
        tabButton.MouseLeave += (_, _) => StyleTab(tab, false);
        _tabs.Add(tab);
        _tabStrip.Controls.Add(tabButton);
        // Keep tabs in the order they were opened, before the fixed + and close-all controls.
        _tabStrip.Controls.SetChildIndex(tabButton, Math.Max(0, _tabs.Count - 1));
        _content.Controls.Add(view);
        if (activate) SelectTab(tab);

        try
        {
            var environment = await GetEnvironmentAsync(_settings);
            await view.EnsureCoreWebView2Async(environment);
            var core = view.CoreWebView2;
            view.KeyDown += (_, e) => { if (HandleShortcut(e.KeyCode, e.Control, e.Shift, e.Alt)) e.Handled = true; };
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = true;
            core.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) { tab.Url = e.Uri; if (_active == tab) SetAddress(e.Uri); } };
            core.NewWindowRequested += (_, e) => OnNewWindowRequested(e);
            core.WebMessageReceived += (_, e) => OnWebMessageReceived(tab, core, e);
            core.SourceChanged += (_, _) => { if (core.Source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || core.Source.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) { tab.Url = core.Source; if (_active == tab) SetAddress(core.Source); } else if (core.Source.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && _active == tab) SetAddress(string.Empty); };
            core.DocumentTitleChanged += (_, _) => { tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? "Новая вкладка" : core.DocumentTitle; UpdateTabLabel(tab); };
            core.FaviconChanged += async (_, _) =>
            {
                try
                {
                    using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
                    if (stream is null || tab.Button.IsDisposed) return;
                    using var source = new Bitmap(stream);
                    var image = new Bitmap(source, new Size(16, 16));
                    var old = tab.Button.Image;
                    tab.Button.Image = image;
                    old?.Dispose();
                    UpdateTabLabel(tab);
                }
                catch { }
            };
            core.NavigationCompleted += (_, _) => { if (_active == tab) UpdateNavigationButtons(); };
            if (string.IsNullOrWhiteSpace(address))
                ShowStartPage(core);
            else
                core.Navigate(ResolveAddress(address, _settings.DefaultProtocol));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось запустить WebView2. Установите Microsoft Edge WebView2 Runtime.\n\n" + ex.Message, "Ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowStartPage(CoreWebView2 core)
    {
        core.NavigateToString(BuildStartPageHtml());
    }

    private string BuildStartPageHtml()
    {
        var resolvedTheme = _settings.Theme == "Системная" ? (IsSystemDarkTheme() ? "Тёмная" : "Светлая") : _settings.Theme;
        var (background, foreground, searchBackground, border) = resolvedTheme switch
        {
            "Светлая" => ("#f1f3f8", "#20232b", "#ffffff", "#c9ced9"),
            "Фиолетовая" => ("#1e172d", "#f4efff", "#34294a", "#594875"),
            _ => ("#171923", "#f1eff8", "#242632", "#444052")
        };
        return StartPageHtml.Replace("__BG__", background).Replace("__FG__", foreground)
            .Replace("__SEARCH_BG__", searchBackground).Replace("__BORDER__", border);
    }

    private const string StartPageHtml = """
<!doctype html>
<html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<style>
*{box-sizing:border-box}body{margin:0;min-height:100vh;background:__BG__;color:__FG__;font:16px 'Segoe UI',sans-serif;display:grid;place-items:center}
main{width:min(680px,88vw);margin-top:-7vh;text-align:center}.mark{font-size:26px;color:#9b83e8;margin-bottom:18px}.word{font-size:32px;font-weight:600;letter-spacing:.2px;margin:0 0 28px}.search{height:54px;border:1px solid __BORDER__;border-radius:12px;background:__SEARCH_BG__;display:flex;align-items:center;padding:0 18px;transition:border-color .15s}.search:focus-within{border-color:#9b83e8}.search span{color:#aaa2bd;font-size:20px;margin-right:12px}.search input{width:100%;border:0;outline:0;background:transparent;color:__FG__;font:16px 'Segoe UI',sans-serif}.hint{color:#898b9a;font-size:12px;margin-top:17px}
</style></head><body><main><div class="mark">◈</div><h1 class="word">Новая вкладка</h1><form class="search" id="f"><span>⌕</span><input id="q" autofocus autocomplete="off" placeholder="Поиск или адрес сайта"></form><div class="hint">Введите адрес сайта или поисковый запрос</div></main>
<script>document.getElementById('f').addEventListener('submit',e=>{e.preventDefault();const q=document.getElementById('q').value.trim();if(q&&window.chrome&&chrome.webview)chrome.webview.postMessage('search:'+q)});</script></body></html>
""";

    private static string BuildCustomDohTemplate(string value)
    {
        var endpoint = value.Trim();
        var hasDnsTemplate = endpoint.Contains("{?dns}", StringComparison.Ordinal);
        var address = endpoint.Replace("{?dns}", string.Empty, StringComparison.Ordinal);
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
            throw new InvalidOperationException("Укажи HTTPS endpoint DoH без query-параметров и фрагмента.");

        if (hasDnsTemplate) return endpoint;
        if (uri.AbsolutePath == "/") return uri.GetLeftPart(UriPartial.Authority) + "/dns-query{?dns}";
        return endpoint.TrimEnd('/') + "{?dns}";
    }

    private static Task<CoreWebView2Environment> GetEnvironmentAsync(BrowserSettings settings)
    {
        if (_environmentTask is not null) return _environmentTask;
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Browser", "WebView2");
        Directory.CreateDirectory(folder);
        var options = new CoreWebView2EnvironmentOptions();
        if (settings.DohEnabled)
        {
            var template = settings.DohProvider switch
            {
                "Google" => "https://dns.google/dns-query{?dns}",
                "Quad9" => "https://dns.quad9.net/dns-query{?dns}",
                "Custom" => BuildCustomDohTemplate(settings.CustomDohUrl),
                _ => "https://cloudflare-dns.com/dns-query{?dns}"
            };
            options.AdditionalBrowserArguments = "--dns-over-https-mode=secure --dns-over-https-templates=\"" + template + "\"";
        }
        _environmentTask = CoreWebView2Environment.CreateAsync(null, folder, options);
        return _environmentTask;
    }

    private void SelectTab(BrowserTab tab)
    {
        _active = tab;
        foreach (var item in _tabs)
        {
            item.View.Visible = item == tab;
            StyleTab(item, item == tab || item.Button.ClientRectangle.Contains(item.Button.PointToClient(Cursor.Position)));
            item.View.BringToFrontIfVisible();
        }
        SetAddress(tab.Url);
        UpdateNavigationButtons();
    }

    private void StyleTab(BrowserTab tab, bool highlighted)
    {
        highlighted = highlighted || tab == _active;
        tab.Button.FlatAppearance.BorderSize = highlighted ? 1 : 0;
        var colors = GetThemeColors();
        tab.Button.FlatAppearance.BorderColor = colors.Accent;
        tab.Button.BackColor = highlighted ? colors.Hover : colors.Background;
        tab.Button.ForeColor = colors.Foreground;
        UpdateTabLabel(tab);
    }

    private static void UpdateTabLabel(BrowserTab tab)
    {
        var title = tab.Title;
        var available = Math.Max(0, tab.Button.Width - 104);
        var max = Math.Clamp(available / 8, 5, 18);
        var label = title.Length > max ? title[..(max - 1)] + "…" : title;
        var prefix = tab.Button.Image is null ? "🌐 " : string.Empty;
        // The close glyph is always visible; its hit area is handled in MouseUp.
        tab.Button.Text = prefix + label + "   ×";
        tab.Button.AccessibleName = title;
        tab.Button.AccessibleDescription = "Открыть вкладку. Нажмите × справа, чтобы закрыть.";
 
    }

    private void AddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        NavigateAddress(_address.Text);
    }

    private void MainFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (HandleShortcut(e.KeyCode, e.Control, e.Shift, e.Alt)) e.SuppressKeyPress = true;
    }

    private readonly Stack<string> _closedTabs = new();

    private bool HandleShortcut(Keys key, bool control, bool shift, bool alt)
    {
        if (control && key == Keys.L) { _address.Focus(); _address.SelectAll(); return true; }
        if (control && shift && key == Keys.T) { if (_closedTabs.Count > 0) _ = CreateTabAsync(_closedTabs.Pop()); return true; }
        if (control && key == Keys.T) { _ = CreateTabAsync(); return true; }
        if (control && key == Keys.W) { CloseActiveTab(); return true; }
        if (control && key == Keys.Tab) { SelectRelativeTab(shift ? -1 : 1); return true; }
        if (control && key >= Keys.D1 && key <= Keys.D8) { SelectTabByIndex((int)key - (int)Keys.D1); return true; }
        if (control && key == Keys.D9) { if (_tabs.Count > 0) SelectTab(_tabs[^1]); return true; }
        if (key == Keys.F5 || (control && key == Keys.R)) { _active?.View.CoreWebView2?.Reload(); return true; }
        if (alt && key == Keys.Left) { NavigateHistory(-1); return true; }
        if (alt && key == Keys.Right) { NavigateHistory(1); return true; }
        if (control && key == Keys.D0 && _active is not null) { _active.View.ZoomFactor = 1; return true; }
        return false;
    }

    private void SelectRelativeTab(int direction)
    {
        if (_tabs.Count < 2 || _active is null) return;
        var index = _tabs.IndexOf(_active);
        SelectTab(_tabs[(index + direction + _tabs.Count) % _tabs.Count]);
    }

    private void SelectTabByIndex(int index)
    {
        if (index >= 0 && index < _tabs.Count) SelectTab(_tabs[index]);
    }

    private void NavigateAddress(string input)
    {
        var value = input.Trim();
        if (string.IsNullOrWhiteSpace(value)) return;
        if (_active is not { } tab || tab.View.CoreWebView2 is not { } core) return;
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            core.Navigate(value);
        else if (LooksLikeAddress(value))
            core.Navigate(ResolveAddress(value, _settings.DefaultProtocol));
        else
            _ = RunLocalSearchAsync(tab, core, value);
    }

    private void OnNewWindowRequested(CoreWebView2NewWindowRequestedEventArgs e)
    {
        // Only http and https open an app tab. Other schemes (mailto:) go to the system default app.
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var requested)) return;
        if (!requested.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !requested.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return;

        e.Handled = true;
        _ = CreateTabAsync(requested.AbsoluteUri, activate: false);
    }

    /// <summary>Internal pages loaded with NavigateToString send their search here. No custom scheme is used.</summary>
    private void OnWebMessageReceived(BrowserTab tab, CoreWebView2 core, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.Source) && !e.Source.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return;

        string message;
        try
        {
            message = e.TryGetWebMessageAsString();
        }
        catch
        {
            return;
        }

        const string prefix = "search:";
        if (message is null || !message.StartsWith(prefix, StringComparison.Ordinal)) return;
        var query = message[prefix.Length..].Trim();
        if (query.Length == 0) return;
        _ = RunLocalSearchAsync(tab, core, query);
    }

    /// <summary>Runs searches directly on Yandex. No local index or backend is required.</summary>
    private Task RunLocalSearchAsync(BrowserTab tab, CoreWebView2 core, string query)
    {
        var value = query.Trim();
        if (value.Length == 0 || tab.View.IsDisposed) return Task.CompletedTask;

        var searchUrl = "https://yandex.ru/search/?text=" + Uri.EscapeDataString(value);
        try
        {
            if (_active == tab) SetAddress(searchUrl);
            core.Navigate(searchUrl);
        }
        catch
        {
            // The tab may have been closed during navigation.
        }

        return Task.CompletedTask;
    }

    private static bool LooksLikeAddress(string value)
    {
        if (value.Any(char.IsWhiteSpace)) return false;
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase)))
            return true;

        var host = value;
        var slash = host.IndexOf('/');
        if (slash >= 0) host = host[..slash];
        return host.Contains('.') || host.StartsWith("localhost", StringComparison.OrdinalIgnoreCase);
    }

    private void OpenSettings()
    {
        var oldDoh = _settings.DohEnabled;
        var oldProvider = _settings.DohProvider;
        var oldCustomDohUrl = _settings.CustomDohUrl;
        using var dialog = new SettingsForm(_settings, ApplyTheme);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        ApplyTheme();
        if (oldDoh != _settings.DohEnabled || oldProvider != _settings.DohProvider || oldCustomDohUrl != _settings.CustomDohUrl)
        {
            MessageBox.Show(this,
                "Настройки DNS через HTTPS сохранены. Чтобы они начали действовать, полностью перезапустите браузер.",
                "Требуется перезапуск", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private bool IsSystemDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return Convert.ToInt32(key?.GetValue("AppsUseLightTheme", 1)) == 0;
        }
        catch { return false; }
    }

    private (Color Background, Color Panel, Color Input, Color Foreground, Color Accent, Color Hover, Color Content) GetThemeColors()
    {
        var theme = _settings.Theme == "Системная" ? (IsSystemDarkTheme() ? "Тёмная" : "Светлая") : _settings.Theme;
        return theme switch
        {
            "Светлая" => (Color.FromArgb(235,238,244), Color.FromArgb(248,249,252), Color.White, Color.FromArgb(35,38,48), Color.FromArgb(91,76,190), Color.FromArgb(222,226,235), Color.White),
            "Фиолетовая" => (Color.FromArgb(30,23,45), Color.FromArgb(40,31,59), Color.FromArgb(52,41,74), Color.FromArgb(244,239,255), Color.FromArgb(177,139,255), Color.FromArgb(65,50,91), Color.FromArgb(24,18,37)),
            _ => (Color.FromArgb(25,27,33), Color.FromArgb(31,34,41), Color.FromArgb(43,47,56), Color.FromArgb(220,222,230), Color.FromArgb(180,155,255), Color.FromArgb(54,58,69), Color.FromArgb(18,20,25))
        };
    }

    private void ApplyTheme()
    {
        var colors = GetThemeColors();
        _topBar.BackColor = colors.Background;
        _tabStrip.BackColor = Color.Transparent;
        _windowButtons.BackColor = colors.Background;
        _addressBar.BackColor = colors.Panel;
        _nav.BackColor = Color.Transparent;
        _topBar.Invalidate();
        _addressBar.Invalidate();
        _content.BackColor = colors.Content;
        _address.BackColor = colors.Input;
        _address.ForeColor = colors.Foreground;
        foreach (var button in new[] { _back, _forward, _reload, _home, _settingsButton })
        {
            button.BackColor = colors.Panel;
            button.ForeColor = colors.Foreground;
            button.FlatAppearance.MouseOverBackColor = colors.Hover;
        }
        foreach (var button in new[] { _minimize, _maximize, _closeWindow })
        {
            button.BackColor = colors.Background;
            button.ForeColor = colors.Foreground;
            button.FlatAppearance.MouseOverBackColor = colors.Hover;
        }
        _appMark.ForeColor = colors.Accent;
        foreach (var tab in _tabs)
        {
            StyleTab(tab, tab == _active);
            if (tab.View.CoreWebView2 is { } core &&
                (string.IsNullOrEmpty(tab.Url) || tab.Url.Equals("about:blank", StringComparison.OrdinalIgnoreCase)))
                ShowStartPage(core);
        }
    }

    private void GoHome()
    {
        if (_active?.View.CoreWebView2 is { } core)
        {
            _active.Url = string.Empty;
            _active.Title = "Новая вкладка";
            ShowStartPage(core);
            UpdateTabLabel(_active);
            SetAddress(string.Empty);
        }
        else
            _ = CreateTabAsync();
    }

    private void NavigateHistory(int direction)
    {
        var core = _active?.View.CoreWebView2;
        if (core is null) return;
        if (direction < 0 && core.CanGoBack) core.GoBack();
        else if (direction > 0 && core.CanGoForward) core.GoForward();
    }

    private void CloseActiveTab()
    {
        if (_active is not null) CloseTab(_active);
    }

    private void CloseTab(BrowserTab tab)
    {
        var index = _tabs.IndexOf(tab);
        if (index < 0) return;
        var wasActive = _active == tab;
        if (!string.IsNullOrWhiteSpace(tab.Url) && Uri.TryCreate(tab.Url, UriKind.Absolute, out var closedUri) && (closedUri.Scheme == Uri.UriSchemeHttp || closedUri.Scheme == Uri.UriSchemeHttps)) _closedTabs.Push(tab.Url);
        _tabs.Remove(tab);
        _tabStrip.Controls.Remove(tab.Button);
        _content.Controls.Remove(tab.View);
        tab.View.Dispose();
        tab.Button.Image?.Dispose();
        tab.Button.Dispose();
        if (_tabs.Count == 0) { _active = null; _ = CreateTabAsync(); return; }
        if (wasActive) SelectTab(_tabs[Math.Clamp(index - 1, 0, _tabs.Count - 1)]);
    }

    private async Task CloseAllTabsAsync()
    {
        foreach (var tab in _tabs.ToArray())
        {
            _content.Controls.Remove(tab.View);
            _tabStrip.Controls.Remove(tab.Button);
            tab.View.Dispose();
            tab.Button.Image?.Dispose();
            tab.Button.Dispose();
        }
        _tabs.Clear();
        _active = null;
        await CreateTabAsync();
    }

    private void SetAddress(string value)
    {
        if (_changingAddress || IsDisposed) return;
        _changingAddress = true;
        _address.Text = value;
        _changingAddress = false;
    }

    private void UpdateNavigationButtons()
    {
        var core = _active?.View.CoreWebView2;
        _back.Enabled = core?.CanGoBack ?? false;
        _forward.Enabled = core?.CanGoForward ?? false;
        _reload.Enabled = core is not null;
    }

    private static string ResolveAddress(string value, string defaultProtocol = "https") =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? value
            : LooksLikeAddress(value) && (value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || value.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
                ? value
                : (defaultProtocol.Equals("http", StringComparison.OrdinalIgnoreCase) ? "http://" : "https://") + value;
}

internal static class ControlExtensions
{
    public static void BringToFrontIfVisible(this Control control)
    {
        if (control.Visible) control.BringToFront();
    }
}
