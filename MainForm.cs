using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using Browser.Downloads;
using Browser.Search;
using Browser.Session;
using Browser.Theming;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Browser;

public sealed class MainForm : Form
{
    private sealed class BrowserTabButton : Button
    {
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
public Color FillColor { get; set; } = Color.FromArgb(49, 47, 65);
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
public Color HoverColor { get; set; } = Color.FromArgb(66, 62, 88);
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
public Color OutlineColor { get; set; } = Color.Transparent;
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
public bool IsHighlighted { get; set; }

        // The strip drives these values, so movement and fading stay smooth.
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int TargetLeft { get; set; }
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int TargetTop { get; set; }
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int TargetWidth { get; set; } = 176;
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public float Alpha { get; set; } = 1f;
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public float TargetAlpha { get; set; } = 1f;
        /// <summary>True while the pointer carries the tab above the strip.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Lifted { get; set; }
        /// <summary>True when the pointer pulled the tab out of the strip.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Detached { get; set; }
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color AccentColor { get; set; } = Color.FromArgb(180, 160, 255);
        /// <summary>A width the user dragged for this tab. Zero means the strip decides.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int WidthOverride { get; set; }

        public BrowserTabButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            DoubleBuffered = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Image? CloseIcon { get; set; }

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ShowCloseIcon { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (ClientSize.Width < 1 || ClientSize.Height < 2) return;
            var g = e.Graphics;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Parent?.BackColor ?? BackColor);

            var alpha = (int)Math.Round(Math.Clamp(Alpha, 0f, 1f) * 255);
            if (alpha <= 0) return;

            var bounds = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
            const float radius = 10f;

            if (Lifted)
            {
                // A soft shadow under the tab shows that it floats above the strip.
                var shade = (int)(alpha * .24f);
                for (var layer = 0; layer < 3; layer++)
                {
                    using var shadow = AddressField.Rounded(
                        new RectangleF(bounds.X - layer, bounds.Y + 3f + layer, bounds.Width + layer * 2f, bounds.Height),
                        radius + layer);
                    using var brush = new SolidBrush(Color.FromArgb(Math.Max(1, shade - layer * 6), 0, 0, 0));
                    g.FillPath(brush, shadow);
                }
            }

            using var path = AddressField.Rounded(bounds, radius);
            using (var brush = new SolidBrush(WithAlpha(IsHighlighted || Lifted ? HoverColor : FillColor, alpha)))
                g.FillPath(brush, path);
            if (Detached)
            {
                // A tab that left the strip gets an accent edge, so the separation is easy to see.
                using var accent = new Pen(WithAlpha(AccentColor, alpha), 1.6f);
                g.DrawPath(accent, path);
            }
            else if ((IsHighlighted || Lifted) && OutlineColor.A > 0)
            {
                using var pen = new Pen(WithAlpha(OutlineColor, alpha), 1f);
                g.DrawPath(pen, path);
            }

            if (Width < 14 || alpha < 20) return;

            var textLeft = 10;
            if (Image is not null)
            {
                g.DrawImage(Image, new Rectangle(10, (Height - 16) / 2, 16, 16));
                textLeft = 32;
            }
            var textRight = ShowCloseIcon && CloseIcon is not null ? Width - 30 : Width - 10;
            var textBounds = new Rectangle(textLeft, 0, Math.Max(0, textRight - textLeft), Height);
            TextRenderer.DrawText(g, Text, Font, textBounds, Enabled ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            if (ShowCloseIcon && CloseIcon is not null)
                g.DrawImage(CloseIcon, new Rectangle(Width - 24, (Height - 16) / 2, 16, 16));
        }

        private static Color WithAlpha(Color color, int alpha) =>
            Color.FromArgb(Math.Clamp(color.A * alpha / 255, 0, 255), color.R, color.G, color.B);
    }

    private sealed class BrowserTab
    {
        public required WebView2 View { get; init; }
        public required BrowserTabButton Button { get; init; }
        public string Title { get; set; } = "Новая вкладка";
        public string Url { get; set; } = string.Empty;
        public bool IsStartPage { get; set; }
        public bool IsDownloads { get; set; }
    }

    private readonly Panel _topBar = new() { Dock = DockStyle.Top, Height = 42, BackColor = Color.FromArgb(25, 27, 33) };
    // The strip places its own children, so every tab can glide to a new place.
    private readonly Panel _tabStrip = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(25, 27, 33) };
    private readonly Panel _addressBar = new() { Dock = DockStyle.Top, Height = 48, BackColor = Color.FromArgb(31, 34, 41), Padding = new Padding(10, 7, 10, 7) };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(18, 20, 25) };
    private readonly AddressField _addressFrame = new() { Dock = DockStyle.Fill, Padding = new Padding(16, 6, 8, 6), Margin = new Padding(8, 2, 8, 2) };
    private readonly FlowLayoutPanel _nav = new() { Dock = DockStyle.Left, Width = 186, WrapContents = false, Padding = new Padding(6, 0, 0, 0) };
    private readonly FlowLayoutPanel _navRight = new() { Dock = DockStyle.Right, Width = 48, WrapContents = false, Padding = new Padding(0, 0, 4, 0) };
    private readonly FlowLayoutPanel _tabActions = new() { Dock = DockStyle.Right, Width = 44, WrapContents = false, Padding = new Padding(0, 5, 2, 0), FlowDirection = FlowDirection.LeftToRight };
    // Empty room right of the downloads button, as wide as the three window buttons (46 x 3).
    private readonly Panel _toolbarReserve = new() { Dock = DockStyle.Right, Width = 138 };
    private readonly TabAddButton _newTab = new();
    private readonly BrowserSettings _settings = BrowserSettings.Load();
    private readonly TextBox _address = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5f), BackColor = Color.FromArgb(43, 47, 56), ForeColor = Color.White, PlaceholderText = "Введите адрес или поисковый запрос" };
    private readonly Button _back = MakeButton("‹", "Назад");
    private readonly Button _forward = MakeButton("›", "Вперёд");
    private readonly Button _reload = MakeButton("⟳", "Обновить");
    private readonly Button _home = MakeButton("⌂", "Новая вкладка");
    private readonly Button _closeAll = MakeButton("××", "Закрыть все вкладки");
    private readonly Button _settingsButton = MakeButton("⚙", "Настройки");
    private readonly Button _downloads = MakeButton("↓", "Загрузки");
    private readonly WindowChromeButton _minimize = MakeWindowButton("—", "Свернуть");
    private readonly WindowChromeButton _maximize = MakeWindowButton("□", "Развернуть");
    private readonly WindowChromeButton _closeWindow = MakeWindowButton("×", "Закрыть окно");
    private readonly PictureBox _appMark = new() { AccessibleName = "PacketStauzer", SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(36, 36), Padding = new Padding(3), BackColor = Color.Transparent, Width = 42, Dock = DockStyle.Left };
    private readonly FlowLayoutPanel _windowButtons = new() { Dock = DockStyle.Right, Width = 138, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0), BackColor = Color.FromArgb(25, 27, 33) };
    private readonly List<BrowserTab> _tabs = new();
    private readonly System.Windows.Forms.Timer _sessionTimer = new() { Interval = 1200 };
    private readonly System.Windows.Forms.Timer _tabAnimTimer = new() { Interval = 16 };
    private readonly List<BrowserTab> _closingTabs = new();
    private const int TabMaxWidth = 176;
    private const int TabMinWidth = 40;
    private const int TabResizeMin = 72;
    private const int TabResizeMax = 320;
    private const int TabTop = 4;
    private const int TabHeight = 34;
    private const int TabGap = 3;
    private const int TabStripInset = 5;
    private BrowserTab? _dragTab;
    private BrowserTab? _resizeTab;
    private Point _dragOrigin;
    private int _resizeStartX;
    private int _resizeStartWidth;
    private int _addTargetLeft;
    private bool _draggingTab;
    private bool _tabDetached;
    private BrowserTab? _active;
    private bool _restoringSession;
    private const int PreparingDelayMs = 400;
    private const int MaxRestoredTabs = 40;
    private const int MaxSavedTabs = 40;

    private static Task<CoreWebView2Environment>? _environmentTask;
    private bool _changingAddress;
    private const int WmNcHitTest = 0x84;
    private const int WmNcCalcSize = 0x83;
    private const int WmNcPaint = 0x85;
    private const int WmNcActivate = 0x86;
    private const int WmGetMinMaxInfo = 0x24;
    private const int HtCaption = 2;
    private const int HtLeft = 10, HtRight = 11, HtTop = 12, HtTopLeft = 13, HtTopRight = 14, HtBottom = 15, HtBottomLeft = 16, HtBottomRight = 17;

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    public MainForm()
    {
        Text = "PacketStauzer";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(800, 520);
        Size = new Size(1280, 800);
        KeyPreview = true;
        BuildChrome();
        Controls.Add(_content);
        Controls.Add(_addressBar);
        Controls.Add(_topBar);

        _closeAll.Click += async (_, _) =>
        {
            var confirmed = ConfirmDialog.Ask(this, _settings.Theme, "Закрыть все вкладки",
                "Вы действительно хотите закрыть все вкладки?", "Закрыть все", "Отмена");
            if (confirmed) await CloseAllTabsAsync();
        };
        _back.Click += (_, _) => NavigateHistory(-1);
        _forward.Click += (_, _) => NavigateHistory(1);
        _reload.Click += (_, _) => _active?.View.CoreWebView2?.Reload();
        _home.Click += (_, _) => GoHome();
        _settingsButton.Click += (_, _) => OpenSettings();
        _downloads.Click += (_, _) => OpenDownloads();
        _sessionTimer.Tick += (_, _) => { _sessionTimer.Stop(); SaveSession(); };
        _address.KeyDown += AddressKeyDown;
        KeyDown += MainFormKeyDown;
        _minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maximize.Click += (_, _) => ToggleMaximize();
        _closeWindow.Click += (_, _) => Close();
        Shown += async (_, _) => { GlassTheme.ApplyBackdrop(this); await RestoreSessionAsync(); };
        FormClosing += (_, _) => SaveSession();
        FormClosed += (_, _) =>
        {
            _sessionTimer.Stop();
            foreach (var tab in _tabs) tab.View.Dispose();
            DownloadManager.Instance.Save();
            SearchBackend.Instance.Shutdown();
        };
    }

    private void BuildChrome()
    {
        foreach (var button in new[] { _minimize, _maximize, _closeWindow })
        {
            button.Size = new Size(46, 42);
            button.Margin = Padding.Empty;
        }
        _windowButtons.Controls.AddRange(new Control[] { _minimize, _maximize, _closeWindow });
        _tabActions.Controls.AddRange(new Control[] { _closeAll });
        // The "+" lives on the tab strip itself, so it always follows the last tab.
        _tabStrip.Controls.Add(_newTab);

        // Dock order matters: fill goes first, then the side panels take their space.
        _topBar.Controls.Add(_tabStrip);
        _topBar.Controls.Add(_tabActions);
        _topBar.Controls.Add(_windowButtons);
        _topBar.Controls.Add(_appMark);

        // The empty part of the tab strip moves the window. Tabs handle their own drag.
        _tabStrip.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) BeginWindowDrag(); };
        _tabStrip.DoubleClick += (_, _) => ToggleMaximize();
        _tabStrip.Resize += (_, _) => ScheduleTabLayout();
        _appMark.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) BeginWindowDrag(); };
        _appMark.DoubleClick += (_, _) => ToggleMaximize();

        _nav.Controls.AddRange(new Control[] { _back, _forward, _home, _settingsButton });
        _navRight.Controls.AddRange(new Control[] { _downloads });

        _reload.Size = new Size(26, 26);
        if (_reload is GlassButton reloadButton) reloadButton.CornerRadius = 8;
        _reload.Margin = new Padding(0, 1, 2, 0);
        _reload.Dock = DockStyle.Right;
        _addressFrame.Controls.Add(_address);
        _addressFrame.Controls.Add(_reload);

        _addressBar.Controls.Add(_addressFrame);
        _addressBar.Controls.Add(_nav);
        _addressBar.Controls.Add(_navRight);
        // Docked last, so it is the rightmost block. Nothing is placed inside it on purpose.
        _addressBar.Controls.Add(_toolbarReserve);

        _address.Enter += (_, _) => { _addressFrame.IsActive = true; _addressFrame.Invalidate(); };
        _address.Leave += (_, _) => { _addressFrame.IsActive = false; _addressFrame.Invalidate(); };

        foreach (var button in new[] { _back, _forward, _reload, _home, _closeAll, _downloads, _settingsButton })
            GlassTheme.ApplyRoundedRegion(button, 12);

        _newTab.Click += async (_, _) => await CreateTabAsync();
        Text = $"PacketStauzer {AppInfo.Version}";

        _tabAnimTimer.Tick += (_, _) => AnimateTabs();

        ApplyTheme();
    }

    private static WindowChromeButton MakeWindowButton(string text, string tooltip)
    {
        var button = new WindowChromeButton { Text = text, Size = new Size(46, 42), Margin = Padding.Empty, Font = new Font("Segoe UI", 11f), ForeColor = Color.FromArgb(220, 222, 230) };
        button.AccessibleDescription = tooltip;
        var tip = new ToolTip();
        tip.SetToolTip(button, tooltip);
        return button;
    }

    private static Button MakeButton(string text, string tooltip)
    {
        var button = new GlassButton { Text = text, Width = 38, Height = 34, CornerRadius = 10, FillTop = Color.FromArgb(31, 34, 41), FillBottom = Color.FromArgb(31, 34, 41), BorderColor = Color.Transparent, BackColor = Color.FromArgb(31, 34, 41), ForeColor = Color.FromArgb(220, 222, 230), Font = new Font("Segoe UI", 13, FontStyle.Regular), Margin = new Padding(3, 0, 3, 0), Cursor = Cursors.Hand, TabStop = false, UseVisualStyleBackColor = false };
        button.AccessibleDescription = tooltip;
        var tip = new ToolTip();
        tip.SetToolTip(button, tooltip);
        return button;
    }

    /// <summary>
    /// A borderless window normally can not be resized or snapped, because it has no thick frame.
    /// The native frame is turned on here and then removed from sight in WM_NCCALCSIZE.
    /// </summary>
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x00040000; // WS_THICKFRAME: edge resizing
            cp.Style |= 0x00010000; // WS_MAXIMIZEBOX
            cp.Style |= 0x00020000; // WS_MINIMIZEBOX
            // The thick frame is needed for edge resizing, but it must not bring
            // the native caption back: the browser draws its own chrome.
            cp.Style &= ~0x00C00000; // WS_CAPTION (WS_BORDER | WS_DLGFRAME)
            cp.ExStyle &= ~0x00000100; // no WS_EX_WINDOWEDGE
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmNcCalcSize)
        {
            // The browser is fully client-drawn. Never let DefWindowProc reserve
            // or restore a native caption or frame, including the RECT path.
            m.Result = IntPtr.Zero;
            return;
        }

        if (m.Msg == WmNcPaint)
        {
            // Stops USER32 from painting a pale native title strip over the chrome.
            m.Result = IntPtr.Zero;
            return;
        }

        if (m.Msg == WmNcActivate)
        {
            // Activation must not repaint a native caption in the active colour.
            m.Result = (IntPtr)1;
            return;
        }

        if (m.Msg == WmGetMinMaxInfo)
        {
            base.WndProc(ref m);
            if (WindowState != FormWindowState.Minimized) ApplyWorkArea(m.LParam);
            return;
        }

        if (m.Msg == WmNcHitTest)
        {
            base.WndProc(ref m);
            if ((int)m.Result == 1 && WindowState != FormWindowState.Maximized)
            {
                var p = PointToClient(new Point(m.LParam.ToInt32() & 0xFFFF, (m.LParam.ToInt32() >> 16) & 0xFFFF));
                const int grip = 8;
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

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public NativePoint Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize;
    }

    /// <summary>A maximized window must fill the work area exactly, with no border gap.</summary>
    private void ApplyWorkArea(IntPtr lParam)
    {
        try
        {
            var screen = Screen.FromHandle(Handle);
            var bounds = screen.Bounds;
            var work = screen.WorkingArea;
            var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            info.MaxPosition.X = work.Left - bounds.Left;
            info.MaxPosition.Y = work.Top - bounds.Top;
            info.MaxSize.X = work.Width;
            info.MaxSize.Y = work.Height;
            info.MinTrackSize.X = MinimumSize.Width;
            info.MinTrackSize.Y = MinimumSize.Height;
            Marshal.StructureToPtr(info, lParam, false);
        }
        catch
        {
            // The default values stay in place if the structure can not be read.
        }
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        SyncWindowChrome();
    }

    /// <summary>The icon always follows the real window state, also after a system restore or a drag.</summary>
    private void SyncWindowChrome()
    {
        if (IsDisposed || _maximize is null) return;
        var maximized = WindowState == FormWindowState.Maximized;
        ApplyButtonIcon(_maximize, maximized ? "window-restore" : "window-maximize", "□");
        _maximize.AccessibleDescription = maximized ? "Восстановить" : "Развернуть";
        _maximize.Invalidate();
        GlassTheme.SetRoundedCorners(this, !maximized);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        SyncWindowChrome();
        ScheduleTabLayout();
    }

    /// <summary>Starts a native window move. A maximized window is first restored under the pointer.</summary>
    private void BeginWindowDrag()
    {
        if (WindowState == FormWindowState.Maximized)
        {
            var cursor = Cursor.Position;
            var work = Screen.FromPoint(cursor).WorkingArea;
            var ratio = Math.Clamp((cursor.X - Left) / (double)Math.Max(1, Width), .12, .88);
            WindowState = FormWindowState.Normal;
            var newLeft = cursor.X - (int)(Width * ratio);
            Location = new Point(
                Math.Clamp(newLeft, work.Left, Math.Max(work.Left, work.Right - Width)),
                Math.Clamp(cursor.Y - 18, work.Top, Math.Max(work.Top, work.Bottom - 40)));
            SyncWindowChrome();
        }
        ReleaseCapture();
        SendMessage(Handle, 0xA1, (IntPtr)HtCaption, IntPtr.Zero);
    }

    private async Task CreateTabAsync(string? address = null, bool downloads = false)
    {
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = GlassTheme.Get(_settings.Theme).Page, Visible = false };
        var tabButton = new BrowserTabButton { Text = "🌐", Width = 176, Height = 34, BackColor = _topBar.BackColor, ForeColor = Color.FromArgb(205, 207, 216), Font = new Font("Segoe UI", 9.5f), TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(3, 1, 3, 1), Cursor = Cursors.Hand, Tag = null };
        tabButton.CloseIcon = IconAssets.Get("tab-close", _settings.Theme, 16);
        tabButton.FlatAppearance.BorderSize = 0;
        tabButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(43, 46, 55);
        GlassTheme.ApplyRoundedRegion(tabButton, 12);
        var tab = new BrowserTab { View = view, Button = tabButton, Title = downloads ? "Загрузки" : "Новая вкладка" };
        tabButton.Tag = tab;
        tabButton.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (IsResizeEdge(tabButton, e.Location))
            {
                _resizeTab = tab;
                _resizeStartX = Cursor.Position.X;
                _resizeStartWidth = tabButton.Width;
                return;
            }
            _dragTab = tab;
            _dragOrigin = e.Location;
            _draggingTab = false;
        };
        tabButton.MouseMove += (_, e) =>
        {
            if (_resizeTab == tab) { ResizeTab(tab); return; }
            if (_dragTab != tab || e.Button != MouseButtons.Left)
            {
                if (_dragTab is null && _resizeTab is null)
                    tabButton.Cursor = IsResizeEdge(tabButton, e.Location) ? Cursors.SizeWE : Cursors.Hand;
                return;
            }
            if (!_draggingTab && Math.Abs(e.X - _dragOrigin.X) >= 6) StartTabDrag(tab);
            if (_draggingTab) DragTabTo(tab);
        };
        tabButton.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (_resizeTab == tab) { _resizeTab = null; ScheduleSessionSave(); return; }
            var wasDragging = _draggingTab && _dragTab == tab;
            _dragTab = null;
            _draggingTab = false;
            if (wasDragging) { EndTabDrag(tab); return; }
            if (e.X >= tabButton.Width - 30 && tabButton.Width >= 88) CloseTab(tab);
            else SelectTab(tab);
        };
        tabButton.MouseEnter += (_, _) => StyleTab(tab, true);
        tabButton.MouseLeave += (_, _) =>
        {
            if (_dragTab is null && _resizeTab is null) tabButton.Cursor = Cursors.Hand;
            StyleTab(tab, false);
        };
        _tabs.Add(tab);
        _tabStrip.Controls.Add(tabButton);
        _content.Controls.Add(view);
        MoveAddButtonLast();
        // A new tab opens from zero width and fades in, so its neighbours can move aside.
        tabButton.Alpha = 0f;
        tabButton.TargetAlpha = 1f;
        UpdateTabTargets();
        tabButton.Bounds = new Rectangle(tabButton.TargetLeft, TabTop, 0, TabHeight);
        LayoutTabs();
        SelectTab(tab);

        try
        {
            var environment = await GetEnvironmentAsync(_settings);
            await view.EnsureCoreWebView2Async(environment);
            var core = view.CoreWebView2;
            DownloadManager.Instance.Attach(core);
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = true;
            core.NavigationStarting += (_, e) =>
            {
                var isInternalPage = e.Uri.Equals("about:blank", StringComparison.OrdinalIgnoreCase) || e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
                if (!isInternalPage) tab.IsDownloads = false;
                tab.IsStartPage = isInternalPage && !tab.IsDownloads;
                tab.Url = isInternalPage ? string.Empty : e.Uri;
                if (_active == tab) SetAddress(tab.Url);
                ScheduleSessionSave();
            };
            core.NewWindowRequested += (_, e) => OnNewWindowRequested(e);
            core.WebMessageReceived += (_, e) => OnWebMessageReceived(tab, core, e);
            core.SourceChanged += (_, _) => { tab.Url = tab.IsStartPage || tab.IsDownloads ? string.Empty : core.Source; if (_active == tab) SetAddress(tab.Url); ScheduleSessionSave(); };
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
            core.NavigationCompleted += (_, _) =>
            {
                if (_active == tab) UpdateNavigationButtons();
                if (tab.IsStartPage) ApplyStartPageTheme(tab);
                ScheduleSessionSave();
            };
            if (downloads)
            {
                tab.IsDownloads = true;
                tab.IsStartPage = false;
                tab.Url = string.Empty;
                var kind = GlassTheme.IsDark(_settings.Theme) ? ThemeKind.Dark : ThemeKind.Light;
                core.NavigateToString(DownloadsPage.Html(ThemePalette.FromPalette(GlassTheme.Get(_settings.Theme), kind)));
            }
            else if (string.IsNullOrWhiteSpace(address))
                ShowStartPage(tab, core);
            else
                core.Navigate(ResolveAddress(address));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось запустить WebView2. Установите Microsoft Edge WebView2 Runtime.\n\n" + ex.Message, "Ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        ScheduleSessionSave();
    }

    private void ShowStartPage(BrowserTab tab, CoreWebView2 core)
    {
        tab.IsStartPage = true;
        core.NavigateToString(BuildStartPageHtml());
    }

    private string BuildStartPageHtml()
    {
        var theme = GlassTheme.IsDark(_settings.Theme) ? "dark" : "light";
        var logoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "app-logo.png");
        var logoMarkup = File.Exists(logoPath)
            ? $"<img class=\"mark\" alt=\"PacketStauzer\" src=\"data:image/png;base64,{Convert.ToBase64String(File.ReadAllBytes(logoPath))}\">"
            : "<div class=\"mark mark-fallback\">P</div>";
        var tiles = JsonSerializer.Serialize(LoadQuickLinks().Select(link => new
        {
            title = link.Title,
            url = link.Url,
            initial = link.Initial,
        }));
        return StartPageHtml
            .Replace("__THEME__", theme)
            .Replace("__BRAND_MARK__", logoMarkup)
            .Replace("__QUICKLINKS__", tiles);
    }

    private sealed record QuickLink(string Title, string Url, string Initial);

    private static readonly (string Title, string Url)[] DefaultQuickLinks =
    {
        ("Яндекс", "https://yandex.ru"),
        ("YouTube", "https://www.youtube.com"),
        ("GitHub", "https://github.com"),
        ("Википедия", "https://ru.wikipedia.org"),
        ("Почта", "https://mail.yandex.ru"),
        ("Карты", "https://yandex.ru/maps"),
    };

    private static string QuickLinksPath => Path.Combine(BrowserSettings.Folder, "quicklinks.json");

    /// <summary>The tile order is saved by the start page itself, so a reordered grid survives a restart.</summary>
    private static List<QuickLink> LoadQuickLinks()
    {
        var saved = new List<string>();
        try
        {
            if (File.Exists(QuickLinksPath))
            {
                var urls = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(QuickLinksPath));
                if (urls is not null) saved.AddRange(urls.Where(url => !string.IsNullOrWhiteSpace(url)));
            }
        }
        catch
        {
            // A broken file falls back to the default set.
        }

        var result = new List<QuickLink>();
        foreach (var url in saved)
            result.Add(MakeQuickLink(url));
        foreach (var (title, url) in DefaultQuickLinks)
            if (!result.Any(link => link.Url.Equals(url, StringComparison.OrdinalIgnoreCase)))
                result.Add(new QuickLink(title, url, title[..1].ToUpperInvariant()));
        return result;
    }

    private static QuickLink MakeQuickLink(string url)
    {
        var known = DefaultQuickLinks.FirstOrDefault(item => item.Url.Equals(url, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(known.Title)) return new QuickLink(known.Title, url, known.Title[..1].ToUpperInvariant());
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return new QuickLink(url, url, "?");
        var host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host[4..] : uri.Host;
        var label = host.Split('.')[0];
        if (label.Length == 0) label = host;
        return new QuickLink(char.ToUpperInvariant(label[0]) + label[1..], url, char.ToUpperInvariant(label[0]).ToString());
    }

    private static void SaveQuickLinks(string json)
    {
        try
        {
            var urls = JsonSerializer.Deserialize<List<string>>(json);
            if (urls is null || urls.Count == 0) return;
            Directory.CreateDirectory(BrowserSettings.Folder);
            File.WriteAllText(QuickLinksPath, JsonSerializer.Serialize(urls, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // The page keeps working with the order it already shows.
        }
    }

    private const string StartPageHtml = """
<!doctype html>
<html lang="ru">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Новая вкладка</title>
<style>
:root{color-scheme:light dark}
*{box-sizing:border-box}
html,body{height:100%;margin:0;font-family:"Segoe UI",Arial,sans-serif;overflow:hidden}
/* Fixed rows and no viewport units: the page keeps its place when a tab is shown again. */
body{display:grid;grid-template-rows:minmax(16px,1fr) auto minmax(52px,1.35fr);justify-items:center;align-items:center;position:relative;overflow:hidden}
body[data-theme="dark"]{--text:#f4f3fb;--muted:#a3a6b8;--glass:rgba(38,42,57,.55);--glass2:rgba(52,56,74,.55);--stroke:rgba(255,255,255,.13);--field:rgba(17,20,30,.46);--accent:#b4a0ff;--shadow:rgba(0,0,0,.34);--glow-a:rgba(158,126,255,.62);--glow-b:rgba(108,152,255,.4);--ripple:rgba(198,180,255,.55);--ripple-2:rgba(255,255,255,.22);background:radial-gradient(ellipse at 50% 40%,#28273c 0,#191d2a 45%,#11141d 100%);color:var(--text)}
body[data-theme="light"]{--text:#252b3a;--muted:#747e91;--glass:rgba(255,255,255,.6);--glass2:rgba(255,255,255,.76);--stroke:rgba(255,255,255,.85);--field:rgba(255,255,255,.72);--accent:#6974c7;--shadow:rgba(56,67,100,.14);--glow-a:rgba(132,152,255,.46);--glow-b:rgba(146,214,255,.36);--ripple:rgba(110,130,210,.34);--ripple-2:rgba(255,255,255,.65);background:radial-gradient(ellipse at 50% 38%,#fff 0,#f3f5fa 48%,#e9eef7 100%);color:var(--text)}
.ambient{position:fixed;inset:0;pointer-events:none;overflow:hidden;z-index:0}
.orb{position:absolute;width:44vw;height:44vw;min-width:340px;min-height:340px;border-radius:50%;filter:blur(70px);opacity:.26;will-change:transform}
.orb.a{left:2%;top:-4%;background:radial-gradient(circle,#8c7cdb,transparent 68%)}
.orb.b{right:0;bottom:-8%;background:radial-gradient(circle,#6aa6c9,transparent 68%)}
.orb.c{width:24vw;height:24vw;left:40%;bottom:0;background:radial-gradient(circle,#b8a0ed,transparent 70%);opacity:.16}
.liquid,.ripples{position:fixed;inset:0;pointer-events:none;overflow:hidden}
.liquid{z-index:1}
.ripples{z-index:3}
/* Two soft layers follow the pointer at different speeds, so the light looks like it flows. */
.glow{position:absolute;left:0;top:0;width:64vmax;height:64vmax;margin:-32vmax 0 0 -32vmax;border-radius:50%;background:radial-gradient(circle at 50% 50%,var(--glow-a) 0%,color-mix(in srgb,var(--glow-a) 42%,transparent) 44%,transparent 72%);filter:blur(28px);opacity:0;transform:translate3d(-200px,-200px,0);transition:opacity .45s ease;will-change:transform,opacity}
.wake{position:absolute;left:0;top:0;width:36vmax;height:36vmax;margin:-18vmax 0 0 -18vmax;border-radius:50%;background:radial-gradient(circle at 50% 50%,var(--glow-b) 0%,transparent 66%);filter:blur(42px);opacity:0;transform:translate3d(-200px,-200px,0);transition:opacity .6s ease;will-change:transform,opacity}
.ripple{position:absolute;width:16px;height:16px;margin:-8px 0 0 -8px;border-radius:50%;pointer-events:none;background:radial-gradient(circle,var(--ripple) 0%,color-mix(in srgb,var(--ripple) 26%,transparent) 52%,transparent 72%);border:1px solid var(--ripple-2);animation:ripple 760ms cubic-bezier(.2,.66,.32,1) forwards}
.ripple.soft{animation-duration:1040ms;opacity:.5}
@keyframes ripple{0%{transform:scale(.35);opacity:.9}65%{opacity:.26}100%{transform:scale(8.5);opacity:0}}
main{position:relative;z-index:2;grid-row:2;grid-column:1;width:min(780px,90vw);text-align:center;padding:20px 20px 26px}
.brand{display:flex;align-items:center;justify-content:center;gap:12px;margin-bottom:26px}
.mark{width:42px;height:42px;object-fit:contain;padding:4px;border-radius:14px;background:var(--glass2);border:1px solid var(--stroke);box-shadow:0 10px 32px var(--shadow)}.mark-fallback{display:grid;place-items:center;font-size:23px;font-weight:700;color:var(--accent)}
.brand-name{font-size:13px;letter-spacing:.22em;text-transform:uppercase;font-weight:650;color:var(--muted)}
h1{font-size:clamp(30px,4vw,43px);font-weight:620;letter-spacing:-.045em;margin:0 0 12px}
.sub{font-size:14px;color:var(--muted);margin:0 0 30px}
.glass{background:var(--glass);border:1px solid var(--stroke);border-radius:26px;padding:12px;box-shadow:0 24px 80px var(--shadow),inset 0 1px 0 rgba(255,255,255,.22);backdrop-filter:blur(26px) saturate(145%);-webkit-backdrop-filter:blur(26px) saturate(145%)}
.search{height:60px;display:flex;align-items:center;gap:13px;background:var(--field);border:1px solid var(--stroke);border-radius:18px;padding:0 20px;}
.search:focus-within{border-color:var(--accent);box-shadow:0 0 0 4px color-mix(in srgb,var(--accent) 15%,transparent);transform:translateY(-1px)}
.search-icon{font-size:22px;color:var(--muted)}
input{width:100%;border:0;outline:0;background:transparent;color:var(--text);font:16px "Segoe UI",sans-serif}
input::placeholder{color:var(--muted)}
.hint{font-size:12px;color:var(--muted);margin:16px 0 0}
.tiles{display:flex;flex-wrap:wrap;justify-content:center;gap:12px;margin:26px auto 0;max-width:680px;min-height:104px;align-content:flex-start}
.tile{width:96px;height:96px;border-radius:22px;background:var(--glass);border:1px solid var(--stroke);display:flex;flex-direction:column;align-items:center;justify-content:center;gap:9px;text-decoration:none;color:var(--text);font-size:12px;backdrop-filter:blur(20px) saturate(150%);-webkit-backdrop-filter:blur(20px) saturate(150%);box-shadow:inset 0 1px 0 rgba(255,255,255,.18),0 10px 26px var(--shadow);transition:transform .32s cubic-bezier(.22,1,.36,1),box-shadow .32s,border-color .25s,background .25s;will-change:transform;touch-action:none;user-select:none;cursor:grab;overflow:hidden}
.tile:hover{transform:translateY(-4px);border-color:var(--accent);box-shadow:inset 0 1px 0 rgba(255,255,255,.26),0 18px 38px var(--shadow)}
.tile .dot{width:34px;height:34px;border-radius:12px;display:grid;place-items:center;font-weight:650;font-size:15px;background:var(--glass2);border:1px solid var(--stroke);color:var(--accent)}
.tile .name{max-width:84px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.tile.dragging{cursor:grabbing;z-index:5;transform:scale(1.07);background:var(--glass2);border-color:var(--accent);box-shadow:inset 0 1px 0 rgba(255,255,255,.3),0 26px 56px var(--shadow)}
@media(max-width:560px){body{grid-template-rows:minmax(8px,1fr) auto minmax(28px,1fr)}main{width:96vw;padding:12px}.glass{border-radius:21px}.tiles{gap:8px}.tile{width:80px;height:80px;border-radius:18px}}
@media(prefers-reduced-motion:reduce){.glow,.wake,.ripple{display:none}}
</style>
</head>
<body data-theme="__THEME__">
<div class="ambient"><div class="orb a"></div><div class="orb b"></div><div class="orb c"></div></div>
<div class="liquid" aria-hidden="true"><div class="wake" id="wake"></div><div class="glow" id="glow"></div></div>
<div class="ripples" id="ripples" aria-hidden="true"></div>
<main>
  <div class="brand">__BRAND_MARK__<div class="brand-name">PACKETSTAUZER</div></div>
  <h1>Новая вкладка</h1>
  <p class="sub">Всё нужное начинается с одного запроса.</p>
  <div class="glass">
    <form class="search" id="search-form">
      <span class="search-icon">⌕</span>
      <input id="q" autocomplete="off" spellcheck="false" placeholder="Поиск или адрес сайта">
    </form>
    <div class="hint">Введите поисковый запрос или адрес сайта</div>
  </div>
  <div class="tiles" id="tiles"></div>
</main>
<script>
const links = __QUICKLINKS__;
const grid = document.getElementById('tiles');
let drag = null, startX = 0, startY = 0, active = false, moved = false;

// --- Liquid glass: a soft light follows the pointer, a wave answers every click. ---
const glow = document.getElementById('glow');
const wake = document.getElementById('wake');
const ripples = document.getElementById('ripples');
const pointer = { x: innerWidth * .5, y: innerHeight * .42, active: false };
const fast = { x: pointer.x, y: pointer.y };
const slow = { x: pointer.x, y: pointer.y };
let frame = 0, energy = 0;

function step() {
  frame = 0;
  fast.x += (pointer.x - fast.x) * .16;
  fast.y += (pointer.y - fast.y) * .16;
  slow.x += (fast.x - slow.x) * .085;
  slow.y += (fast.y - slow.y) * .085;
  const lift = 1 + Math.min(.16, energy * .2);
  glow.style.transform = 'translate3d(' + fast.x.toFixed(1) + 'px,' + fast.y.toFixed(1) + 'px,0) scale(' + lift.toFixed(3) + ')';
  wake.style.transform = 'translate3d(' + slow.x.toFixed(1) + 'px,' + slow.y.toFixed(1) + 'px,0) scale(' + (1.08 + Math.min(.24, energy * .3)).toFixed(3) + ')';
  glow.style.opacity = (pointer.active ? .5 + Math.min(.34, energy * .5) : 0).toFixed(3);
  wake.style.opacity = (pointer.active ? .42 + Math.min(.28, energy * .4) : 0).toFixed(3);
  energy *= .92;
  const busy = Math.abs(pointer.x - fast.x) > .4 || Math.abs(pointer.y - fast.y) > .4 ||
    Math.abs(fast.x - slow.x) > .4 || Math.abs(fast.y - slow.y) > .4 || energy > .02;
  if (busy) frame = requestAnimationFrame(step);
}

function kick() { if (!frame) frame = requestAnimationFrame(step); }

function wave(x, y, extra) {
  if (ripples.childElementCount > 16 && ripples.firstElementChild) ripples.firstElementChild.remove();
  const ring = document.createElement('span');
  ring.className = 'ripple' + (extra ? ' ' + extra : '');
  ring.style.left = x + 'px';
  ring.style.top = y + 'px';
  ripples.append(ring);
  ring.addEventListener('animationend', () => ring.remove(), { once: true });
}

addEventListener('pointermove', e => {
  const dx = e.clientX - pointer.x, dy = e.clientY - pointer.y;
  pointer.x = e.clientX; pointer.y = e.clientY;
  pointer.active = true;
  energy = Math.min(1, energy + Math.sqrt(dx * dx + dy * dy) / 240);
  kick();
}, { passive: true });

addEventListener('pointerdown', e => {
  if (e.button !== 0) return;
  pointer.x = e.clientX; pointer.y = e.clientY; pointer.active = true;
  energy = Math.min(1, energy + .35);
  kick();
  wave(e.clientX, e.clientY, '');
  setTimeout(() => wave(e.clientX, e.clientY, 'soft'), 90);
}, { passive: true });

addEventListener('pointerup', () => { energy = Math.min(1, energy + .1); kick(); }, { passive: true });
document.addEventListener('mouseleave', () => { pointer.active = false; kick(); });
addEventListener('blur', () => { pointer.active = false; kick(); });

// The page never scrolls, so a tab that is shown again cannot sit a few pixels off.
addEventListener('scroll', () => { if (scrollX || scrollY) window.scrollTo(0, 0); }, { passive: true });
addEventListener('resize', () => { window.scrollTo(0, 0); if (pointer.active) kick(); }, { passive: true });

const field = document.getElementById('q');
function focusField() { try { field.focus({ preventScroll: true }); } catch (err) { } }
focusField();
addEventListener('load', focusField);

function makeTile(item) {
  const a = document.createElement('a');
  a.className = 'tile';
  a.href = item.url;
  a.dataset.url = item.url;
  a.draggable = false;
  a.title = item.url;
  const dot = document.createElement('span');
  dot.className = 'dot';
  dot.textContent = item.initial || (item.title || '?').charAt(0).toUpperCase();
  const name = document.createElement('span');
  name.className = 'name';
  name.textContent = item.title;
  a.append(dot, name);
  a.addEventListener('click', e => { if (moved) { e.preventDefault(); moved = false; } });
  a.addEventListener('pointerdown', e => begin(e, a));
  a.addEventListener('pointermove', move);
  a.addEventListener('pointerup', end);
  a.addEventListener('pointercancel', end);
  return a;
}

links.forEach(item => grid.append(makeTile(item)));

document.getElementById('search-form').addEventListener('submit', e => {
  e.preventDefault();
  const q = document.getElementById('q').value.trim();
  if (q && window.chrome && chrome.webview) chrome.webview.postMessage('search:' + q);
});

function begin(e, tile) {
  if (e.button !== 0) return;
  drag = { el: tile, id: e.pointerId };
  startX = e.clientX; startY = e.clientY; active = false; moved = false;
}

function move(e) {
  if (!drag || e.pointerId !== drag.id) return;
  if (!active) {
    if (Math.abs(e.clientX - startX) + Math.abs(e.clientY - startY) < 6) return;
    active = true;
    drag.el.classList.add('dragging');
    try { drag.el.setPointerCapture(drag.id); } catch (err) { }
  }
  e.preventDefault();
  const target = [...grid.children].find(t => {
    if (t === drag.el) return false;
    const r = t.getBoundingClientRect();
    return e.clientX >= r.left && e.clientX <= r.right && e.clientY >= r.top && e.clientY <= r.bottom;
  });
  if (!target) return;
  flip(() => {
    const kids = [...grid.children];
    const from = kids.indexOf(drag.el), to = kids.indexOf(target);
    if (from < 0 || to < 0) return;
    if (from < to) grid.insertBefore(drag.el, target.nextSibling);
    else grid.insertBefore(drag.el, target);
  });
}

function end(e) {
  if (!drag || e.pointerId !== drag.id) return;
  const wasActive = active;
  drag.el.classList.remove('dragging');
  drag = null; active = false;
  if (wasActive) { moved = true; remember(); }
}

function flip(mutate) {
  const before = new Map();
  for (const t of grid.children) before.set(t, t.getBoundingClientRect());
  mutate();
  for (const t of grid.children) {
    const b = before.get(t);
    if (!b) continue;
    const r = t.getBoundingClientRect();
    const dx = b.left - r.left, dy = b.top - r.top;
    if (!dx && !dy) continue;
    t.animate(
      [{ transform: 'translate(' + dx + 'px,' + dy + 'px)' }, { transform: 'translate(0,0)' }],
      { duration: 340, easing: 'cubic-bezier(.22,1,.36,1)' }
    );
  }
}

function remember() {
  const urls = [...grid.children].map(t => t.dataset.url);
  try { localStorage.setItem('quicklinks', JSON.stringify(urls)); } catch (err) { }
  if (window.chrome && chrome.webview) chrome.webview.postMessage('quicklinks:' + JSON.stringify(urls));
}
</script>
</body>
</html>
""";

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
                "Cloudflare" => "https://cloudflare-dns.com/dns-query{?dns}",
                "Google" => "https://dns.google/dns-query{?dns}",
                "Quad9" => "https://dns.quad9.net/dns-query{?dns}",
                "Custom" => settings.CustomDohUrl,
                _ => null
            };

            if (!string.IsNullOrWhiteSpace(template) &&
                Uri.TryCreate(template.Replace("{?dns}", ""), UriKind.Absolute, out var resolver) &&
                resolver.Scheme == Uri.UriSchemeHttps)
            {
                options.AdditionalBrowserArguments =
                    "--dns-over-https-mode=secure --dns-over-https-templates=" + template;
            }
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
        var palette = GlassTheme.Get(_settings.Theme);
        tab.Button.IsHighlighted = highlighted;
        tab.Button.FillColor = highlighted ? palette.ActiveTab : palette.Glass;
        tab.Button.HoverColor = palette.Hover;
        tab.Button.OutlineColor = highlighted ? palette.Border : Color.Transparent;
        tab.Button.AccentColor = palette.Accent;
        tab.Button.BackColor = highlighted ? palette.ActiveTab : palette.Glass;
        tab.Button.ForeColor = palette.Text;
        tab.Button.Invalidate();
        UpdateTabLabel(tab);
    }

    /// <summary>Tab labels shrink in steps: full title, then the first word, then only the page icon.</summary>
    private static void UpdateTabLabel(BrowserTab tab)
    {
        var title = string.IsNullOrWhiteSpace(tab.Title) ? "Новая вкладка" : tab.Title.Trim();
        var width = tab.Button.Width;
        var hasIcon = tab.Button.Image is not null;
        var showClose = width >= 88 && tab.Button.ClientRectangle.Contains(tab.Button.PointToClient(Cursor.Position));
        var prefix = hasIcon ? string.Empty : "🌐 ";
        var reserved = (hasIcon ? 32 : 12) + (showClose ? 28 : 8) + prefix.Length * 7;
        var capacity = Math.Max(0, (width - reserved) / 7);

        string label;
        if (capacity < 5)
        {
            label = string.Empty;
        }
        else if (width < 132)
        {
            var firstWord = title.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? title;
            label = firstWord.Length > capacity ? firstWord[..Math.Max(1, capacity - 1)] + "…" : firstWord;
        }
        else
        {
            label = title.Length > capacity ? title[..Math.Max(1, capacity - 1)] + "…" : title;
        }

        tab.Button.ShowCloseIcon = showClose;
        tab.Button.Text = label.Length > 0 ? prefix + label : hasIcon ? string.Empty : "🌐";
        tab.Button.AccessibleName = title;
        tab.Button.Invalidate();
    }

    /// <summary>The strip positions its own children. Every change glides to the new place.</summary>
    private void LayoutTabs(bool animate = true)
    {
        if (_tabs is null || _tabStrip is null || _tabAnimTimer is null || _tabStrip.IsDisposed) return;
        UpdateTabTargets();
        MoveAddButtonLast();
        if (animate)
        {
            _tabAnimTimer.Start();
            return;
        }
        _tabAnimTimer.Stop();
        foreach (var tab in _tabs) SnapTab(tab.Button);
        foreach (var tab in _closingTabs) SnapTab(tab.Button);
        SnapAddButton();
    }

    /// <summary>Computes the slot of every tab. A dragged tab follows the pointer instead.</summary>
    private void UpdateTabTargets()
    {
        var addSlot = _newTab.Width + _newTab.Margin.Horizontal;
        var available = Math.Max(24, _tabStrip.ClientSize.Width - TabStripInset * 2 - addSlot);
        var gaps = TabGap * Math.Max(0, _tabs.Count - 1);
        var room = Math.Max(0, available - gaps);

        var fixedWidth = 0;
        var flexible = 0;
        foreach (var tab in _tabs)
        {
            if (tab.Button.WidthOverride > 0) fixedWidth += tab.Button.WidthOverride;
            else flexible++;
        }
        var baseWidth = flexible > 0
            ? Math.Clamp((room - fixedWidth) / flexible, TabMinWidth, TabMaxWidth)
            : TabMinWidth;

        var x = TabStripInset;
        foreach (var tab in _tabs)
        {
            var width = tab.Button.WidthOverride > 0 ? tab.Button.WidthOverride : baseWidth;
            if (_draggingTab && tab == _dragTab)
            {
                // The dragged tab is placed from the pointer. A pulled-out tab leaves no slot.
                if (!_tabDetached) x += width + TabGap;
                continue;
            }
            tab.Button.TargetLeft = x;
            tab.Button.TargetWidth = width;
            tab.Button.TargetTop = TabTop;
            x += width + TabGap;
        }

        _addTargetLeft = Math.Clamp(x - TabGap + 2, TabStripInset, Math.Max(TabStripInset, _tabStrip.ClientSize.Width - addSlot));
    }

    /// <summary>One eased step of every tab toward its slot. Runs only while something moves.</summary>
    private void AnimateTabs()
    {
        if (_tabStrip.IsDisposed) { _tabAnimTimer.Stop(); return; }
        var moving = false;
        foreach (var tab in _tabs)
            if (StepTab(tab)) moving = true;

        foreach (var tab in _closingTabs.ToArray())
        {
            if (tab.Button.IsDisposed) { _closingTabs.Remove(tab); continue; }
            if (StepButton(tab.Button)) { moving = true; continue; }
            FinishClosingTab(tab);
        }

        if (StepAddButton()) moving = true;
        if (!moving) _tabAnimTimer.Stop();
    }

    private bool StepTab(BrowserTab tab)
    {
        var button = tab.Button;
        if (button.IsDisposed) return false;
        var wasWidth = button.Width;
        var moving = StepButton(button);
        if (button.Width != wasWidth) UpdateTabLabel(tab);
        return moving;
    }

    private bool StepButton(BrowserTabButton button)
    {
        if (button.IsDisposed) return false;
        var moving = false;
        var left = Approach(button.Left, button.TargetLeft, ref moving);
        var top = Approach(button.Top, button.TargetTop, ref moving);
        var width = Approach(button.Width, Math.Max(0, button.TargetWidth), ref moving);

        if (Math.Abs(button.Alpha - button.TargetAlpha) > .01f)
        {
            var next = button.Alpha + (button.TargetAlpha - button.Alpha) * .35f;
            if (Math.Abs(next - button.TargetAlpha) < .02f) next = button.TargetAlpha;
            button.Alpha = next;
            moving = true;
        }
        else button.Alpha = button.TargetAlpha;

        if (left != button.Left || top != button.Top || width != button.Width)
            button.Bounds = new Rectangle(left, top, width, TabHeight);
        if (moving) button.Invalidate();
        return moving;
    }

    /// <summary>Moves a value a part of the way to its target, so nothing jumps.</summary>
    private static int Approach(int current, int target, ref bool moving)
    {
        if (current == target) return current;
        var diff = target - current;
        var step = Math.Max(1, (int)Math.Ceiling(Math.Abs(diff) * .28));
        if (step >= Math.Abs(diff)) return target;
        moving = true;
        return current + Math.Sign(diff) * step;
    }

    private bool StepAddButton()
    {
        if (_newTab.IsDisposed) return false;
        var moving = false;
        var top = Math.Max(0, (_tabStrip.ClientSize.Height - _newTab.Height) / 2);
        var left = Approach(_newTab.Left, _addTargetLeft, ref moving);
        var y = Approach(_newTab.Top, top, ref moving);
        if (left != _newTab.Left || y != _newTab.Top) _newTab.Location = new Point(left, y);
        return moving;
    }

    private void SnapTab(BrowserTabButton button)
    {
        if (button.IsDisposed) return;
        button.Alpha = button.TargetAlpha;
        button.Bounds = new Rectangle(button.TargetLeft, button.TargetTop, Math.Max(0, button.TargetWidth), TabHeight);
        button.Invalidate();
    }

    private void SnapAddButton()
    {
        if (_newTab.IsDisposed) return;
        var top = Math.Max(0, (_tabStrip.ClientSize.Height - _newTab.Height) / 2);
        _newTab.Location = new Point(_addTargetLeft, top);
    }

    private void ScheduleTabLayout()
    {
        if (IsDisposed) return;
        LayoutTabs();
    }

    /// <summary>The last few pixels on the right of a tab change its width.</summary>
    private static bool IsResizeEdge(Control button, Point location) =>
        button.Width >= TabResizeMin && location.X >= button.Width - 6;

    private void StartTabDrag(BrowserTab tab)
    {
        _draggingTab = true;
        tab.Button.Lifted = true;
        tab.Button.TargetTop = TabTop - 3;
        tab.Button.BringToFront();
        _tabAnimTimer.Start();
    }

    /// <summary>Carries the tab with the pointer, swaps the order and keeps the others moving.</summary>
    private void DragTabTo(BrowserTab tab)
    {
        var local = _tabStrip.PointToClient(Cursor.Position);
        if (_tabs.Count > 1)
        {
            var targetIndex = _tabs.Count - 1;
            for (var i = 0; i < _tabs.Count; i++)
            {
                var other = _tabs[i];
                if (other == tab) continue;
                if (local.X < other.Button.Left + other.Button.Width / 2) { targetIndex = i; break; }
            }
            var currentIndex = _tabs.IndexOf(tab);
            targetIndex = Math.Clamp(targetIndex, 0, _tabs.Count - 1);
            if (currentIndex >= 0 && targetIndex != currentIndex)
            {
                _tabs.RemoveAt(currentIndex);
                _tabs.Insert(targetIndex, tab);
            }
        }

        // A tab pulled out of the strip is shown as separated. It returns safely on release.
        _tabDetached = !_tabStrip.ClientRectangle.Contains(local) &&
            (local.Y < -18 || local.Y > _tabStrip.ClientSize.Height + 18 || local.X < -32 || local.X > _tabStrip.ClientSize.Width + 32);
        tab.Button.Detached = _tabDetached;
        tab.Button.Lifted = true;

        UpdateTabTargets();
        // The tab follows the pointer with a little smoothing, not a hard snap.
        tab.Button.TargetLeft = local.X - tab.Button.Width / 2;
        tab.Button.TargetTop = TabTop - 3;
        _tabAnimTimer.Start();
    }

    private void EndTabDrag(BrowserTab tab)
    {
        _tabDetached = false;
        tab.Button.Lifted = false;
        tab.Button.Detached = false;
        tab.Button.TargetTop = TabTop;
        tab.Button.Cursor = Cursors.Hand;
        LayoutTabs();
        ScheduleSessionSave();
    }

    /// <summary>Width resize from the right edge. The neighbours slide to keep the row inside the strip.</summary>
    private void ResizeTab(BrowserTab tab)
    {
        var delta = Cursor.Position.X - _resizeStartX;
        var reserved = TabStripInset * 2 + _newTab.Width + _newTab.Margin.Horizontal +
            TabGap * Math.Max(0, _tabs.Count - 1);
        foreach (var other in _tabs)
        {
            if (other == tab) continue;
            reserved += other.Button.WidthOverride > 0 ? other.Button.WidthOverride : other.Button.Width;
        }
        var room = _tabStrip.ClientSize.Width - reserved;
        var limit = Math.Max(TabResizeMin, Math.Min(TabResizeMax, room));
        var width = Math.Clamp(_resizeStartWidth + delta, TabResizeMin, limit);
        if (tab.Button.WidthOverride == width) return;
        tab.Button.WidthOverride = width;
        UpdateTabTargets();
        _tabAnimTimer.Start();
    }

    /// <summary>Removes a closed tab from the strip after its fade and shrink.</summary>
    private void FinishClosingTab(BrowserTab tab)
    {
        _closingTabs.Remove(tab);
        var button = tab.Button;
        _tabStrip.Controls.Remove(button);
        button.Image?.Dispose();
        button.Dispose();
    }

    /// <summary>Keeps the "+" at the end of the strip, directly after the last tab.</summary>
    private void MoveAddButtonLast()
    {
        if (_tabStrip.IsDisposed || _newTab.IsDisposed) return;
        if (!_tabStrip.Controls.Contains(_newTab)) return;
        var last = _tabStrip.Controls.Count - 1;
        if (_tabStrip.Controls.GetChildIndex(_newTab) != last)
            _tabStrip.Controls.SetChildIndex(_newTab, last);
    }

    private void OpenSettings()
    {
        using var dialog = new SettingsForm(_settings, ApplyTheme);
        dialog.ShowDialog(this);
        ApplyTheme();
    }

    private void ApplyTheme()
    {
        var palette = GlassTheme.Get(_settings.Theme);
        var barColor = palette.ToolbarEnd;
        var kind = GlassTheme.IsDark(_settings.Theme) ? ThemeKind.Dark : ThemeKind.Light;

        _topBar.BackColor = palette.Chrome;
        _tabStrip.BackColor = palette.Chrome;
        _tabActions.BackColor = palette.Chrome;
        _addressBar.BackColor = barColor;
        _nav.BackColor = barColor;
        _navRight.BackColor = barColor;
        // The capsule paints its own background; this colour is only what its children clear to.
        _addressFrame.BackColor = palette.Input;
        _addressFrame.FillColor = palette.Input;
        _addressFrame.BorderColor = palette.Border;
        _addressFrame.AccentColor = palette.Accent;
        _address.BackColor = palette.Input;
        _address.ForeColor = palette.Text;
        _content.BackColor = palette.Page;
        _windowButtons.BackColor = palette.Chrome;
        _appMark.Image = IconAssets.GetLogo();
        _addressFrame.Padding = new Padding(16, 6, 8, 6);
        _addressFrame.Invalidate();

        ApplyButtonIcon(_back, "nav-back", "‹");
        ApplyButtonIcon(_forward, "nav-forward", "›");
        ApplyButtonIcon(_reload, "nav-reload", "⟳");
        ApplyButtonIcon(_home, "nav-home", "⌂");
        ApplyButtonIcon(_downloads, "action-downloads", "↓");
        ApplyButtonIcon(_settingsButton, "action-settings", "⚙");
        ApplyButtonIcon(_newTab, "action-new-tab", "+");
        ApplyButtonIcon(_closeAll, "action-close-all-tabs", "××");

        // One button system: a flat glass plate, no outline, raised only on hover.
        foreach (var button in new[] { _back, _forward, _reload, _home, _downloads, _settingsButton })
        {
            button.BackColor = barColor;
            button.ForeColor = palette.Text;
            if (button is GlassButton glass)
            {
                glass.FillTop = palette.Glass;
                glass.FillBottom = palette.Glass;
                glass.BorderColor = Color.Transparent;
                glass.HoverTint = palette.Text;
                glass.Invalidate();
            }
        }

        _closeAll.BackColor = palette.Chrome;
        _closeAll.ForeColor = palette.Muted;
        if (_closeAll is GlassButton closeAllGlass)
        {
            closeAllGlass.IsFlat = true;
            closeAllGlass.FillTop = palette.Hover;
            closeAllGlass.FillBottom = palette.Hover;
            closeAllGlass.BorderColor = Color.Transparent;
            closeAllGlass.HoverTint = palette.Text;
            closeAllGlass.Invalidate();
        }

        _newTab.BackColor = palette.Chrome;
        _newTab.ForeColor = palette.Muted;
        _newTab.FillTop = palette.Hover;
        _newTab.FillBottom = palette.Hover;
        _newTab.BorderColor = Color.Transparent;
        _newTab.HoverTint = palette.Text;
        _newTab.Invalidate();

        ApplyButtonIcon(_minimize, "window-minimize", "—");
        ApplyButtonIcon(_maximize, WindowState == FormWindowState.Maximized ? "window-restore" : "window-maximize", "□");
        ApplyButtonIcon(_closeWindow, "window-close", "×");
        foreach (var button in new[] { _minimize, _maximize, _closeWindow })
        {
            button.BackColor = palette.Chrome;
            button.ForeColor = palette.Text;
            if (button is GlassButton glass)
            {
                glass.IsFlat = true;
                glass.FillTop = palette.Hover;
                glass.FillBottom = palette.Hover;
                glass.BorderColor = Color.Transparent;
                glass.HoverTint = palette.Text;
                glass.Invalidate();
            }
        }
        _closeWindow.HoverTint = Color.FromArgb(196, 43, 28);
        _closeWindow.ForeColor = palette.Text;
        _closeWindow.Invalidate();

        _toolbarReserve.BackColor = barColor;

        var downloadsHtml = DownloadsPage.Html(ThemePalette.FromPalette(palette, kind));
        foreach (var tab in _tabs)
        {
            tab.Button.CloseIcon = IconAssets.Get("tab-close", _settings.Theme, 16);
            tab.View.DefaultBackgroundColor = palette.Page;
            StyleTab(tab, tab == _active);
            if (tab.IsStartPage) ApplyStartPageTheme(tab);
            if (tab.IsDownloads && tab.View.CoreWebView2 is { } downloadsCore)
            {
                try { downloadsCore.NavigateToString(downloadsHtml); }
                catch { /* the tab can be closing */ }
            }
        }

        _topBar.Invalidate();
        _addressBar.Invalidate();
        _addressFrame.Invalidate();
        _content.Invalidate();
        LayoutTabs(animate: false);
    }

    private void ApplyButtonIcon(Button button, string assetName, string fallback)
    {
        button.Image = IconAssets.Get(assetName, _settings.Theme, 20);
        button.ImageAlign = ContentAlignment.MiddleCenter;
        button.TextImageRelation = TextImageRelation.Overlay;
        button.Text = button.Image is null ? fallback : string.Empty;
    }

    private void ApplyStartPageTheme(BrowserTab tab)
    {
        if (tab.View.IsDisposed || tab.View.CoreWebView2 is not { } core || !tab.IsStartPage) return;
        var pageTheme = GlassTheme.IsDark(_settings.Theme) ? "dark" : "light";
        var script = $"(() => {{ const apply = () => {{ if (!document.body) return false; document.body.dataset.theme = '{pageTheme}'; document.documentElement.style.colorScheme = '{pageTheme}'; return true; }}; if (!apply()) document.addEventListener('DOMContentLoaded', apply, {{ once: true }}); }})()";
        _ = core.ExecuteScriptAsync(script);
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
            core.Navigate(value);
        else if (LooksLikeAddress(value))
            core.Navigate(ResolveAddress(value));
        else
            _ = RunSearchAsync(tab, core, value);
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

        if (message is null) return;

        if (message.StartsWith("downloads:", StringComparison.Ordinal))
        {
            HandleDownloadsMessage(core, message);
            return;
        }

        const string quickLinksPrefix = "quicklinks:";
        if (message.StartsWith(quickLinksPrefix, StringComparison.Ordinal))
        {
            SaveQuickLinks(message[quickLinksPrefix.Length..]);
            return;
        }

        const string prefix = "search:";
        if (!message.StartsWith(prefix, StringComparison.Ordinal)) return;
        var query = message[prefix.Length..].Trim();
        if (query.Length == 0) return;
        _ = RunSearchAsync(tab, core, query);
    }

    private void OpenDownloads()
    {
        var existing = _tabs.FirstOrDefault(t => t.IsDownloads);
        if (existing is not null)
        {
            SelectTab(existing);
            return;
        }
        _ = CreateTabAsync(null, true);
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

    /// <summary>Sends the query to the engine from settings. Yandex is an ordinary internet page.</summary>
    private Task RunSearchAsync(BrowserTab tab, CoreWebView2 core, string query)
    {
        var value = query.Trim();
        if (value.Length == 0) return Task.CompletedTask;

        if (_settings.SearchEngine != "LocalIndex")
        {
            tab.IsStartPage = false;
            tab.IsDownloads = false;
            core.Navigate(SearchEngines.Yandex(value).AbsoluteUri);
            ScheduleSessionSave();
            return Task.CompletedTask;
        }

        return RunLocalSearchAsync(tab, core, value);
    }

    /// <summary>Asks the local backend for a results page. Used only when the user chose the local index.</summary>
    private async Task RunLocalSearchAsync(BrowserTab tab, CoreWebView2 core, string query)
    {
        var value = query.Trim();
        if (value.Length == 0) return;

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
            _active.Url = string.Empty;
            _active.IsDownloads = false;
            _active.Title = "Новая вкладка";
            ShowStartPage(_active, core);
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
        if (_dragTab == tab) { _dragTab = null; _draggingTab = false; _tabDetached = false; }
        if (_resizeTab == tab) _resizeTab = null;
        _content.Controls.Remove(tab.View);
        tab.View.Dispose();

        // The tab shrinks and fades where it stands, so the neighbours slide into its place.
        var button = tab.Button;
        button.Lifted = false;
        button.Detached = false;
        button.WidthOverride = 0;
        button.TargetLeft = button.Left;
        button.TargetTop = button.Top;
        button.TargetWidth = 0;
        button.TargetAlpha = 0f;
        button.Text = string.Empty;
        button.ShowCloseIcon = false;
        _closingTabs.Add(tab);
        if (_active == tab) _active = null;

        if (_tabs.Count == 0)
        {
            _ = CreateTabAsync();
            LayoutTabs();
            return;
        }
        if (wasActive) SelectTab(_tabs[Math.Clamp(index - 1, 0, _tabs.Count - 1)]);
        LayoutTabs();
        ScheduleSessionSave();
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
        foreach (var tab in _closingTabs.ToArray()) FinishClosingTab(tab);
        _tabs.Clear();
        _dragTab = null;
        _resizeTab = null;
        _draggingTab = false;
        _tabDetached = false;
        _active = null;
        await CreateTabAsync();
        ScheduleSessionSave();
    }

    private List<BrowserTab> OrderedTabs()
    {
        var ordered = new List<BrowserTab>();
        foreach (var tab in _tabs)
            if (!tab.Button.IsDisposed) ordered.Add(tab);
        return ordered;
    }

    /// <summary>Writes tabs, their visual order and the active tab. A failed write must not break the browser.</summary>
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
                    Url = tab.IsDownloads ? string.Empty : tab.Url,
                    Title = tab.Title,
                    Downloads = tab.IsDownloads,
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
            var tabs = state.Tabs.Take(MaxRestoredTabs).ToList();
            // Tabs are appended to the strip, so the saved order is restored from left to right.
            foreach (var item in tabs)
            {
                if (item.Downloads) await CreateTabAsync(null, true);
                else await CreateTabAsync(string.IsNullOrWhiteSpace(item.Url) ? null : item.Url);
            }

            var ordered = OrderedTabs();
            if (ordered.Count > 0)
                SelectTab(ordered[Math.Clamp(state.ActiveIndex, 0, ordered.Count - 1)]);
        }
        finally
        {
            _restoringSession = false;
        }
        ScheduleSessionSave();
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

    private string ResolveAddress(string value) =>
        value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? value
            : LooksLikeAddress(value) && (value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || value.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
                ? value
                : (_settings.DefaultProtocol == "http" ? "http://" : "https://") + value;
}

internal static class ControlExtensions
{
    public static void BringToFrontIfVisible(this Control control)
    {
        if (control.Visible) control.BringToFront();
    }
}
