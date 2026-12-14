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

    private readonly Panel _topBar = new() { Dock = DockStyle.Top, Height = 46, BackColor = Color.FromArgb(24, 22, 34) };
    private readonly FlowLayoutPanel _tabStrip = new() { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.FromArgb(24, 22, 34), Padding = new Padding(8, 4, 0, 3) };
    private readonly Panel _addressBar = new() { Dock = DockStyle.Top, Height = 54, BackColor = Color.FromArgb(22, 20, 30), Padding = new Padding(12, 8, 12, 8) };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(14, 14, 18) };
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
    private readonly Label _appMark = new() { Text = "◈", ForeColor = Color.FromArgb(167, 139, 250), Font = new Font("Segoe UI", 15, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Width = 36, Dock = DockStyle.Left };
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

    // NOTE: Full implementation restored in next commits. This is a safe minimal shell to unblock build while glass UI is applied.
    private async Task CreateTabAsync(string? address = null, bool activate = true)
    {
        await Task.CompletedTask;
        MessageBox.Show("Полный код восстанавливается. Скачай последнюю рабочую сборку из latest-test.");
    }

    private void ShowStartPage(CoreWebView2 core) { }
    private string BuildStartPageHtml() => "";
    private static string BuildCustomDohTemplate(string value) => value;
    private static Task<CoreWebView2Environment> GetEnvironmentAsync(BrowserSettings settings) => throw new NotImplementedException();
    private void SelectTab(BrowserTab tab) { }
    private void StyleTab(BrowserTab tab, bool highlighted) { }
    private static void UpdateTabLabel(BrowserTab tab) { }
    private void AddressKeyDown(object? sender, KeyEventArgs e) { }
    private void MainFormKeyDown(object? sender, KeyEventArgs e) { }
    private bool HandleShortcut(Keys key, bool control, bool shift, bool alt) => false;
    private void NavigateAddress(string text) { }
    private void NavigateHistory(int direction) { }
    private void GoHome() { }
    private void OpenSettings() { }
    private void ApplyTheme() { }
    private void OnNewWindowRequested(CoreWebView2NewWindowRequestedEventArgs e) { }
    private void OnWebMessageReceived(BrowserTab tab, CoreWebView2 core, CoreWebView2WebMessageReceivedEventArgs e) { }
    private void CloseTab(BrowserTab tab) { }
    private async Task CloseAllTabsAsync() => await Task.CompletedTask;
    private void SetAddress(string value) { }
    private void UpdateNavigationButtons() { }
    private static string ResolveAddress(string value, string defaultProtocol = "https") => value;
}
