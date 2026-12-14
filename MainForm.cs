using System.Drawing;
using System.Runtime.InteropServices;
using Browser.Search;
using Browser.Diagnostics;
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

    private readonly GradientPanel _topBar = new() { Dock = DockStyle.Top, Height = 42, StartColor = Color.FromArgb(34, 37, 46), EndColor = Color.FromArgb(18, 20, 26) };
    private readonly FlowLayoutPanel _tabStrip = new() { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent, Padding = new Padding(5, 5, 0, 0) };
    private readonly GradientPanel _addressBar = new() { Dock = DockStyle.Top, Height = 48, StartColor = Color.FromArgb(29, 32, 40), EndColor = Color.FromArgb(21, 23, 29), Padding = new Padding(10, 7, 10, 7) };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 25) };
    private readonly TextBox _address = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5f), BackColor = Color.FromArgb(43, 47, 56), ForeColor = Color.White, PlaceholderText = "Введите адрес или поисковый запрос" };
    private readonly Button _back = MakeButton("‹", "Назад");
    private readonly Button _forward = MakeButton("›", "Вперёд");
    private readonly Button _reload = MakeButton("⟳", "Обновить");
    private readonly Button _home = MakeButton("⌂", "Новая вкладка");
    private readonly Button _themeToggle = MakeButton("☀", "Переключить светлую или тёмную тему");
    private readonly GlassPanel _addressFrame = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(14, 8, 14, 7) };
    private readonly Button _newTab = MakeButton("+", "Новая вкладка");
    private readonly Button _closeAll = MakeButton("×", "Закрыть все вкладки");
    private readonly Button _minimize = MakeButton("—", "Свернуть");
    private readonly Button _maximize = MakeButton("□", "Развернуть");
    private readonly Button _closeWindow = MakeButton("×", "Закрыть окно");
    private readonly Label _appMark = new() { Text = "◈", ForeColor = Color.FromArgb(180, 155, 255), Font = new Font("Segoe UI", 15, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Width = 36, Dock = DockStyle.Left };
    private readonly FlowLayoutPanel _windowButtons = new() { Dock = DockStyle.Right, Width = 184, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0), BackColor = Color.Transparent };
    private readonly List<BrowserTab> _tabs = new();
    private BrowserTab? _active;
    private const int PreparingDelayMs = 400;

    private static Task<CoreWebView2Environment>? _environmentTask;
    private bool _changingAddress;
    private bool _isLightTheme;
    private const int WmNcHitTest = 0x84;
    private const int HtLeft = 10, HtRight = 11, HtTop = 12, HtTopLeft = 13, HtTopRight = 14, HtBottom = 15, HtBottomLeft = 16, HtBottomRight = 17;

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
        _themeToggle.Click += (_, _) => ToggleTheme();
        _address.KeyDown += AddressKeyDown;
        KeyDown += MainFormKeyDown;
        _minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maximize.Click += (_, _) => ToggleMaximize();
        _closeWindow.Click += (_, _) => Close();
        Shown += async (_, _) => await CreateTabAsync();
        CrashLogger.Info("Browser", "Main window constructed.");
        FormClosed += (_, _) =>
        {
            CrashLogger.Info("Browser", $"Main window closing; open tabs: {_tabs.Count}.");
            foreach (var tab in _tabs) tab.View.Dispose();
            SearchBackend.Instance.Shutdown();
            CrashLogger.Info("Browser", "Main window closed.");
        };
    }

    private void BuildChrome()
    {
        _tabStrip.Controls.Add(_newTab);
        
        _topBar.Controls.Add(_tabStrip);
        _topBar.Controls.Add(_appMark);
        _windowButtons.Controls.AddRange(new Control[] { _minimize, _maximize, _closeAll, _closeWindow });
        _topBar.Controls.Add(_windowButtons);
        foreach (var control in new Control[] { _appMark, _tabStrip })
        {
            control.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } };
        }

        var nav = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 218, WrapContents = false, Padding = new Padding(4, 0, 4, 0), BackColor = Color.Transparent };
        nav.Controls.AddRange(new Control[] { _back, _forward, _reload, _home, _themeToggle });
        _addressFrame.Controls.Add(_address);
        _addressBar.Controls.Add(_addressFrame);
        _addressBar.Controls.Add(nav);
        _addressFrame.Region = RoundedButton.CreateRoundedRegion(20, Math.Max(2, _addressFrame.Width), Math.Max(2, _addressFrame.Height));
        _addressFrame.Resize += (_, _) => _addressFrame.Region = RoundedButton.CreateRoundedRegion(20, _addressFrame.Width, _addressFrame.Height);
        ApplyChromeTheme();
    }

    private static Button MakeButton(string text, string tooltip)
    {
        var button = new RoundedButton { Text = text, Width = 42, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Color.Transparent, ForeColor = Color.FromArgb(232, 234, 240), Font = new Font("Segoe UI", 11), Margin = new Padding(0), Cursor = Cursors.Hand, TabStop = false, CornerRadius = 9 };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 58, 69);
        button.AccessibleDescription = tooltip;
        var tip = new ToolTip();
        tip.SetToolTip(button, tooltip);
        return button;
    }


    private sealed class GradientPanel : Panel
    {
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color StartColor { get; set; } = Color.FromArgb(30, 32, 40);
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color EndColor { get; set; } = Color.FromArgb(18, 20, 26);
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle, StartColor, EndColor, 0f);
            e.Graphics.FillRectangle(brush, ClientRectangle);
        }
    }

    private sealed class GlassPanel : Panel
    {
        public bool LightTheme { get; set; }

        public GlassPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientRectangle.Width < 2 || ClientRectangle.Height < 2) return;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var bounds = ClientRectangle;
            bounds.Inflate(-1, -1);
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            var d = Math.Max(2, Math.Min(38, Math.Min(bounds.Width, bounds.Height)));
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            var start = LightTheme ? Color.FromArgb(224, 255, 255, 255) : Color.FromArgb(100, 255, 255, 255);
            var end = LightTheme ? Color.FromArgb(174, 241, 245, 255) : Color.FromArgb(62, 167, 151, 218);
            using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(bounds, start, end, 35f);
            e.Graphics.FillPath(brush, path);
            using var pen = new Pen(LightTheme ? Color.FromArgb(180, 255, 255, 255) : Color.FromArgb(92, 224, 211, 255), 1f);
            e.Graphics.DrawPath(pen, path);
        }
    }

    private sealed class RoundedButton : Button
    {
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 9;
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color GradientStart { get; set; } = Color.FromArgb(65, 72, 88);
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color GradientEnd { get; set; } = Color.FromArgb(42, 47, 60);

        public RoundedButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Resize += (_, _) => UpdateRegion();
        }

        public static Region CreateRoundedRegion(int radius, int width, int height)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            var d = Math.Max(2, Math.Min(radius * 2, Math.Min(width, height)));
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(Math.Max(0, width - d), 0, d, d, 270, 90);
            path.AddArc(Math.Max(0, width - d), Math.Max(0, height - d), d, d, 0, 90);
            path.AddArc(0, Math.Max(0, height - d), d, d, 90, 90);
            path.CloseFigure();
            return new Region(path);
        }

        private void UpdateRegion()
        {
            if (Width > 0 && Height > 0) Region = CreateRoundedRegion(CornerRadius, Width, Height);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var bounds = ClientRectangle;
            bounds.Inflate(-1, -1);
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            var d = CornerRadius * 2;
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            var start = Enabled ? GradientStart : Color.FromArgb(45, 47, 53);
            var end = Enabled ? GradientEnd : start;
            if (Capture) { start = Color.FromArgb(86, 98, 122); end = Color.FromArgb(57, 67, 87); }
            using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(bounds, start, end, 90f);
            e.Graphics.FillPath(brush, path);
            if (Focused || Capture)
            {
                using var pen = new Pen(Color.FromArgb(90, 160, 178, 220), 1f);
                e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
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

    private void ToggleTheme()
    {
        _isLightTheme = !_isLightTheme;
        ApplyChromeTheme();
        if (_active?.View.CoreWebView2 is { } core)
        {
            var theme = _isLightTheme ? "light" : "dark";
            _ = core.ExecuteScriptAsync($"document.documentElement.dataset.theme='{theme}'");
        }
    }

    private void ApplyChromeTheme()
    {
        var light = _isLightTheme;
        _topBar.StartColor = light ? Color.FromArgb(246, 248, 253) : Color.FromArgb(39, 37, 54);
        _topBar.EndColor = light ? Color.FromArgb(226, 232, 244) : Color.FromArgb(19, 21, 32);
        _addressBar.StartColor = light ? Color.FromArgb(238, 242, 250) : Color.FromArgb(32, 31, 46);
        _addressBar.EndColor = light ? Color.FromArgb(222, 229, 242) : Color.FromArgb(20, 22, 33);
        _topBar.Invalidate();
        _addressBar.Invalidate();
        _tabStrip.BackColor = Color.Transparent;
        _content.BackColor = light ? Color.FromArgb(246, 248, 252) : Color.FromArgb(14, 15, 23);
        _address.BackColor = light ? Color.FromArgb(239, 243, 250) : Color.FromArgb(39, 38, 54);
        _address.ForeColor = light ? Color.FromArgb(39, 43, 58) : Color.FromArgb(244, 241, 255);
        _addressFrame.LightTheme = light;
        _addressFrame.Invalidate();
        _appMark.ForeColor = light ? Color.FromArgb(105, 88, 190) : Color.FromArgb(194, 169, 255);
        _themeToggle.Text = light ? "☾" : "☀";
        _themeToggle.AccessibleDescription = light ? "Включить тёмную тему" : "Включить светлую тему";

        foreach (var control in new Control[] { _back, _forward, _reload, _home, _themeToggle, _newTab, _closeAll, _minimize, _maximize, _closeWindow })
        {
            if (control is RoundedButton button)
            {
                button.GradientStart = light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(67, 61, 88);
                button.GradientEnd = light ? Color.FromArgb(229, 235, 246) : Color.FromArgb(39, 39, 58);
                button.ForeColor = light ? Color.FromArgb(53, 56, 75) : Color.FromArgb(244, 240, 255);
                button.Invalidate();
            }
        }

        foreach (var tab in _tabs)
            StyleTab(tab, tab == _active);
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        _maximize.Text = WindowState == FormWindowState.Maximized ? "❐" : "□";
    }

    private async Task CreateTabAsync(string? address = null)
    {
        CrashLogger.Info("Tabs", $"Creating tab. Existing tabs: {_tabs.Count}.");
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(18, 20, 25), Visible = false };
        var tabButton = new Button { Text = "🌐", Width = 150, Height = 31, FlatStyle = FlatStyle.Flat, BackColor = _isLightTheme ? Color.FromArgb(235, 239, 248) : Color.FromArgb(31, 30, 45), ForeColor = _isLightTheme ? Color.FromArgb(57, 61, 78) : Color.FromArgb(224, 220, 241), Font = new Font("Segoe UI", 9), TextAlign = ContentAlignment.MiddleLeft, TextImageRelation = TextImageRelation.ImageBeforeText, ImageAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 5, 0), Margin = new Padding(3, 1, 3, 1), Cursor = Cursors.Hand, Tag = null };
        tabButton.FlatAppearance.BorderSize = 0;
        tabButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(43, 46, 55);
        var tab = new BrowserTab { View = view, Button = tabButton };
        tabButton.Tag = tab;
        tabButton.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= tabButton.Width - 30) CloseTab(tab);
            else SelectTab(tab);
        };
        tabButton.MouseEnter += (_, _) => StyleTab(tab, true);
        tabButton.MouseLeave += (_, _) => StyleTab(tab, false);
        _tabs.Add(tab);
        _tabStrip.Controls.Add(tabButton);
        _tabStrip.Controls.SetChildIndex(tabButton, 0);
        _tabStrip.Controls.SetChildIndex(_newTab, _tabStrip.Controls.Count - 1);
        _content.Controls.Add(view);
        SelectTab(tab);

        try
        {
            var environment = await GetEnvironmentAsync();
            await view.EnsureCoreWebView2Async(environment);
            var core = view.CoreWebView2;
            CrashLogger.Info("WebView2", "CoreWebView2 initialized.");
            core.ProcessFailed += (_, e) =>
                CrashLogger.Error("WebView2", $"Browser process failed. Kind={e.ProcessFailedKind}; Description={e.ProcessDescription}; Reason={e.Reason}; ExitCode={e.ExitCode}.");
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = true;
            core.NavigationStarting += (_, e) => { tab.Url = e.Uri; if (_active == tab) SetAddress(e.Uri); };
            core.NewWindowRequested += (_, e) => OnNewWindowRequested(e);
            core.WebMessageReceived += (_, e) => OnWebMessageReceived(tab, core, e);
            core.SourceChanged += (_, _) => { tab.Url = core.Source; if (_active == tab) SetAddress(core.Source); };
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
                catch (Exception ex) { CrashLogger.Exception("WebView2.Favicon", ex, "Could not retrieve or display page favicon."); }
            };
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess)
                    CrashLogger.Warning("Navigation", $"Navigation failed. Url={CrashLogger.SafeUrl(tab.Url)}; WebError={e.WebErrorStatus}; HttpStatus={e.HttpStatusCode}.");
                if (_active == tab) UpdateNavigationButtons();
            };
            if (string.IsNullOrWhiteSpace(address))
                ShowStartPage(core);
            else
                core.Navigate(ResolveAddress(address));
        }
        catch (Exception ex)
        {
            CrashLogger.Exception("WebView2", ex, "Could not initialize a new browser tab.");
            MessageBox.Show(this, "Не удалось запустить WebView2. Установите Microsoft Edge WebView2 Runtime.\n\n" + ex.Message, "Ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowStartPage(CoreWebView2 core)
    {
        CrashLogger.Info("Tabs", "Internal start page displayed.");
        var theme = _isLightTheme ? "light" : "dark";
        core.NavigateToString(StartPageHtml.Replace("data-theme=\"dark\"", $"data-theme=\"{theme}\"", StringComparison.Ordinal));
    }

    private const string StartPageHtml = """
<!doctype html>
<html lang="ru" data-theme="dark">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Новая вкладка</title>
<style>
*{box-sizing:border-box}
:root{color-scheme:dark;--text:#f7f5ff;--muted:#aaa8bd;--surface:rgba(35,34,53,.54);--surface-strong:rgba(43,41,64,.72);--line:rgba(255,255,255,.15);--field:rgba(14,15,26,.42);--accent:#b9a2ff;--accent2:#7b8cff;--shadow:0 28px 90px rgba(0,0,0,.32)}
:root[data-theme="light"]{color-scheme:light;--text:#292d42;--muted:#737b91;--surface:rgba(255,255,255,.58);--surface-strong:rgba(255,255,255,.78);--line:rgba(255,255,255,.78);--field:rgba(255,255,255,.64);--accent:#7764d7;--accent2:#5c9de9;--shadow:0 28px 90px rgba(68,81,120,.16)}
html,body{margin:0;min-height:100%;height:100%;font-family:'Segoe UI',sans-serif}
body{min-height:100vh;overflow:hidden;color:var(--text);background:linear-gradient(135deg,#111522,#19172b 48%,#101b29);transition:background .45s,color .35s}
:root[data-theme="light"] body{background:linear-gradient(135deg,#edf2fb,#e9e9f8 48%,#e5f2f5)}
.ambient{position:fixed;inset:-18%;pointer-events:none;overflow:hidden;filter:saturate(115%)}
.orb{position:absolute;width:44vw;height:44vw;min-width:340px;min-height:340px;border-radius:50%;filter:blur(70px);opacity:.48;transform:translate3d(var(--px,0px),var(--py,0px),0);transition:transform .28s ease-out}
.orb.one{top:0;left:8%;background:radial-gradient(circle,#8c68df 0,rgba(107,83,194,.38) 42%,transparent 72%)}
.orb.two{right:4%;top:20%;background:radial-gradient(circle,#398ec5 0,rgba(62,123,181,.25) 44%,transparent 72%);transform:translate3d(var(--px2,0px),var(--py2,0px),0)}
.orb.three{left:28%;bottom:-30%;background:radial-gradient(circle,#b26dc4 0,rgba(160,93,183,.2) 45%,transparent 72%);transform:translate3d(var(--px3,0px),var(--py3,0px),0)}
:root[data-theme="light"] .orb{opacity:.34}
.grain{position:fixed;inset:0;pointer-events:none;opacity:.13;background-image:radial-gradient(rgba(255,255,255,.6) .55px,transparent .7px);background-size:5px 5px;mask-image:linear-gradient(to bottom,black,transparent 90%)}
.top-actions{position:fixed;top:26px;right:30px;z-index:3;display:flex;gap:10px}
.glass-button{border:1px solid var(--line);border-radius:16px;background:var(--surface);backdrop-filter:blur(22px) saturate(150%);-webkit-backdrop-filter:blur(22px) saturate(150%);color:var(--text);box-shadow:0 8px 26px rgba(0,0,0,.1);cursor:pointer;transition:transform .2s,border-color .2s,background .2s}
.glass-button:hover{transform:translateY(-2px);border-color:var(--accent)}
.theme{width:46px;height:46px;font-size:19px}
main{position:relative;z-index:2;width:min(760px,90vw);margin:0 auto;min-height:100vh;display:flex;flex-direction:column;justify-content:center;align-items:center;padding:80px 0 70px}
.brand{display:flex;align-items:center;gap:12px;margin-bottom:20px;color:var(--accent);font-size:13px;font-weight:650;letter-spacing:3px;text-transform:uppercase}
.brand-mark{width:42px;height:42px;display:grid;place-items:center;border:1px solid var(--line);border-radius:15px;background:var(--surface);backdrop-filter:blur(18px);font-size:21px;box-shadow:0 8px 30px rgba(0,0,0,.12)}
h1{font-size:clamp(38px,6vw,58px);line-height:1.05;letter-spacing:-1.8px;font-weight:650;margin:0;text-align:center}
.subtitle{margin:15px 0 34px;color:var(--muted);font-size:15px;text-align:center}
.search-card{width:100%;padding:13px;border:1px solid var(--line);border-radius:28px;background:var(--surface);backdrop-filter:blur(30px) saturate(155%);-webkit-backdrop-filter:blur(30px) saturate(155%);box-shadow:var(--shadow);position:relative;overflow:hidden}
.search-card:before{content:"";position:absolute;inset:0 12% auto;height:1px;background:linear-gradient(90deg,transparent,rgba(255,255,255,.7),transparent)}
form{height:62px;display:flex;align-items:center;gap:12px;padding:0 8px 0 18px;border:1px solid var(--line);border-radius:19px;background:var(--field);transition:border-color .2s,box-shadow .2s}
form:focus-within{border-color:var(--accent);box-shadow:0 0 0 4px color-mix(in srgb,var(--accent) 18%,transparent)}
.search-icon{font-size:22px;color:var(--muted)}
input{min-width:0;flex:1;border:0;outline:0;background:transparent;color:var(--text);font:16px 'Segoe UI',sans-serif}
input::placeholder{color:var(--muted)}
.submit{height:46px;padding:0 23px;border:0;border-radius:14px;background:linear-gradient(120deg,var(--accent),var(--accent2));color:#17162a;font:650 14px 'Segoe UI',sans-serif;box-shadow:0 7px 22px color-mix(in srgb,var(--accent) 28%,transparent);cursor:pointer;transition:transform .2s,filter .2s}
.submit:hover{transform:translateY(-1px);filter:brightness(1.08)}
.meta{display:flex;justify-content:space-between;gap:12px;margin:15px 5px 1px;color:var(--muted);font-size:12px}
.key{padding:3px 7px;border:1px solid var(--line);border-radius:7px;background:var(--surface-strong);color:var(--text)}
.footer{position:fixed;bottom:22px;left:0;right:0;text-align:center;color:var(--muted);font-size:12px;letter-spacing:.2px}
@media(max-width:560px){.top-actions{top:16px;right:16px}main{width:92vw;padding-top:90px}.search-card{padding:9px;border-radius:23px}form{height:58px;padding-left:13px;gap:8px}.submit{padding:0 15px}.meta{font-size:11px}}
@media(prefers-reduced-motion:reduce){*,*:before,*:after{transition:none!important}.orb{transform:none!important}}
</style>
</head>
<body>
<div class="ambient" aria-hidden="true"><div class="orb one"></div><div class="orb two"></div><div class="orb three"></div></div>
<div class="grain" aria-hidden="true"></div>
<div class="top-actions"><button class="glass-button theme" id="theme" type="button" aria-label="Переключить тему">☾</button></div>
<main>
  <div class="brand"><span class="brand-mark">◈</span><span>Browser experience</span></div>
  <h1>Поиск рядом</h1>
  <p class="subtitle">Ваше пространство для новых открытий.</p>
  <section class="search-card">
    <form id="searchForm">
      <span class="search-icon">⌕</span>
      <input id="query" autofocus autocomplete="off" spellcheck="false" aria-label="Поисковый запрос или адрес сайта" placeholder="Поиск или адрес сайта">
      <button class="submit" type="submit">Найти <span aria-hidden="true">↗</span></button>
    </form>
    <div class="meta"><span>Введите адрес сайта или поисковый запрос</span><span><kbd class="key">Enter</kbd> для поиска</span></div>
  </section>
</main>
<div class="footer">Чистый интерфейс. Ничего лишнего.</div>
<script>
const root=document.documentElement;
const themeButton=document.getElementById('theme');themeButton.textContent=root.dataset.theme==='light'?'☼':'☾';
function setTheme(theme,notify){root.dataset.theme=theme;themeButton.textContent=theme==='light'?'☼':'☾';if(notify&&window.chrome&&window.chrome.webview)window.chrome.webview.postMessage('theme:toggle')}
themeButton.addEventListener('click',()=>setTheme(root.dataset.theme==='light'?'dark':'light',true));
document.getElementById('searchForm').addEventListener('submit',event=>{event.preventDefault();const query=document.getElementById('query').value.trim();if(query&&window.chrome&&window.chrome.webview)window.chrome.webview.postMessage('search:'+query)});
let frame=0,lastX=0,lastY=0;
window.addEventListener('pointermove',event=>{lastX=(event.clientX-innerWidth/2)/innerWidth*24;lastY=(event.clientY-innerHeight/2)/innerHeight*24;if(!frame)frame=requestAnimationFrame(()=>{root.style.setProperty('--px',lastX+'px');root.style.setProperty('--py',lastY+'px');root.style.setProperty('--px2',(-lastX*.7)+'px');root.style.setProperty('--py2',(-lastY*.7)+'px');root.style.setProperty('--px3',(lastX*.45)+'px');root.style.setProperty('--py3',(lastY*.45)+'px');frame=0})},{passive:true});
</script>
</body>
</html>
""";

    private static Task<CoreWebView2Environment> GetEnvironmentAsync()
    {
        if (_environmentTask is not null) return _environmentTask;
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Browser", "WebView2");
        Directory.CreateDirectory(folder);
        _environmentTask = CoreWebView2Environment.CreateAsync(null, folder, new CoreWebView2EnvironmentOptions());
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
        tab.Button.FlatAppearance.BorderColor = _isLightTheme ? Color.FromArgb(155, 143, 205) : Color.FromArgb(135, 116, 190);
        tab.Button.BackColor = _isLightTheme
            ? (highlighted ? Color.FromArgb(255, 255, 255) : Color.FromArgb(232, 237, 247))
            : (highlighted ? Color.FromArgb(62, 56, 82) : Color.FromArgb(29, 29, 43));
        tab.Button.ForeColor = _isLightTheme ? Color.FromArgb(49, 53, 70) : Color.FromArgb(229, 225, 243);
        UpdateTabLabel(tab);
    }

    private static void UpdateTabLabel(BrowserTab tab)
    {
        var title = tab.Title;
        var available = Math.Max(0, tab.Button.Width - 64);
        var max = Math.Clamp(available / 8, 0, 22);
        var label = max >= 5 ? (title.Length > max ? title[..(max - 1)] + "…" : title) : string.Empty;
        var hovered = tab.Button.ClientRectangle.Contains(tab.Button.PointToClient(Cursor.Position));
        var prefix = tab.Button.Image is null ? "🌐 " : string.Empty;
        tab.Button.Text = hovered ? prefix + label + "   ×" : (label.Length > 0 ? prefix + label : "🌐");
        tab.Button.AccessibleName = title;
 
    }

    private void AddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        e.SuppressKeyPress = true;
        NavigateAddress(_address.Text);
    }

    private void MainFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.Shift && e.KeyCode == Keys.L) { CrashLogger.OpenLogDirectory(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.L) { _address.Focus(); _address.SelectAll(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.T) { _ = CreateTabAsync(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.W) { CloseActiveTab(); e.SuppressKeyPress = true; }
    }

    private void NavigateAddress(string input)
    {
        var value = input.Trim();
        if (string.IsNullOrWhiteSpace(value)) return;
        if (_active is not { } tab || tab.View.CoreWebView2 is not { } core) return;
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            core.Navigate(value);
        else if (LooksLikeAddress(value))
            core.Navigate(ResolveAddress(value));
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

        if (message == "theme:toggle")
        {
            ToggleTheme();
            return;
        }
        const string prefix = "search:";
        if (message is null || !message.StartsWith(prefix, StringComparison.Ordinal)) return;
        var query = message[prefix.Length..].Trim();
        if (query.Length == 0) return;
        _ = RunLocalSearchAsync(tab, core, query);
    }

    /// <summary>Queries the local index first; the backend may use Yandex as a web fallback when there are no local matches.</summary>
    private async Task RunLocalSearchAsync(BrowserTab tab, CoreWebView2 core, string query)
    {
        var value = query.Trim();
        if (value.Length == 0) return;

        CrashLogger.Info("Search", $"Local search requested. Query length: {value.Length} characters.");
        if (_active == tab) SetAddress(SearchBackend.SearchUri(value).AbsoluteUri);

        var ready = SearchBackend.Instance.EnsureReadyAsync();
        if (await Task.WhenAny(ready, Task.Delay(PreparingDelayMs)) != ready)
            ShowPreparing(tab, core, value);

        SearchBackendStatus status;
        try
        {
            status = await ready;
        }
        catch (Exception ex)
        {
            CrashLogger.Exception("Search", ex, "Unexpected error while waiting for local search backend.");
            status = SearchBackendStatus.StartFailed;
        }

        if (tab.View.IsDisposed) return;
        try
        {
            CrashLogger.Info("Search", $"Backend readiness result: {status}.");
            if (status == SearchBackendStatus.Ready)
                core.Navigate(SearchBackend.SearchUri(value).AbsoluteUri);
            else
                core.NavigateToString(SearchPages.BackendError(value, status, SearchBackend.Instance.LastLog));
        }
        catch (Exception ex)
        {
            CrashLogger.Exception("Search", ex, "Could not navigate to local search results or error page.");
        }
    }

    private static void ShowPreparing(BrowserTab tab, CoreWebView2 core, string query)
    {
        if (tab.View.IsDisposed) return;
        try
        {
            core.NavigateToString(SearchPages.Preparing(query));
        }
        catch (Exception ex)
        {
            CrashLogger.Exception("Search", ex, "Could not display the local-search preparing page.");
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
        CrashLogger.Info("Tabs", $"Closing tab at index {index}; total tabs: {_tabs.Count}.");
        var wasActive = _active == tab;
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

    private static string ResolveAddress(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? value
            : LooksLikeAddress(value) && (value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || value.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
                ? value
                : "https://" + value;
}

internal static class ControlExtensions
{
    public static void BringToFrontIfVisible(this Control control)
    {
        if (control.Visible) control.BringToFront();
    }
}
