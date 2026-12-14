using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using Browser.Downloads;
using Browser.Net;
using Browser.Search;
using Browser.Session;
using Browser.Settings;
using Browser.Theming;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Browser;

public sealed class MainForm : Form
{
    private enum TabKind
    {
        Start,
        Page,
        Downloads,
    }

    private sealed class BrowserTab
    {
        public required WebView2 View { get; init; }
        public required TabButton Button { get; init; }
        public string Title { get; set; } = "Новая вкладка";
        public string Url { get; set; } = string.Empty;
        public TabKind Kind { get; set; } = TabKind.Start;
    }

    private readonly Panel _topBar = new() { Dock = DockStyle.Top, Height = 42, BackColor = Color.FromArgb(25, 27, 33) };
    private readonly FlowLayoutPanel _tabStrip = new() { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.FromArgb(25, 27, 33), Padding = new Padding(5, 5, 0, 0) };
    private readonly Panel _addressBar = new() { Dock = DockStyle.Top, Height = 48, BackColor = Color.FromArgb(31, 34, 41), Padding = new Padding(10, 7, 10, 7) };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 25) };
    private readonly Panel _addressFrame = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(43, 47, 56), Padding = new Padding(12, 8, 12, 6) };
    private readonly FlowLayoutPanel _nav = new() { Dock = DockStyle.Left, Width = 238, WrapContents = false, Padding = new Padding(0), BackColor = Color.FromArgb(31, 34, 41) };
    private readonly TextBox _address = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5f), BackColor = Color.FromArgb(43, 47, 56), ForeColor = Color.White, PlaceholderText = "Введите адрес или поисковый запрос" };
    private readonly Button _back = MakeButton("‹", "Назад");
    private readonly Button _forward = MakeButton("›", "Вперёд");
    private readonly Button _reload = MakeButton("⟳", "Обновить");
    private readonly Button _home = MakeButton("⌂", "Новая вкладка");
    private readonly Button _downloads = MakeButton("↓", "Загрузки");
    private readonly Button _settingsButton = MakeButton("⚙", "Настройки");
    private readonly Button _newTab = MakeButton("+", "Новая вкладка");
    private readonly Button _closeAll = MakeButton("××", "Закрыть все вкладки");
    private readonly Button _minimize = MakeButton("—", "Свернуть");
    private readonly Button _maximize = MakeButton("□", "Развернуть");
    private readonly Button _closeWindow = MakeButton("×", "Закрыть окно");
    private readonly Label _appMark = new() { Text = "◈", ForeColor = Color.FromArgb(180, 155, 255), Font = new Font("Segoe UI", 15, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Width = 36, Dock = DockStyle.Left };
    private readonly FlowLayoutPanel _windowButtons = new() { Dock = DockStyle.Right, Width = 138, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0), BackColor = Color.FromArgb(25, 27, 33) };
    private readonly List<BrowserTab> _tabs = new();
    private readonly System.Windows.Forms.Timer _sessionTimer = new() { Interval = 1200 };
    private AppSettings _settings;
    private ThemePalette _palette;
    private BrowserTab? _active;
    private bool _restoringSession;
    private const int PreparingDelayMs = 400;
    private const int MaxRestoredTabs = 40;
    private const int MaxSavedTabs = 40;

    private static Task<CoreWebView2Environment>? _environmentTask;
    private bool _changingAddress;
    private const int WmNcHitTest = 0x84;
    private const int HtLeft = 10, HtRight = 11, HtTop = 12, HtTopLeft = 13, HtTopRight = 14, HtBottom = 15, HtBottomLeft = 16, HtBottomRight = 17;

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    public MainForm()
    {
        _settings = AppSettings.Load();
        _palette = ThemePalette.For(_settings.Theme);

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
        _downloads.Click += (_, _) => OpenDownloads();
        _settingsButton.Click += (_, _) => OpenSettings();
        _back.Click += (_, _) => NavigateHistory(-1);
        _forward.Click += (_, _) => NavigateHistory(1);
        _reload.Click += (_, _) => _active?.View.CoreWebView2?.Reload();
        _home.Click += (_, _) => GoHome();
        _address.KeyDown += AddressKeyDown;
        KeyDown += MainFormKeyDown;
        _minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maximize.Click += (_, _) => ToggleMaximize();
        _closeWindow.Click += (_, _) => Close();
        _sessionTimer.Tick += (_, _) => { _sessionTimer.Stop(); SaveSession(); };
        Shown += async (_, _) => await RestoreSessionAsync();
        FormClosing += (_, _) => SaveSession();
        FormClosed += (_, _) =>
        {
            _sessionTimer.Stop();
            foreach (var tab in _tabs) tab.View.Dispose();
            DownloadManager.Instance.Save();
            SearchBackend.Instance.Shutdown();
        };
        ApplyTheme();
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

        _nav.Controls.AddRange(new Control[] { _back, _forward, _reload, _home, _downloads, _settingsButton });
        _addressFrame.Controls.Add(_address);
        _addressBar.Controls.Add(_addressFrame);
        _addressBar.Controls.Add(_nav);
    }

    private static Button MakeButton(string text, string tooltip)
    {
        var button = new ChromeButton { Text = text, Width = 36, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(31, 34, 41), ForeColor = Color.FromArgb(220, 222, 230), Font = new Font("Segoe UI", 11), Margin = new Padding(0), Cursor = Cursors.Hand, TabStop = false };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 58, 69);
        button.AccessibleDescription = tooltip;
        var tip = new ToolTip();
        tip.SetToolTip(button, tooltip);
        return button;
    }

    private void ApplyTheme()
    {
        _palette = ThemePalette.For(_settings.Theme);
        BackColor = _palette.WindowBack;
        _topBar.BackColor = _palette.Chrome;
        _tabStrip.BackColor = _palette.Chrome;
        _windowButtons.BackColor = _palette.Chrome;
        _addressBar.BackColor = _palette.Surface;
        _nav.BackColor = _palette.Surface;
        _content.BackColor = _palette.ContentBack;
        _appMark.ForeColor = _palette.Accent;
        _addressFrame.BackColor = _palette.AddressFrame;
        _address.BackColor = _palette.AddressFrame;
        _address.ForeColor = _palette.Text;
        _address.PlaceholderText = "Введите адрес или поисковый запрос";
        _addressBar.Invalidate(true);

        foreach (var button in new[] { _back, _forward, _reload, _home, _downloads, _settingsButton, _newTab, _closeAll, _minimize, _maximize, _closeWindow })
        {
            button.BackColor = _palette.Button;
            button.ForeColor = _palette.Text;
            button.FlatAppearance.MouseOverBackColor = _palette.Hover;
        }
        foreach (var button in new[] { _newTab, _closeAll }) button.BackColor = _palette.Chrome;

        foreach (var tab in _tabs)
        {
            tab.Button.Palette = _palette;
            tab.Button.Invalidate();
        }

        foreach (var tab in _tabs.ToArray())
        {
            if (tab.View.CoreWebView2 is not { } core) continue;
            try
            {
                if (tab.Kind == TabKind.Start) core.NavigateToString(StartPage.Html(_palette));
                else if (tab.Kind == TabKind.Downloads) core.NavigateToString(DownloadsPage.Html(_palette));
            }
            catch
            {
                // The control can be closing while the theme changes.
            }
        }
        Invalidate(true);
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

    private async Task<BrowserTab?> CreateTabAsync(string? address = null, bool downloadsPage = false, string? title = null)
    {
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = _palette.ContentBack, Visible = false };
        var tabButton = new TabButton
        {
            Text = "🌐",
            Width = 150,
            Height = 31,
            ForeColor = _palette.Text,
            Font = new Font("Segoe UI", 9),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 5, 0),
            Margin = new Padding(2, 0, 2, 0),
            Palette = _palette,
            Tag = null,
        };
        var tab = new BrowserTab { View = view, Button = tabButton };
        if (!string.IsNullOrWhiteSpace(title)) tab.Title = title;
        tabButton.Tag = tab;
        tabButton.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= tabButton.Width - 30) CloseTab(tab);
            else SelectTab(tab);
        };
        _tabs.Add(tab);
        _tabStrip.Controls.Add(tabButton);
        _tabStrip.Controls.SetChildIndex(tabButton, 0);
        _content.Controls.Add(view);
        SelectTab(tab);

        try
        {
            var environment = await GetEnvironmentAsync(_settings);
            await view.EnsureCoreWebView2Async(environment);
            var core = view.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = true;
            core.NavigationStarting += (_, e) =>
            {
                SetTabUrl(tab, e.Uri);
                if (_active == tab) SetAddress(e.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ? string.Empty : e.Uri);
            };
            core.NewWindowRequested += (_, e) => OnNewWindowRequested(e);
            core.WebMessageReceived += (_, e) => OnWebMessageReceived(tab, core, e);
            core.SourceChanged += (_, _) => { SetTabUrl(tab, core.Source); if (_active == tab) SetAddress(core.Source.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ? string.Empty : core.Source); };
            core.DocumentTitleChanged += (_, _) =>
            {
                if (tab.Kind == TabKind.Start) { tab.Title = "Новая вкладка"; UpdateTabLabel(tab); return; }
                if (tab.Kind == TabKind.Downloads) { tab.Title = "Загрузки"; UpdateTabLabel(tab); return; }
                tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? "Новая вкладка" : core.DocumentTitle;
                UpdateTabLabel(tab);
                ScheduleSessionSave();
            };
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
            core.NavigationCompleted += (_, _) =>
            {
                if (_active == tab) UpdateNavigationButtons();
                ScheduleSessionSave();
            };
            DownloadManager.Instance.Attach(core);

            if (downloadsPage)
            {
                tab.Kind = TabKind.Downloads;
                tab.Title = "Загрузки";
                tab.Url = string.Empty;
                core.NavigateToString(DownloadsPage.Html(_palette));
                UpdateTabLabel(tab);
            }
            else if (string.IsNullOrWhiteSpace(address))
            {
                tab.Kind = TabKind.Start;
                ShowStartPage(core);
            }
            else
            {
                tab.Kind = TabKind.Page;
                core.Navigate(ResolveAddress(address));
            }
            SetAddress(tab.Url);
            ScheduleSessionSave();
            return tab;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось запустить WebView2. Установите Microsoft Edge WebView2 Runtime.\n\n" + ex.Message, "Ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return null;
        }
    }

    private void SetTabUrl(BrowserTab tab, string? value)
    {
        if (string.IsNullOrEmpty(value) || value.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) return;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeFile) return;
        tab.Url = value;
        if (tab.Kind != TabKind.Downloads) tab.Kind = TabKind.Page;
    }

    private void ShowStartPage(CoreWebView2 core)
    {
        core.NavigateToString(StartPage.Html(_palette));
    }

    private static Task<CoreWebView2Environment> GetEnvironmentAsync(AppSettings settings)
    {
        if (_environmentTask is not null) return _environmentTask;
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Browser", "WebView2");
        Directory.CreateDirectory(folder);
        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = Doh.BuildBrowserArguments(settings),
        };
        _environmentTask = CoreWebView2Environment.CreateAsync(null, folder, options);
        return _environmentTask;
    }

    private void SelectTab(BrowserTab tab)
    {
        _active = tab;
        foreach (var item in _tabs)
        {
            item.View.Visible = item == tab;
            StyleTab(item, item == tab);
            item.View.BringToFrontIfVisible();
        }
        SetAddress(tab.Kind == TabKind.Page ? tab.Url : string.Empty);
        UpdateNavigationButtons();
        ScheduleSessionSave();
    }

    private void StyleTab(BrowserTab tab, bool highlighted)
    {
        tab.Button.Selected = highlighted || tab == _active;
        tab.Button.Palette = _palette;
        tab.Button.Invalidate();
        UpdateTabLabel(tab);
    }

    private static void UpdateTabLabel(BrowserTab tab)
    {
        var title = tab.Title;
        var available = Math.Max(0, tab.Button.Width - 64);
        var max = Math.Clamp(available / 8, 0, 22);
        var label = max >= 5 ? (title.Length > max ? title[..(max - 1)] + "…" : title) : string.Empty;
        var hovered = tab.Button.ClientRectangle.Contains(tab.Button.PointToClient(Cursor.Position));
        var prefix = tab.Button.Image is null && tab.Kind != TabKind.Downloads ? "🌐 " : string.Empty;
        tab.Button.Text = hovered ? prefix + label + "   ×" : (label.Length > 0 ? prefix + label : "🌐");
        tab.Button.AccessibleName = title;
        tab.Button.Invalidate();
    }

    private void AddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        NavigateAddress(_address.Text);
    }

    private void MainFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.L) { _address.Focus(); _address.SelectAll(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.T) { _ = CreateTabAsync(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.W) { CloseActiveTab(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.J) { OpenDownloads(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.Oemcomma) { OpenSettings(); e.SuppressKeyPress = true; }
    }

    private void NavigateAddress(string input)
    {
        var value = input.Trim();
        if (string.IsNullOrWhiteSpace(value)) return;
        if (_active is not { } tab || tab.View.CoreWebView2 is not { } core) return;
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            tab.Kind = TabKind.Page;
            core.Navigate(value);
        }
        else if (LooksLikeAddress(value))
        {
            tab.Kind = TabKind.Page;
            core.Navigate(ResolveAddress(value));
        }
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
        _ = CreateTabAsync(requested.AbsoluteUri);
    }

    /// <summary>Internal pages loaded with NavigateToString send their messages here. No custom scheme is used.</summary>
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
        if (message is null) return;

        if (message.StartsWith("downloads:", StringComparison.Ordinal)) { HandleDownloadsMessage(core, message); return; }

        const string prefix = "search:";
        if (!message.StartsWith(prefix, StringComparison.Ordinal)) return;
        var query = message[prefix.Length..].Trim();
        if (query.Length == 0) return;
        _ = RunLocalSearchAsync(tab, core, query);
    }

    private void HandleDownloadsMessage(CoreWebView2 core, string message)
    {
        const string prefix = "downloads:";
        var parts = message[prefix.Length..].Split(':', 2);
        var action = parts[0];
        var id = parts.Length > 1 ? parts[1] : string.Empty;
        string? error = null;
        switch (action)
        {
            case "list":
                break;
            case "cancel":
                if (!DownloadManager.Instance.Cancel(id)) error = "Загрузка уже завершена.";
                break;
            case "retry":
                DownloadManager.Instance.Retry(id);
                break;
            case "open":
                error = DownloadManager.Instance.OpenFile(id);
                break;
            case "folder":
                error = DownloadManager.Instance.OpenFolder(id);
                break;
            case "remove":
                if (!DownloadManager.Instance.Remove(id)) error = "Нельзя удалить активную загрузку. Сначала отмените её.";
                break;
            case "downloads-folder":
                error = DownloadManager.Instance.OpenDownloadsFolder();
                break;
            default:
                return;
        }

        try
        {
            if (error is not null)
                core.PostWebMessageAsJson(JsonSerializer.Serialize(new { type = "error", message = error }));
            core.PostWebMessageAsJson(DownloadsPage.Payload(DownloadManager.Instance.Snapshot()));
        }
        catch
        {
            // The page or tab can be closing.
        }
    }

    /// <summary>Asks the local backend for a results page. Never falls back to an external engine.</summary>
    private async Task RunLocalSearchAsync(BrowserTab tab, CoreWebView2 core, string query)
    {
        var value = query.Trim();
        if (value.Length == 0) return;

        tab.Kind = TabKind.Page;
        if (_active == tab) SetAddress(SearchBackend.SearchUri(value).AbsoluteUri);

        var ready = SearchBackend.Instance.EnsureReadyAsync();
        if (await Task.WhenAny(ready, Task.Delay(PreparingDelayMs)) != ready)
            ShowPreparing(tab, core, value);

        SearchBackendStatus status;
        try
        {
            status = await ready;
        }
        catch
        {
            status = SearchBackendStatus.StartFailed;
        }

        if (tab.View.IsDisposed) return;
        try
        {
            if (status == SearchBackendStatus.Ready)
                core.Navigate(SearchBackend.SearchUri(value).AbsoluteUri);
            else
                core.NavigateToString(SearchPages.BackendError(value, status, SearchBackend.Instance.LastLog));
        }
        catch
        {
            // The tab was closed while the backend was starting.
        }
        ScheduleSessionSave();
    }

    private static void ShowPreparing(BrowserTab tab, CoreWebView2 core, string query)
    {
        if (tab.View.IsDisposed) return;
        try
        {
            core.NavigateToString(SearchPages.Preparing(query));
        }
        catch
        {
            // The tab was closed while the message was being posted.
        }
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

    private void GoHome()
    {
        if (_active?.View.CoreWebView2 is { } core)
        {
            _active.Kind = TabKind.Start;
            _active.Url = string.Empty;
            _active.Title = "Новая вкладка";
            ShowStartPage(core);
            UpdateTabLabel(_active);
            SetAddress(string.Empty);
            ScheduleSessionSave();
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
        _tabs.Remove(tab);
        _tabStrip.Controls.Remove(tab.Button);
        _content.Controls.Remove(tab.View);
        tab.View.Dispose();
        tab.Button.Image?.Dispose();
        tab.Button.Dispose();
        if (_tabs.Count == 0) { _active = null; _ = CreateTabAsync(); return; }
        if (wasActive) SelectTab(_tabs[Math.Clamp(index - 1, 0, _tabs.Count - 1)]);
        ScheduleSessionSave();
    }

    private async Task CloseAllTabsAsync()
    {
        _sessionTimer.Stop();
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

    private void OpenDownloads()
    {
        var existing = _tabs.FirstOrDefault(t => t.Kind == TabKind.Downloads);
        if (existing is not null) { SelectTab(existing); return; }
        _ = CreateTabAsync(null, true);
    }

    private void OpenSettings()
    {
        using var dialog = new SettingsForm(_settings);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var previous = _settings;
        _settings = dialog.Result;
        var dnsChanged = !previous.DnsEquals(_settings);
        if (previous.Theme != _settings.Theme) ApplyTheme();
        if (!dnsChanged) return;

        var restart = MessageBox.Show(this,
            "DNS-настройки сохранены. Chromium читает их только при запуске, поэтому нужен перезапуск браузера.\n\nПерезапустить сейчас?",
            "DNS over HTTPS", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (restart != DialogResult.Yes) return;

        SaveSession();
        DownloadManager.Instance.Save();
        SearchBackend.Instance.Shutdown();
        Application.Restart();
    }

    private List<BrowserTab> OrderedTabs()
    {
        var ordered = new List<BrowserTab>();
        foreach (Control control in _tabStrip.Controls)
            if (control is TabButton { Tag: BrowserTab tab } && _tabs.Contains(tab)) ordered.Add(tab);
        return ordered;
    }

    private void SaveSession()
    {
        if (_restoringSession) return;
        try
        {
            var ordered = OrderedTabs();
            var state = new SessionState();
            foreach (var tab in ordered.Take(MaxSavedTabs))
            {
                state.Tabs.Add(new SessionTabState
                {
                    Url = tab.Kind == TabKind.Page ? tab.Url : string.Empty,
                    Title = tab.Title,
                    Downloads = tab.Kind == TabKind.Downloads,
                });
            }
            if (state.Tabs.Count == 0) state.Tabs.Add(new SessionTabState());
            state.ActiveIndex = Math.Max(0, ordered.IndexOf(_active!));
            if (state.ActiveIndex >= state.Tabs.Count) state.ActiveIndex = 0;
            SessionStore.Save(state);
        }
        catch
        {
            // Session saving must never break navigation.
        }
    }

    private void ScheduleSessionSave()
    {
        if (_restoringSession || IsDisposed) return;
        _sessionTimer.Stop();
        _sessionTimer.Start();
    }

    private async Task RestoreSessionAsync()
    {
        var state = SessionStore.Load();
        if (state is null)
        {
            await CreateTabAsync();
            return;
        }

        _restoringSession = true;
        try
        {
            var keep = new List<SessionTabState>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var tab in state.Tabs.Take(MaxRestoredTabs))
            {
                if (tab.Downloads) { keep.Add(tab); continue; }
                var url = (tab.Url ?? string.Empty).Trim();
                if (url.Length > 0)
                {
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) continue;
                    if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeFile) continue;
                    if (!seen.Add(url)) continue;
                }
                else if (!seen.Add(string.Empty)) continue;
                keep.Add(tab);
            }
            if (keep.Count == 0) keep.Add(new SessionTabState());

            var created = new List<BrowserTab?>();
            for (var i = keep.Count - 1; i >= 0; i--)
            {
                var tab = keep[i];
                created.Insert(0, await CreateTabAsync(tab.Downloads ? null : (string.IsNullOrWhiteSpace(tab.Url) ? null : tab.Url), tab.Downloads));
            }

            var activeState = state.Tabs[Math.Clamp(state.ActiveIndex, 0, state.Tabs.Count - 1)];
            var activeIndex = keep.IndexOf(activeState);
            if (activeIndex < 0) activeIndex = 0;
            if (activeIndex < created.Count && created[activeIndex] is { } target)
                SelectTab(target);
        }
        finally
        {
            _restoringSession = false;
            SaveSession();
        }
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

    private static string ResolveAddress(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? value
            : LooksLikeAddress(value) && (value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || value.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
                ? value
                : "https://" + value;
}

internal sealed class ChromeButton : Button
{
    public ChromeButton()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        DoubleBuffered = true;
    }
}

internal static class ControlExtensions
{
    public static void BringToFrontIfVisible(this Control control)
    {
        if (control.Visible) control.BringToFront();
    }
}
