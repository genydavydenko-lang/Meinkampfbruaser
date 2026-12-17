using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using Browser.Downloads;
using Browser.History;
using Browser.Security;
using Browser.Updates;
using Browser.Search;
using Browser.Session;
using Browser.Theming;
using Browser.Workspace;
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
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string GroupName { get; set; } = "Без группы";
        /// <summary>True when this tab is part of a named group and paints the group plate.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool Grouped { get; set; }
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool ActiveTab { get; set; }
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Color GroupFillColor { get; set; } = Color.FromArgb(27, 29, 40);
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool GroupFirst { get; set; }
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool GroupLast { get; set; }
        private bool _closeHover;
        /// <summary>A width the user dragged for this tab. Zero means the strip decides.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public int WidthOverride { get; set; }
        /// <summary>How fast the tab chases its target. The dragged tab follows the pointer faster.</summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public float FollowSpeed { get; set; } = .28f;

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
            // A grouped tab sits on one continuous group plate. Clearing to the plate colour keeps
            // the rounded tab corners seamless instead of punching the strip colour through the group.
            g.Clear(Grouped ? GroupFillColor : Parent?.BackColor ?? BackColor);

            var alpha = (int)Math.Round(Math.Clamp(Alpha, 0f, 1f) * 255);
            if (alpha <= 0) return;

            // Firefox-style tab shape: rounded top corners, square bottom that joins the toolbar.
            // A lifted or detached tab becomes a floating pill so it reads as a separate object.
            var bounds = Lifted || Detached
                ? new RectangleF(.5f, .5f, Width - 1f, Height - 1f)
                : new RectangleF(0, 0, Width, Height);
            var radius = (float)UiRadius.Control;
            if (Lifted)
            {
                // A soft shadow shows that the tab floats. It fades to a fully transparent
                // edge, so no dark plate and no black corner can appear while the tab moves.
                using var shadowPath = UiGeometry.Rounded(
                    new RectangleF(bounds.X, bounds.Y + 2f, bounds.Width, bounds.Height), radius);
                using var shadowBrush = new PathGradientBrush(shadowPath)
                {
                    CenterColor = Color.FromArgb((int)(alpha * .26f), 0, 0, 0),
                    SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) },
                    CenterPoint = new PointF(Width / 2f, Height / 2f + 3f),
                };
                g.FillPath(shadowBrush, shadowPath);
            }

            using var path = UiGeometry.Rounded(bounds, radius);
            using (var brush = new SolidBrush(WithAlpha(IsHighlighted || Lifted ? HoverColor : FillColor, alpha)))
                g.FillPath(brush, path);
            if (Grouped && ActiveTab && !Lifted && !Detached && Width > 24)
            {
                // A short accent line marks the active tab inside the group without a second outline.
                using var accentPen = new Pen(WithAlpha(AccentColor, alpha), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(accentPen, radius + 2f, 3f, Width - radius - 2f, 3f);
            }
            if (Detached)
            {
                using var accent = new Pen(WithAlpha(AccentColor, alpha), 1.6f);
                g.DrawPath(accent, path);
            }

            if (Width < 14 || alpha < 20) return;

            var textLeft = 10;
            var centerY = Height / 2 - 1;
            if (Image is not null && Width >= 78)
            {
                g.DrawImage(Image, new Rectangle(10, centerY - 8, 16, 16));
                textLeft = 32;
            }
            var textRight = ShowCloseIcon ? Width - 30 : Width - 10;
            var textBounds = new Rectangle(textLeft, 0, Math.Max(0, textRight - textLeft), Height - 1);
            TextRenderer.DrawText(g, Text, Font, textBounds, Enabled ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            if (ShowCloseIcon)
            {
                if (_closeHover)
                {
                    using var hoverPath = AddressField.Rounded(new RectangleF(Width - 28, (Height - 24) / 2f, 24, 24), 7f);
                    using var hoverFill = new SolidBrush(WithAlpha(Color.FromArgb(60, ForeColor), alpha));
                    g.FillPath(hoverFill, hoverPath);
                }
                if (CloseIcon is not null)
                    g.DrawImage(CloseIcon, new Rectangle(Width - 24, (Height - 16) / 2, 16, 16));
                else
                {
                    var cx = Width - 16f;
                    var cy = Height / 2f;
                    using var closePen = new Pen(WithAlpha(ForeColor, alpha), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLine(closePen, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
                    g.DrawLine(closePen, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var over = ShowCloseIcon && e.X >= Width - 28;
            if (over != _closeHover) { _closeHover = over; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_closeHover) { _closeHover = false; Invalidate(); }
            base.OnMouseLeave(e);
        }

        private static Color WithAlpha(Color color, int alpha) =>
            Color.FromArgb(Math.Clamp(color.A * alpha / 255, 0, 255), color.R, color.G, color.B);
    }

    private sealed class BrowserTab
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public required WebView2 View { get; init; }
        public required BrowserTabButton Button { get; init; }
        public string Title { get; set; } = "Новая вкладка";
        public string Url { get; set; } = string.Empty;
        public bool IsStartPage { get; set; }
        public bool IsWorkspace { get; set; }
        public bool IsDownloads { get; set; }
        public bool IsHistory { get; set; }
        public bool WorkspaceLoaded { get; set; }
        public bool WorkspacePreviewCaptureRunning { get; set; }
        public string Group { get; set; } = "Без группы";
        public string? WorkspacePreview { get; set; }
        public string? FaviconDataUrl { get; set; }
        public int FaviconRequestVersion;
        public HashSet<string> PasswordPromptKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>What the engine says about the connection of the page in this tab.</summary>
        public ConnectionSecurity Security { get; set; } = ConnectionSecurity.Internal;
        public string SecurityNote { get; set; } = string.Empty;
        /// <summary>Host of the last certificate error, so the user can allow it for this session.</summary>
        public string? CertificateHost { get; set; }
        public string? CertificateUrl { get; set; }
        /// <summary>Set when a typed address was opened as https first and may need an http fallback.</summary>
        public string? FallbackHttpsUrl { get; set; }
        public string? FallbackHttpUrl { get; set; }
    }

    private readonly Panel _topBar = new() { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(25, 27, 33) };
    // The strip places its own children, so every tab can glide to a new place.
    private readonly BufferedPanel _tabStrip = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(25, 27, 33) };
    private readonly Panel _addressBar = new() { Dock = DockStyle.Top, Height = 48, BackColor = Color.FromArgb(31, 34, 41), Padding = new Padding(10, 7, 10, 7) };
    private readonly BufferedPanel _content = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 26, 36) };
    // The tools panel gets its own docked column between the rail and the page. The page
    // shrinks to the remaining width, so the tools never cover web content.
    private readonly BufferedPanel _sidebarHost = new() { Dock = DockStyle.Left, Width = 0, Visible = false, BackColor = Color.FromArgb(24, 26, 36), Padding = new Padding(0, 6, 6, 8) };
    private readonly BrowserStage _browserHost = new() { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 26, 36), SurfaceColor = Color.FromArgb(17, 19, 27) };
    private readonly AddressField _addressFrame = new() { Dock = DockStyle.Fill, Padding = new Padding(6, 6, 8, 6), Margin = new Padding(8, 2, 8, 2) };
    private readonly FlowLayoutPanel _nav = new() { Dock = DockStyle.Left, Width = 230, WrapContents = false, Padding = new Padding(6, 0, 0, 0) };
    private readonly FlowLayoutPanel _navRight = new() { Dock = DockStyle.Right, Width = 138, WrapContents = false, Padding = new Padding(0, 0, 4, 0) };
    private readonly FlowLayoutPanel _tabActions = new() { Dock = DockStyle.Right, Width = 48, WrapContents = false, Padding = new Padding(0, 0, 2, 0), FlowDirection = FlowDirection.LeftToRight };
    // Empty room right of the downloads button, as wide as the three window buttons (46 x 3).
    private readonly Panel _toolbarReserve = new() { Dock = DockStyle.Right, Width = 138 };
    private readonly TabAddButton _newTab = new();
    private readonly BrowserSettings _settings = BrowserSettings.Load();
    private readonly WorkspaceStore _workspaceStore = new();
    private readonly HistoryStore _historyStore = new();
    private readonly System.Windows.Forms.Timer _updateTimer = new() { Interval = 60 * 60 * 1000 };
    private readonly Panel _updateBanner = new() { Dock = DockStyle.Top, Height = 36, Visible = false, Padding = new Padding(12, 3, 10, 3) };
    private readonly Label _updateBannerText = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly Button _updateInstall = MakeButton("Установить", "Скачать и установить обновление");
    private BrowserUpdate? _pendingUpdate;
    private readonly TextBox _address = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5f), BackColor = Color.FromArgb(43, 47, 56), ForeColor = Color.White, PlaceholderText = "Введите адрес или поисковый запрос" };
    // The tool rail is part of the left shell column. It is never docked on the right.
    private readonly BufferedPanel _toolRail = new() { Dock = DockStyle.Left, Width = 52, BackColor = Color.FromArgb(24, 26, 36), Padding = new Padding(5, 6, 5, 0) };
    private readonly FlowLayoutPanel _toolRailButtons = new() { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Color.Transparent };
    private readonly Button _toolChatButton = MakeButton("✦", "ChatGPT");
    private readonly Button _toolPasswordsButton = MakeButton("⌑", "Пароли");
    private readonly Button _toolDownloadsButton = MakeButton("↓", "Загрузки");
    private readonly Button _toolExtensionsButton = MakeButton("🧩", "Расширения");
    private BrowserExtensionsPanel? _extensionsPanel;
    private Form? _extensionsWindow;
    private readonly GlassCard _rightSidebar = new() { Dock = DockStyle.Fill, Visible = false, FillTop = Color.FromArgb(43, 42, 59), FillBottom = Color.FromArgb(43, 42, 59), BorderColor = Color.FromArgb(78, 77, 101), OutsideColor = Color.FromArgb(24, 26, 36), Radius = UiRadius.Panel, ClipRounded = true, Padding = Padding.Empty };
    private readonly System.Windows.Forms.Timer _sidebarSlideTimer = new() { Interval = 15 };
    private long _sidebarAnimationStart;
    private int _sidebarAnimationStartWidth;
    private int _sidebarPreferredWidth = 160;
    private const int SidebarMinWidth = 148;
    private const int SidebarMinBrowserWidth = 320;
    private const int SidebarCompactWidth = 160;
    private int _sidebarSlideTarget;
    private readonly SidebarHeaderPanel _sidebarHeader = new() { Dock = DockStyle.Top, Height = 42, BackColor = Color.FromArgb(43, 42, 59), LineColor = Color.FromArgb(78, 77, 101), Padding = new Padding(10, 4, 8, 4) };
    private readonly Label _sidebarTitleLabel = new() { Text = "Инструменты", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(235, 237, 245), BackColor = Color.Transparent, Font = new Font("Segoe UI Semibold", 9.5f), AutoEllipsis = true };
    private readonly Panel _sidebarContent = new() { Dock = DockStyle.Fill, BackColor = Color.Transparent };
    private readonly WebView2 _assistantSidebarView = new() { Dock = DockStyle.Fill, Visible = false, DefaultBackgroundColor = Color.FromArgb(24, 27, 38) };
    private readonly WebView2 _downloadsSidebarView = new() { Dock = DockStyle.Fill, Visible = false, DefaultBackgroundColor = Color.FromArgb(24, 27, 38) };
    private readonly Panel _sidebarGrip = new() { Dock = DockStyle.Right, Width = 5, Cursor = Cursors.SizeWE, BackColor = Color.FromArgb(95, 105, 135) };
    private bool _sidebarResizing;
    private int _sidebarResizeX;
    private bool _assistantSidebarReady;
    private bool _assistantSidebarEventsAttached;
    private bool _downloadsSidebarReady;
    private PasswordManagerForm? _passwordSidebar;
    private string? _passwordSidebarTheme;
    private readonly PasswordVault _passwordVault = new();
    private readonly Label _sidebarHome = new() { Dock = DockStyle.Fill, Text = "Выберите инструмент слева", TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(175, 180, 198), BackColor = Color.Transparent };
    private readonly GlassCard _downloadsPopup = new() { Size = new Size(360, 330), Visible = false, Radius = UiRadius.Panel, ClipRounded = true, FillTop = Color.FromArgb(49, 47, 65), FillBottom = Color.FromArgb(27, 29, 40), BorderColor = Color.FromArgb(78, 77, 101), OutsideColor = Color.FromArgb(17, 19, 27), BackColor = Color.FromArgb(27, 29, 40), Padding = new Padding(12) };
    private readonly FlowLayoutPanel _downloadsPopupList = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Color.Transparent };
    private readonly Label _downloadsPopupTitle = new() { Text = "Последние загрузки", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10f) };
    private readonly Button _downloadsPopupClose = MakeButton("×", "Закрыть список загрузок");
    private readonly Button _downloadsPopupAll = MakeButton("Все загрузки", "Открыть все загрузки");
    private readonly System.Windows.Forms.Timer _downloadsPopupTimer = new() { Interval = 900 };
    private string _downloadsPopupFingerprint = "\0";
    private readonly Button _back = MakeButton("‹", "Назад");
    private readonly Button _forward = MakeButton("›", "Вперёд");
    private readonly Button _reload = MakeButton("⟳", "Обновить");
    private readonly Button _home = MakeButton("⌂", "Новая вкладка");
    private readonly Button _closeAll = MakeButton("××", "Закрыть все вкладки");
    private readonly Button _settingsButton = MakeButton("⚙", "Настройки");
    private readonly Button _sidebarCloseButton = MakeButton("×", "Закрыть панель");
    private readonly Button _downloads = MakeButton("↓", "Загрузки");
    private readonly Button _checkUpdates = MakeButton("↻", "Проверить обновления GitHub");
    private readonly WindowChromeButton _minimize = MakeWindowButton("—", "Свернуть");
    private readonly WindowChromeButton _maximize = MakeWindowButton("□", "Развернуть");
    private readonly WindowChromeButton _closeWindow = MakeWindowButton("×", "Закрыть окно");
    private readonly PictureBox _appMark = new() { AccessibleName = "PacketStauzer", SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(36, 36), Padding = new Padding(3), BackColor = Color.Transparent, Width = 42, Dock = DockStyle.Left };
    private readonly FlowLayoutPanel _windowButtons = new() { Dock = DockStyle.Right, Width = 138, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0), BackColor = Color.FromArgb(25, 27, 33) };
    private readonly List<BrowserTab> _tabs = new();
    private readonly System.Windows.Forms.Timer _sessionTimer = new() { Interval = 1200 };
    private readonly System.Windows.Forms.Timer _tabAnimTimer = new() { Interval = 16 };
    private readonly Font _groupLabelFont = new("Segoe UI Semibold", 8f);
    private readonly System.Windows.Forms.Timer _pageChromeTimer = new() { Interval = 700 };
    private readonly SecurityBadge _security = new() { Dock = DockStyle.Left, Width = 28, Margin = new Padding(2, 0, 2, 0), TabStop = false, Cursor = Cursors.Hand };
    private readonly ToolTip _securityTip = new();
    private readonly HashSet<string> _allowedCertificateHosts = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<BrowserTab> _closingTabs = new();
    private const int TabMaxWidth = 176;
    private const int TabMinWidth = 40;
    private const int TabResizeMin = 72;
    private const int TabResizeMax = 320;
    // One compact caption row sits above the tabs inside the same strip, so a group name never
    // touches tab titles and the top edge stays free for window resizing.
    private const int TabTop = 5;
    private const int TabHeight = 36;
    private const int TabGap = UiRadius.TabGap;
    private const int TabStripInset = 5;
    private BrowserTab? _dragTab;
    private BrowserTab? _resizeTab;
    private BrowserTab? _headerHitTab;
    private Point _headerHitOrigin;
    private bool _headerHitDragging;
    // Drag state: the drag never reorders the list. It only moves a gap between frozen slots,
    // so the neighbours can not compute a new order from their own moving positions.
    private int[] _dragSlots = Array.Empty<int>();
    private int[] _dragSlotCounts = Array.Empty<int>();
    private int _dragHome;
    private int _dragSlot;
    private int _dragInsert;
    private const int DragSwapMargin = 8;
    private Point _dragOrigin;
    private int _resizeStartX;
    private int _resizeStartWidth;
    private int _addTargetLeft;
    private bool _draggingTab;
    private bool _tabDetached;
    private readonly List<BrowserTab> _draggedTabs = new();
    private readonly Dictionary<BrowserTab, int> _draggedOffsets = new();
    private int _draggedBlockWidth;
    private int _dragAnchorOffset;
    private int _dragInsertBase;
    private bool _dragSingleTab;
    private BrowserTab? _active;
    private string? _lastNonWorkspaceTabId;
    private bool _restoringSession;
    private const int PreparingDelayMs = 400;
    private const int MaxRestoredTabs = 40;
    private const int MaxSavedTabs = 40;

    private static Task<CoreWebView2Environment>? _environmentTask;
    private readonly SemaphoreSlim _webViewInitializationGate = new(3, 3);
    private FormWindowState _lastObservedWindowState = FormWindowState.Normal;
    private bool _changingAddress;
    private bool _adaptiveChromeUpdating;
    private Color? _lastAdaptiveChromeColor;
    private readonly System.Windows.Forms.Timer _adaptiveAnimTimer = new() { Interval = 15 };
    private Color _adaptiveFrom;
    private Color _adaptiveTo;
    private Color _adaptivePainted;
    private string? _adaptiveIconTheme;
    private float _adaptiveProgress = 1f;
    private const int WmNcHitTest = 0x84;
    private const int WmNcCalcSize = 0x83;
    private const int WmNcPaint = 0x85;
    private const int WmNcActivate = 0x86;
    private const int WmGetMinMaxInfo = 0x24;
    private const int HtCaption = 2;
    private const int HtClient = 1;
    private const int HtMaxButton = 9;
    private bool _applyingWindowPadding;
    private const int HtLeft = 10, HtRight = 11, HtTop = 12, HtTopLeft = 13, HtTopRight = 14, HtBottom = 15, HtBottomLeft = 16, HtBottomRight = 17;

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    private static void ApplyRoundedWindowCorners(Form window)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || !window.IsHandleCreated) return;
        try
        {
            // DWMWA_WINDOW_CORNER_PREFERENCE = 33; DWMWCP_ROUND = 2.
            var preference = 2;
            _ = DwmSetWindowAttribute(window.Handle, 33, ref preference, sizeof(int));
        }
        catch { /* Older Windows builds keep their native window shape. */ }
    }

    public MainForm()
    {
        Text = "PacketStauzer";
        Icon = LoadWindowIcon();
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(800, 520);
        Size = new Size(1280, 800);
        // The outer padding is the native resize band. Child controls stay inside it, so every
        // edge and corner reaches the form's own hit test instead of a WebView2 child window.
        Padding = new Padding(5);
        // Migrate the old 220–240 px default to the requested compact sidebar once.
        _sidebarPreferredWidth = Math.Clamp(_settings.SidebarWidth >= 190 ? 160 : _settings.SidebarWidth, SidebarMinWidth, 10000);
        if (_settings.SidebarWidth >= 190)
        {
            _settings.SidebarWidth = _sidebarPreferredWidth;
            try { _settings.Save(); } catch { }
        }
        KeyPreview = true;
        BuildChrome();
        _updateBanner.Controls.Add(_updateBannerText);
        _updateBanner.Controls.Add(_updateInstall);
        _updateInstall.Dock = DockStyle.Right;
        _updateInstall.Width = 118;
        _updateInstall.Click += async (_, _) => await InstallPendingUpdateAsync();
        _updateTimer.Tick += async (_, _) => await CheckForUpdatesAsync();
        Controls.Add(_content);
        Controls.Add(_updateBanner);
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
        _downloads.Click += (_, _) => ToggleDownloadsPopup();
        _checkUpdates.Click += async (_, _) => await CheckForUpdatesManuallyAsync();
        _sessionTimer.Tick += (_, _) => { _sessionTimer.Stop(); SaveSession(); };
        _downloadsPopupTimer.Tick += (_, _) => { if (_downloadsPopup.Visible) RefreshDownloadsPopup(); };
        _sidebarSlideTimer.Tick += (_, _) => AnimateToolSidebar();
        _pageChromeTimer.Tick += async (_, _) => await UpdatePageChromeAsync();
        _adaptiveAnimTimer.Tick += (_, _) => StepAdaptiveAnimation();
        _address.KeyDown += AddressKeyDown;
        KeyDown += MainFormKeyDown;
        _minimize.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _maximize.Click += (_, _) => ToggleMaximize();
        _closeWindow.Click += (_, _) => Close();
        Shown += async (_, _) => { GlassTheme.ApplyBackdrop(this); await RestoreSessionAsync(); await CheckForUpdatesAsync(); _updateTimer.Start(); _pageChromeTimer.Start(); await UpdatePageChromeAsync(); };
        FormClosing += (_, _) => SaveSession();
        FormClosed += (_, _) =>
        {
            _sessionTimer.Stop();
            _updateTimer.Stop();
            _downloadsPopupTimer.Stop();
            _sidebarSlideTimer.Stop();
            _pageChromeTimer.Stop();
            _adaptiveAnimTimer.Stop();
            foreach (var tab in _tabs) tab.View.Dispose();
            DownloadManager.Instance.Save();
            SearchBackend.Instance.Shutdown();
        };
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool DestroyIcon(IntPtr handle);

    private static Icon? LoadWindowIcon()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "app-logo.png");
        if (!File.Exists(path)) return null;
        try
        {
            using var source = new Bitmap(path);
            using var bitmap = new Bitmap(source, new Size(32, 32));
            var handle = bitmap.GetHicon();
            try { using var temporary = Icon.FromHandle(handle); return (Icon)temporary.Clone(); }
            finally { DestroyIcon(handle); }
        }
        catch { return null; }
    }

    private void BuildChrome()
    {
        foreach (var button in new[] { _minimize, _maximize, _closeWindow })
        {
            button.Size = new Size(46, 52);
            button.Margin = Padding.Empty;
        }
        _closeAll.Size = new Size(42, 52);
        _closeAll.Margin = Padding.Empty;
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
        _tabStrip.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            // Rectangular invisible header hitbox: the 16px row above a tab belongs to
            // that tab, not to window dragging. The visible close target stays below it.
            var headerTab = e.Y >= 0 && e.Y < TabTop
                ? _tabs.FirstOrDefault(tab => tab.Button.Visible && tab.Button.Width > 0 &&
                    e.X >= tab.Button.Left && e.X < tab.Button.Right)
                : null;
            if (headerTab is not null)
            {
                _headerHitTab = headerTab;
                _headerHitOrigin = e.Location;
                _headerHitDragging = false;
                _dragSingleTab = (ModifierKeys & Keys.Control) == Keys.Control;
                _tabStrip.Capture = true;
                StyleTab(headerTab, true);
                return;
            }
            BeginWindowDrag();
        };
        _tabStrip.MouseMove += (_, e) =>
        {
            if (_headerHitTab is not { } tab || !_tabStrip.Capture ||
                (Control.MouseButtons & MouseButtons.Left) == 0) return;
            if (!_headerHitDragging &&
                Math.Abs(e.X - _headerHitOrigin.X) + Math.Abs(e.Y - _headerHitOrigin.Y) >= 6)
            {
                _headerHitDragging = true;
                _dragTab = tab;
                StartTabDrag(tab);
            }
            if (_headerHitDragging) DragTabTo(tab);
        };
        _tabStrip.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || _headerHitTab is not { } tab) return;
            var dragged = _headerHitDragging;
            _headerHitTab = null;
            _headerHitDragging = false;
            _tabStrip.Capture = false;
            if (dragged) EndTabDrag(tab);
            else SelectTab(tab);
            _dragTab = null;
            _dragSingleTab = false;
        };
        _tabStrip.DoubleClick += (_, _) => ToggleMaximize();
        _tabStrip.Resize += (_, _) => ScheduleTabLayout();
        // Group outlines are painted by the strip itself around a whole group, never per tab.
        _tabStrip.Paint += (_, e) => DrawTabGroupFrames(e.Graphics);
        _appMark.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) BeginWindowDrag(); };
        _appMark.DoubleClick += (_, _) => ToggleMaximize();
        _topBar.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) BeginWindowDrag(); };
        _topBar.DoubleClick += (_, _) => ToggleMaximize();

        _nav.Width = 186;
        _nav.Controls.AddRange(new Control[] { _back, _forward, _home, _settingsButton });

        foreach (var button in new[] { _toolChatButton, _toolPasswordsButton, _toolDownloadsButton })
        {
            button.Size = new Size(42, 42);
            button.Margin = new Padding(0, 3, 0, 3);
            button.Font = new Font("Segoe UI", 16f);
            button.BackColor = _toolRail.BackColor;
            button.ForeColor = Color.FromArgb(230, 232, 242);
            if (button is GlassButton glassButton)
            {
                glassButton.IsFlat = true;
                glassButton.FillTop = _toolRail.BackColor;
                glassButton.FillBottom = _toolRail.BackColor;
                glassButton.BorderColor = Color.Transparent;
                glassButton.HoverTint = button.ForeColor;
            }
            GlassTheme.ApplyRoundedRegion(button, 12);
        }
        _toolRailButtons.Controls.AddRange(new Control[] { _toolChatButton, _toolPasswordsButton, _toolDownloadsButton });
        _toolRail.Controls.Add(_toolRailButtons);

        _sidebarCloseButton.Size = new Size(30, 30);
        _sidebarCloseButton.Dock = DockStyle.Right;
        _sidebarCloseButton.Click += (_, _) => HideSidebar();
        _sidebarHeader.Controls.Add(_sidebarTitleLabel);
        _sidebarHeader.Controls.Add(_sidebarCloseButton);

        _extensionsPanel = new BrowserExtensionsPanel(
            () => _active?.View.CoreWebView2 ?? _tabs.FirstOrDefault(item => item.View.CoreWebView2 is not null)?.View.CoreWebView2,
            _settings.Theme)
        {
            Dock = DockStyle.Fill,
            Visible = false
        };
        _sidebarContent.Controls.Add(_sidebarHome);
        _sidebarContent.Controls.Add(_assistantSidebarView);
        _sidebarContent.Controls.Add(_downloadsSidebarView);
        _sidebarContent.Controls.Add(_extensionsPanel);
        // The panel card clips its children; the content area repeats the bottom curve for HWND children.
        _sidebarContent.Resize += (_, _) =>
            UiGeometry.ApplyRoundedRegion(_sidebarContent, 0, 0, UiRadius.Panel - 1, UiRadius.Panel - 1);
        _assistantSidebarView.Resize += (_, _) =>
            UiGeometry.ApplyRoundedRegion(_assistantSidebarView, 0, 0, UiRadius.Panel - 1, UiRadius.Panel - 1);
        _downloadsSidebarView.Resize += (_, _) =>
            UiGeometry.ApplyRoundedRegion(_downloadsSidebarView, 0, 0, UiRadius.Panel - 1, UiRadius.Panel - 1);
        _extensionsPanel.Resize += (_, _) =>
            UiGeometry.ApplyRoundedRegion(_extensionsPanel, 0, 0, UiRadius.Panel - 1, UiRadius.Panel - 1);
        _rightSidebar.Controls.Add(_sidebarContent);
        _rightSidebar.Controls.Add(_sidebarGrip);
        _rightSidebar.Controls.Add(_sidebarHeader);
        _sidebarHost.Controls.Add(_rightSidebar);
        _content.Controls.Add(_browserHost);
        _content.Controls.Add(_sidebarHost);
        _content.Controls.Add(_toolRail);
        _content.Resize += (_, _) => LayoutToolSidebar();
        _sidebarGrip.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            _sidebarResizing = true;
            _sidebarResizeX = Cursor.Position.X;
            _sidebarGrip.Capture = true;
        };
        _sidebarGrip.MouseMove += (_, e) =>
        {
            if (!_sidebarResizing) return;
            var dx = Cursor.Position.X - _sidebarResizeX;
            _sidebarResizeX = Cursor.Position.X;
            _sidebarHost.Width = ClampSidebarWidth(_sidebarHost.Width + dx);
            _sidebarPreferredWidth = _sidebarHost.Width;
            _sidebarSlideTarget = _sidebarPreferredWidth;
        };
        _sidebarGrip.MouseUp += (_, _) =>
        {
            _sidebarResizing = false;
            _sidebarGrip.Capture = false;
            _settings.SidebarWidth = _sidebarPreferredWidth;
            try { _settings.Save(); } catch { }
        };
        _toolChatButton.Click += async (_, _) => await ShowAssistantSidebarAsync();
        _toolPasswordsButton.Click += (_, _) => ShowPasswordsSidebar();
        _toolDownloadsButton.Click += async (_, _) => await ShowDownloadsSidebarAsync();
        _toolExtensionsButton.Size = new Size(38, 34);
        _toolExtensionsButton.Margin = new Padding(0, 1, 0, 0);
        _toolExtensionsButton.Font = new Font("Segoe UI", 14f);
        _toolExtensionsButton.BackColor = _addressBar.BackColor;
        _toolExtensionsButton.ForeColor = Color.FromArgb(230, 232, 242);
        if (_toolExtensionsButton is GlassButton extensionsButton)
        {
            extensionsButton.IsFlat = true;
            extensionsButton.FillTop = _addressBar.BackColor;
            extensionsButton.FillBottom = _addressBar.BackColor;
            extensionsButton.BorderColor = Color.Transparent;
        }
        _toolExtensionsButton.Click += async (_, _) => await ShowExtensionsWindowAsync();
        _navRight.Controls.AddRange(new Control[] { _downloads, _checkUpdates, _toolExtensionsButton });
        BuildDownloadsPopup();

        _reload.Size = new Size(26, 26);
        if (_reload is GlassButton reloadButton) reloadButton.CornerRadius = 8;
        _reload.Margin = new Padding(0, 1, 2, 0);
        _reload.Dock = DockStyle.Right;
        _addressFrame.Controls.Add(_address);
        _addressFrame.Controls.Add(_reload);
        // Added last, so it docks first and keeps its own column left of the text.
        _addressFrame.Controls.Add(_security);

        _addressBar.Controls.Add(_addressFrame);
        _addressBar.Controls.Add(_nav);
        _addressBar.Controls.Add(_navRight);
        // Docked last, so it is the rightmost block. Nothing is placed inside it on purpose.
        _addressBar.Controls.Add(_toolbarReserve);

        _security.Click += (_, _) => ShowSecurityInfo();
        _securityTip.ShowAlways = true;

        _address.Enter += (_, _) => { _addressFrame.IsActive = true; _addressFrame.Invalidate(); };
        _address.Leave += (_, _) => { _addressFrame.IsActive = false; _addressFrame.Invalidate(); };

        foreach (var button in new[] { _back, _forward, _reload, _home, _closeAll, _downloads, _checkUpdates, _settingsButton })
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
            var packedPoint = m.LParam.ToInt32();
            var screenPoint = new Point(unchecked((short)(packedPoint & 0xFFFF)), unchecked((short)((packedPoint >> 16) & 0xFFFF)));
            base.WndProc(ref m);

            // Every tab and the whole caption row above it stay client area, in every window state.
            // Only the outer resize band, outside all child controls, becomes a native size border.
            var pointerOverTabArea = _tabs.Any(tab =>
            {
                if (tab.Button.IsDisposed) return false;
                var rect = tab.Button.RectangleToScreen(tab.Button.ClientRectangle);
                rect.Y -= TabTop;
                rect.Height += TabTop;
                return rect.Contains(screenPoint);
            });
            if (pointerOverTabArea)
            {
                m.Result = (IntPtr)HtClient;
                return;
            }

            var grip = ResizeBorder;
            if (grip > 0 && WindowState != FormWindowState.Maximized)
            {
                var p = PointToClient(screenPoint);
                var left = p.X <= grip;
                var right = p.X >= ClientSize.Width - grip;
                var top = p.Y <= grip;
                var bottom = p.Y >= ClientSize.Height - grip;
                if (left && top) m.Result = (IntPtr)HtTopLeft;
                else if (right && top) m.Result = (IntPtr)HtTopRight;
                else if (left && bottom) m.Result = (IntPtr)HtBottomLeft;
                else if (right && bottom) m.Result = (IntPtr)HtBottomRight;
                else if (left) m.Result = (IntPtr)HtLeft;
                else if (right) m.Result = (IntPtr)HtRight;
                else if (top) m.Result = (IntPtr)HtTop;
                else if (bottom) m.Result = (IntPtr)HtBottom;
            }
            return;
        }
        base.WndProc(ref m);
    }

    /// <summary>Outer band that hits the form itself for native edge and corner resizing.</summary>
    private int ResizeBorder =>
        WindowState == FormWindowState.Maximized ? 0 : Math.Max(5, (int)Math.Round(5 * DeviceDpi / 96.0));

    /// <summary>The border exists in the normal state only; a maximized window fills the work area.</summary>
    private void ApplyWindowPadding()
    {
        if (_applyingWindowPadding || IsDisposed) return;
        var border = ResizeBorder;
        if (Padding.All == border) return;
        _applyingWindowPadding = true;
        try
        {
            SuspendLayout();
            Padding = new Padding(border);
            ResumeLayout(true);
        }
        finally { _applyingWindowPadding = false; }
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

    private void ResetHeaderDragState()
    {
        _headerHitTab = null;
        _headerHitDragging = false;
        if (!_tabStrip.IsDisposed) _tabStrip.Capture = false;
        if (_draggingTab || _draggedTabs.Count > 0)
        {
            foreach (var member in _draggedTabs)
            {
                if (member.Button.IsDisposed) continue;
                member.Button.Lifted = false;
                member.Button.Detached = false;
                member.Button.FollowSpeed = .28f;
                member.Button.TargetTop = TabTop;
            }
            _dragTab = null;
            _draggingTab = false;
            _tabDetached = false;
            _dragSlots = Array.Empty<int>();
            _dragSlotCounts = Array.Empty<int>();
            _draggedTabs.Clear();
            _draggedOffsets.Clear();
            _dragSingleTab = false;
            UpdateTabTargets();
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_lastObservedWindowState != WindowState)
        {
            _lastObservedWindowState = WindowState;
            ResetHeaderDragState();
        }
        SyncWindowChrome();
        ApplyWindowPadding();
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

    private async Task CreateTabAsync(string? address = null, bool downloads = false, string? tabId = null, bool history = false)
    {
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = GlassTheme.Get(_settings.Theme).Page, Visible = false };
        // Every page surface has the same rounded boundary as the shell stage.
        view.Resize += (_, _) => UiGeometry.ApplyRoundedRegion(view, UiRadius.Shell - 1);
        var tabButton = new BrowserTabButton { Text = "🌐", Width = 176, Height = TabHeight, BackColor = _topBar.BackColor, ForeColor = Color.FromArgb(205, 207, 216), Font = new Font("Segoe UI", 9.5f), TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(3, 0, 3, 0), Cursor = Cursors.Hand, Tag = null };
        tabButton.CloseIcon = IconAssets.Get("tab-close", _settings.Theme, 16);
        tabButton.FlatAppearance.BorderSize = 0;
        tabButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(43, 46, 55);
        // Custom painting provides anti-aliased corners; native Region clipping caused dark drag artefacts.
        var tab = new BrowserTab { Id = string.IsNullOrWhiteSpace(tabId) ? Guid.NewGuid().ToString("N") : tabId, View = view, Button = tabButton, Title = downloads ? "Загрузки" : history ? "История" : "Новая вкладка", IsHistory = history };
        SetLogoFavicon(tab);
        var savedGroup = _workspaceStore.Load().Tabs.FirstOrDefault(entry => entry.Id == tab.Id)?.Group;
        if (!string.IsNullOrWhiteSpace(savedGroup)) tab.Group = savedGroup;
        tabButton.Tag = tab;
        var closePressed = false;
        tabButton.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Middle) { CloseTab(tab); return; }
            if (e.Button != MouseButtons.Left) return;
            _dragSingleTab = (ModifierKeys & Keys.Control) == Keys.Control;
            if (tabButton.Width >= 68 && e.X >= tabButton.Width - 30 && e.Y >= 0 && e.Y < tabButton.Height)
            {
                closePressed = true;
                tabButton.Capture = true;
                StyleTab(tab, true);
                return;
            }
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
            if (closePressed) return;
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
            if (e.Button == MouseButtons.Middle) { CloseTab(tab); return; }
            if (e.Button != MouseButtons.Left) return;
            if (closePressed)
            {
                closePressed = false;
                tabButton.Capture = false;
                if (e.X >= tabButton.Width - 30 && e.Y >= 0 && e.Y < tabButton.Height) CloseTab(tab);
                else SelectTab(tab);
                return;
            }
            if (_resizeTab == tab) { _resizeTab = null; ScheduleSessionSave(); return; }
            var wasDragging = _draggingTab && _dragTab == tab;
            _dragTab = null;
            _draggingTab = false;
            if (wasDragging) { EndTabDrag(tab); return; }
            _dragSingleTab = false;
            SelectTab(tab);
        };
        tabButton.MouseEnter += (_, _) => StyleTab(tab, true);
        tabButton.MouseLeave += (_, _) =>
        {
            if (_dragTab is null && _resizeTab is null) tabButton.Cursor = Cursors.Hand;
            StyleTab(tab, false);
        };
        _tabs.Add(tab);
        tabButton.BackColor = _tabStrip.BackColor;
        _tabStrip.Controls.Add(tabButton);
        _browserHost.Controls.Add(view);
        if (view.Width > 1 && view.Height > 1) UiGeometry.ApplyRoundedRegion(view, UiRadius.Shell - 1);
        ReorderTabsByGroup();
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
            await _webViewInitializationGate.WaitAsync();
            CoreWebView2 core;
            try
            {
                var environment = await GetEnvironmentAsync(_settings);
                if (view.IsDisposed) return;
                await view.EnsureCoreWebView2Async(environment);
                core = view.CoreWebView2;
            }
            finally
            {
                _webViewInitializationGate.Release();
            }
            if (view.IsDisposed) return;
            DownloadManager.Instance.Attach(core);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(PasswordAssistant.DocumentScript);
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = true;
            core.NavigationStarting += (_, e) =>
            {
                var isInternalPage = e.Uri.Equals("about:blank", StringComparison.OrdinalIgnoreCase) || e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase);
                if (!isInternalPage)
                {
                    tab.IsDownloads = false;
                    tab.IsHistory = false;
                    tab.WorkspaceLoaded = false;
                    tab.WorkspacePreview = null;
                    tab.FaviconDataUrl = null;
                    tab.FaviconRequestVersion++;
                    tab.PasswordPromptKeys.Clear();
                    var previousIcon = tab.Button.Image;
                    tab.Button.Image = null;
                    previousIcon?.Dispose();
                }
                tab.IsWorkspace = isInternalPage && tab.IsWorkspace;
                tab.IsHistory = isInternalPage && tab.IsHistory;
                tab.IsStartPage = isInternalPage && !tab.IsDownloads && !tab.IsWorkspace && !tab.IsHistory;
                tab.Url = isInternalPage ? string.Empty : e.Uri;
                if (!isInternalPage) RecordHistoryForTab(tab, e.Uri);
                tab.CertificateHost = null;
                tab.CertificateUrl = null;
                tab.SecurityNote = string.Empty;
                UpdateSecurityForUrl(tab, isInternalPage ? string.Empty : e.Uri);
                if (_active == tab) SetAddress(tab.Url);
                ScheduleSessionSave();
            };
            // The engine reports a failed certificate check here. Nothing is bypassed by default.
            core.ServerCertificateErrorDetected += (_, e) => OnCertificateError(tab, e);
            core.NewWindowRequested += (_, e) => OnNewWindowRequested(e);
            core.WebMessageReceived += (_, e) => OnWebMessageReceived(tab, core, e);
            core.SourceChanged += (_, _) =>
            {
                tab.Url = tab.IsStartPage || tab.IsDownloads || tab.IsWorkspace ? string.Empty : core.Source;
                RecordHistoryForTab(tab, tab.Url);
                if (_active == tab) SetAddress(tab.Url);
                ScheduleSessionSave();
            };
            core.DocumentTitleChanged += (_, _) =>
            {
                tab.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? "Новая вкладка" : core.DocumentTitle;
                UpdateTabLabel(tab);
                RecordHistoryForTab(tab, core.Source);
            };
            core.FaviconChanged += (_, _) => _ = LoadTabFaviconAsync(tab, core);
            core.NavigationCompleted += (_, e) => OnNavigationCompleted(tab, e);
            // Adaptive chrome also follows early DOM readiness and single-page history changes.
            core.DOMContentLoaded += (_, _) => { if (_active == tab) _ = UpdatePageChromeAsync(); };
            core.HistoryChanged += (_, _) =>
            {
                if (!tab.IsStartPage && !tab.IsDownloads && !tab.IsWorkspace && !tab.IsHistory)
                    RecordHistoryForTab(tab, core.Source);
                if (_active == tab) _ = UpdatePageChromeAsync();
            };
            if (downloads)
            {
                tab.IsDownloads = true;
                tab.IsStartPage = false;
                tab.Url = string.Empty;
                var kind = GlassTheme.IsDark(_settings.Theme) ? ThemeKind.Dark : ThemeKind.Light;
                core.NavigateToString(DownloadsPage.Html(ThemePalette.FromPalette(GlassTheme.Get(_settings.Theme), kind)));
            }
            else if (history)
                ShowHistoryPage(tab, core);
            else if (string.IsNullOrWhiteSpace(address))
                ShowStartPage(tab, core);
            else
            {
                var initial = address!.Trim();
                var target = ResolveAddress(initial);
                if (!initial.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !initial.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                    target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    tab.FallbackHttpsUrl = target;
                    tab.FallbackHttpUrl = "http://" + initial;
                }
                core.Navigate(target);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось запустить WebView2. Установите Microsoft Edge WebView2 Runtime.\n\n" + ex.Message, "Ошибка запуска", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        ScheduleSessionSave();
    }

    private static void SetLogoFavicon(BrowserTab tab)
    {
        try
        {
            var logo = IconAssets.GetLogo();
            if (logo is null) return;
            var image = new Bitmap(logo, new Size(16, 16));
            var previous = tab.Button.Image;
            tab.Button.Image = image;
            previous?.Dispose();
            using var stream = new MemoryStream();
            logo.Save(stream, ImageFormat.Png);
            tab.FaviconDataUrl = "data:image/png;base64," + Convert.ToBase64String(stream.ToArray());
        }
        catch { }
    }

    private async Task LoadTabFaviconAsync(BrowserTab tab, CoreWebView2 core)
    {
        if (tab.View.IsDisposed || tab.Button.IsDisposed || tab.IsStartPage ||
            tab.IsWorkspace || tab.IsDownloads || tab.IsHistory) return;
        var requestVersion = Interlocked.Increment(ref tab.FaviconRequestVersion);
        try
        {
            using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (stream is null) return;
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            if (buffer.Length == 0 || buffer.Length > 512 * 1024 ||
                requestVersion != Volatile.Read(ref tab.FaviconRequestVersion) ||
                tab.Button.IsDisposed || tab.View.IsDisposed || tab.View.CoreWebView2 != core) return;
            var bytes = buffer.ToArray();
            using var imageStream = new MemoryStream(bytes);
            using var source = new Bitmap(imageStream);
            var image = new Bitmap(source, new Size(16, 16));
            var previous = tab.Button.Image;
            tab.Button.Image = image;
            previous?.Dispose();
            tab.FaviconDataUrl = "data:image/png;base64," + Convert.ToBase64String(bytes);
            UpdateTabLabel(tab);
        }
        catch { }
    }

    private void ShowStartPage(BrowserTab tab, CoreWebView2 core)
    {
        // Leaving the workspace always clears its loaded flag: the next entry must build a fresh document.
        tab.WorkspaceLoaded = false;
        tab.IsWorkspace = false;
        tab.IsDownloads = false;
        tab.IsHistory = false;
        tab.IsStartPage = true;
        SetLogoFavicon(tab);
        if (_active == tab) UpdateViewVisibility(tab);
        core.NavigateToString(BuildStartPageHtml());
        if (_active == tab) FocusActiveViewSoon(tab);
    }

    /// <summary>Moves keyboard focus into the active page after it is shown, so the arrow router works at once.</summary>
    private void FocusActiveViewSoon(BrowserTab tab)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(new Action(() =>
        {
            if (IsDisposed || tab.View.IsDisposed || _active != tab) return;
            try { tab.View.Focus(); } catch { /* focus is best effort */ }
        }));
    }

    /// <summary>Only the active tab is visible, except in the workspace where every page stays
    /// visible so WebView2 can capture live previews.</summary>
    private void UpdateViewVisibility(BrowserTab tab)
    {
        var workspace = tab.IsWorkspace;
        foreach (var item in _tabs)
            item.View.Visible = workspace || item == tab;
        if (workspace) tab.View.BringToFront();
        else tab.View.BringToFrontIfVisible();
    }

    private void ShowHistoryPage(BrowserTab tab, CoreWebView2 core)
    {
        tab.IsHistory = true;
        tab.IsWorkspace = false;
        tab.WorkspaceLoaded = false;
        tab.IsStartPage = false;
        tab.IsDownloads = false;
        tab.Url = string.Empty;
        tab.Title = "История";
        core.NavigateToString(HistoryPage.Build(_settings.Theme, _historyStore.Snapshot()));
        UpdateTabLabel(tab);
        if (_active == tab) SetAddress(string.Empty);
        ScheduleSessionSave();
    }

    private void OpenHistory()
    {
        var existing = _tabs.FirstOrDefault(item => item.IsHistory);
        if (existing is not null) { SelectTab(existing); if (existing.View.CoreWebView2 is { } existingCore) ShowHistoryPage(existing, existingCore); return; }
        _ = CreateTabAsync(null, false, null, true);
    }

    private List<WorkspaceTabView> CollectWorkspaceTabs(BrowserTab workspaceTab)
    {
        var saved = _workspaceStore.Load();
        return _tabs
            .Where(item => item != workspaceTab && !item.IsWorkspace && !item.View.IsDisposed)
            .Select((item, index) =>
            {
                var layout = saved.Tabs.FirstOrDefault(entry => entry.Id == item.Id);
                return new WorkspaceTabView
                {
                    Id = item.Id,
                    Title = string.IsNullOrWhiteSpace(item.Title) ? "Новая вкладка" : item.Title,
                    Url = item.Url,
                    X = layout?.X ?? 34 + (index % 4) * 276,
                    Y = layout?.Y ?? 34 + (index / 4) * 244,
                    Width = Math.Max(220, layout?.Width ?? 250),
                    Height = Math.Max(190, layout?.Height ?? 220),
                    Group = layout?.Group ?? item.Group,
                    Preview = item.WorkspacePreview,
                    Icon = item.FaviconDataUrl,
                    Active = item == _active
                };
            }).ToList();
    }

    private void ShowWorkspacePage(BrowserTab tab, CoreWebView2 core)
    {
        _lastNonWorkspaceTabId = _tabs.LastOrDefault(item => item != tab && !item.IsWorkspace)?.Id ?? _lastNonWorkspaceTabId;
        tab.IsWorkspace = true;
        tab.IsStartPage = false;
        tab.IsDownloads = false;
        tab.IsHistory = false;
        tab.Url = string.Empty;
        SetLogoFavicon(tab);
        tab.Title = "Первичный бульон";
        var theme = GlassTheme.IsDark(_settings.Theme) ? "dark" : "light";
        var workspaceTabs = CollectWorkspaceTabs(tab);
        if (_active == tab) UpdateViewVisibility(tab);
        if (tab.WorkspaceLoaded)
        {
            var payload = JsonSerializer.Serialize(workspaceTabs, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            _ = core.ExecuteScriptAsync("window.updateTabs && window.updateTabs(" + payload + ")");
            _ = CaptureWorkspacePreviewsAsync(tab, core, workspaceTabs);
        }
        else
        {
            // Previews are refreshed after load. The document string itself stays small, far below
            // the 2 MB NavigateToString limit even with many open tabs and large screenshots.
            var initial = workspaceTabs.Select(item => new WorkspaceTabView
            {
                Id = item.Id, Title = item.Title, Url = item.Url, X = item.X, Y = item.Y,
                Width = item.Width, Height = item.Height, Group = item.Group, Active = item.Active,
                Preview = null, Icon = item.Icon
            }).ToList();
            tab.WorkspaceLoaded = false;
            try
            {
                core.NavigateToString(WorkspacePage.Build(theme, initial));
            }
            catch (ArgumentException)
            {
                // A very large favicon set must never block the workspace either.
                foreach (var item in initial) item.Icon = null;
                core.NavigateToString(WorkspacePage.Build(theme, initial));
            }
            if (_active == tab) FocusActiveViewSoon(tab);
        }
        UpdateTabLabel(tab);
        if (_active == tab) SetAddress(string.Empty);
        ScheduleSessionSave();
    }

    private async Task CaptureWorkspacePreviewsAsync(BrowserTab workspaceTab, CoreWebView2 workspaceCore, IReadOnlyList<WorkspaceTabView> workspaceTabs)
    {
        if (workspaceTab.WorkspacePreviewCaptureRunning) return;
        workspaceTab.WorkspacePreviewCaptureRunning = true;
        try
        {
            using var limit = new SemaphoreSlim(3, 3);
            var captures = workspaceTabs.Select(async item =>
            {
                var sourceTab = _tabs.FirstOrDefault(candidate => candidate.Id == item.Id && candidate != workspaceTab);
                if (sourceTab?.View.CoreWebView2 is not { } sourceCore || sourceTab.View.IsDisposed ||
                    !string.IsNullOrEmpty(sourceTab.WorkspacePreview)) return;
            // Refresh on every return to the workspace: one bounded attempt per source tab, no loops.
            await limit.WaitAsync();
            try
            {
                using var stream = new MemoryStream();
                for (var attempt = 0; attempt < 2 && stream.Length == 0; attempt++)
                {
                    if (attempt > 0) await Task.Delay(120);
                    stream.SetLength(0);
                    await sourceCore.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
                }
                if (stream.Length == 0 || workspaceTab.View.IsDisposed || workspaceCore != workspaceTab.View.CoreWebView2) return;
                var preview = CompressPreview(stream);
                if (preview is null) return;
                sourceTab.WorkspacePreview = preview;
                var idJson = JsonSerializer.Serialize(item.Id);
                var previewJson = JsonSerializer.Serialize(preview);
                await workspaceCore.ExecuteScriptAsync($"window.setPreview({idJson},{previewJson})");
            }
            catch { /* Navigation and protected surfaces keep their live title fallback. */ }
            finally { limit.Release(); }
            });
            await Task.WhenAll(captures);
        }
        finally
        {
            workspaceTab.WorkspacePreviewCaptureRunning = false;
        }
    }

    /// <summary>Small JPEG previews keep the message to the workspace fast and small.</summary>
    private static string? CompressPreview(MemoryStream source)
    {
        try
        {
            source.Position = 0;
            using var original = new Bitmap(source);
            var width = Math.Min(420, Math.Max(1, original.Width));
            var height = Math.Max(1, (int)Math.Round(original.Height * (width / (double)original.Width)));
            using var small = new Bitmap(width, height);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(original, 0, 0, width, height);
            }
            using var output = new MemoryStream();
            var codec = ImageCodecInfo.GetImageEncoders().FirstOrDefault(item => item.FormatID == ImageFormat.Jpeg.Guid);
            if (codec is not null)
            {
                using var parameters = new EncoderParameters(1);
                parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 62L);
                small.Save(output, codec, parameters);
            }
            else small.Save(output, ImageFormat.Jpeg);
            return "data:image/jpeg;base64," + Convert.ToBase64String(output.ToArray());
        }
        catch { return null; }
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
            image = ResolveQuickLinkImage(link.Image),
            imagePath = link.Image
        }));
        var recent = _historyStore.Snapshot()
            .Where(item => !item.Title.StartsWith("Поиск: ", StringComparison.OrdinalIgnoreCase) &&
                Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) && (uri.Scheme == "http" || uri.Scheme == "https"))
            .GroupBy(item => new Uri(item.Url).Host, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(item => item.VisitedAtUtc).First())
            .Take(8)
            .Select(item => new { title = string.IsNullOrWhiteSpace(item.Title) ? new Uri(item.Url).Host : item.Title, url = item.Url });
        var suggestions = JsonSerializer.Serialize(new
        {
            recent,
            popular = DefaultQuickLinks.Select(item => new { title = item.Title, url = item.Url })
        });
        return StartPageHtml
            .Replace("__THEME__", theme)
            .Replace("__BRAND_MARK__", logoMarkup)
            .Replace("__QUICKLINKS__", tiles)
            .Replace("__SUGGESTIONS__", suggestions)
            .Replace("</script>\n</body>", "</script>\n" + InternalNavigation.Script + "\n</body>");
    }

    private sealed record QuickLink(string Title, string Url, string Initial, string? Image = null);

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
        var result = new List<QuickLink>();
        var loadedSettings = false;
        try
        {
            if (File.Exists(QuickLinksPath))
            {
                var json = File.ReadAllText(QuickLinksPath);
                try
                {
                    var entries = JsonSerializer.Deserialize<List<QuickLink>>(json);
                    if (entries is not null)
                    {
                        loadedSettings = true;
                        result.AddRange(entries.Where(item =>
                            !string.IsNullOrWhiteSpace(item.Title) && Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) &&
                            uri.Scheme is "http" or "https"));
                    }
                }
                catch
                {
                    var legacy = JsonSerializer.Deserialize<List<string>>(json);
                    if (legacy is not null)
                    {
                        loadedSettings = true;
                        result.AddRange(legacy.Where(url => !string.IsNullOrWhiteSpace(url)).Select(MakeQuickLink));
                    }
                }
            }
        }
        catch { /* Corrupt settings fall back to built-in shortcuts. */ }

        if (!loadedSettings)
            foreach (var (title, url) in DefaultQuickLinks)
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
            var entries = JsonSerializer.Deserialize<List<QuickLink>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (entries is not null)
            {
                var normalized = entries
                    .Where(item => !string.IsNullOrWhiteSpace(item.Title) &&
                        Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) && (uri.Scheme == "http" || uri.Scheme == "https"))
                    .Take(40)
                    .Select(item =>
                    {
                        var uri = new Uri(item.Url);
                        var image = item.Image;
                        if (!string.IsNullOrWhiteSpace(image) && !image.StartsWith("local:", StringComparison.OrdinalIgnoreCase) &&
                            (!Uri.TryCreate(image, UriKind.Absolute, out var imageUri) || (imageUri.Scheme != "http" && imageUri.Scheme != "https")))
                            image = null;
                        if (image?.StartsWith("local:", StringComparison.OrdinalIgnoreCase) == true &&
                            Path.GetFileName(image[6..]) != image[6..])
                            image = null;
                        return new QuickLink(item.Title.Trim(), uri.AbsoluteUri,
                            item.Title.Trim()[..1].ToUpperInvariant(), image);
                    })
                    .ToList();
                WriteQuickLinks(normalized);
                return;
            }
        }
        catch { }

        try
        {
            var urls = JsonSerializer.Deserialize<List<string>>(json);
            if (urls is null) return;
            var existing = LoadQuickLinks();
            var ordered = urls
                .Where(url => !string.IsNullOrWhiteSpace(url))
                .Select(url => existing.FirstOrDefault(item =>
                    item.Url.Equals(url, StringComparison.OrdinalIgnoreCase)) ?? MakeQuickLink(url))
                .Where(item => !string.IsNullOrWhiteSpace(item.Url))
                .ToList();
            WriteQuickLinks(ordered);
        }
        catch { }
    }

    private static void WriteQuickLinks(List<QuickLink> entries)
    {
        Directory.CreateDirectory(BrowserSettings.Folder);
        var path = QuickLinksPath;
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }

    private static string? ResolveQuickLinkImage(string? image)
    {
        if (string.IsNullOrWhiteSpace(image)) return null;
        if (!image.StartsWith("local:", StringComparison.OrdinalIgnoreCase)) return image;
        var fileName = Path.GetFileName(image[6..]);
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var path = Path.Combine(BrowserSettings.Folder, "quicklinks-images", fileName);
        if (!File.Exists(path)) return null;
        try
        {
            var mime = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                _ => "image/png"
            };
            return $"data:{mime};base64,{Convert.ToBase64String(File.ReadAllBytes(path))}";
        }
        catch { return null; }
    }

    private static string QuickLinkImageDataUri(string path)
    {
        var mime = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            _ => "image/png"
        };
        return $"data:{mime};base64,{Convert.ToBase64String(File.ReadAllBytes(path))}";
    }

    private void PickQuickLinkImage(CoreWebView2 core)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Выберите изображение для плитки",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp|Все файлы|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 8 * 1024 * 1024)
                throw new InvalidDataException("Изображение должно быть меньше 8 МБ.");
            var folder = Path.Combine(BrowserSettings.Folder, "quicklinks-images");
            Directory.CreateDirectory(folder);
            var extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".bmp"))
                throw new InvalidDataException("Выберите PNG, JPEG, WebP, GIF или BMP.");
            var fileName = Guid.NewGuid().ToString("N") + extension;
            var path = Path.Combine(folder, fileName);
            File.Copy(dialog.FileName, path, false);
            core.PostWebMessageAsJson(JsonSerializer.Serialize(new
            {
                type = "quicklinks-image",
                path = "local:" + fileName,
                dataUri = QuickLinkImageDataUri(path)
            }));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось добавить изображение: " + ex.Message,
                "Быстрый доступ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
html,body{height:100%;margin:0;font-family:"Segoe UI",Arial,sans-serif;overflow:hidden;touch-action:pan-y;-webkit-user-select:none;user-select:none}
/* Fixed rows and no viewport units: the page keeps its place when a tab is shown again. */
body{--glow-strength:.62;--wake-strength:.5;display:grid;grid-template-rows:minmax(16px,1fr) auto minmax(52px,1.35fr);justify-items:center;align-items:center;position:relative;overflow:hidden}
body[data-theme="dark"]{--text:#f4f3fb;--muted:#a3a6b8;--glass:rgba(38,42,57,.52);--glass2:rgba(52,56,74,.64);--stroke:rgba(255,255,255,.13);--field:rgba(17,20,30,.44);--accent:#b4a0ff;--shadow:rgba(0,0,0,.34);--glow-a:rgba(158,126,255,.66);--glow-b:rgba(94,146,255,.5);--glow-c:rgba(230,148,255,.34);--ripple:rgba(196,176,255,.62);--ripple-2:rgba(150,204,255,.5);--orb-a:rgba(140,124,219,.30);--orb-b:rgba(106,166,201,.24);--orb-c:rgba(184,160,237,.20);background:radial-gradient(ellipse at 50% 40%,#28273c 0,#191d2a 45%,#11141d 100%);color:var(--text)}
body[data-theme="light"]{--glow-strength:.8;--wake-strength:.62;--text:#252b3a;--muted:#747e91;--glass:rgba(255,255,255,.66);--glass2:rgba(255,255,255,.82);--stroke:rgba(255,255,255,.85);--field:rgba(255,255,255,.74);--accent:#6974c7;--shadow:rgba(56,67,100,.14);--glow-a:rgba(120,146,232,.5);--glow-b:rgba(126,206,236,.42);--glow-c:rgba(190,158,250,.4);--ripple:rgba(104,128,214,.4);--ripple-2:rgba(120,196,226,.42);--orb-a:rgba(150,166,236,.26);--orb-b:rgba(150,214,238,.24);--orb-c:rgba(200,178,250,.22);background:radial-gradient(ellipse at 50% 38%,#fff 0,#f3f5fa 48%,#e9eef7 100%);color:var(--text)}

/* Layer 0-2 is the moving background. Layer 3 is the interface, which stays clean and readable. */
.ambient{position:fixed;inset:0;pointer-events:none;overflow:hidden;z-index:0}
.orb{position:absolute;width:46vw;height:46vw;min-width:320px;min-height:320px;border-radius:50%;filter:blur(72px);will-change:transform}
.orb.a{left:-4%;top:-8%;background:radial-gradient(circle,var(--orb-a),transparent 70%)}
.orb.b{right:-2%;bottom:-10%;background:radial-gradient(circle,var(--orb-b),transparent 70%)}
.orb.c{width:26vw;height:26vw;left:38%;bottom:-2%;background:radial-gradient(circle,var(--orb-c),transparent 72%)}
/* One canvas paints the whole liquid field: wave layers, the pointer trail and the body.
   It is a background only, and it never takes a pointer event. */
.fluid{position:fixed;inset:0;display:block;width:100%;height:100%;pointer-events:none;z-index:1}

main{position:relative;z-index:3;grid-row:2;grid-column:1;width:min(780px,90vw);text-align:center;padding:20px 20px 26px}
.brand{display:flex;align-items:center;justify-content:center;gap:12px;margin-bottom:26px}
.mark{width:42px;height:42px;object-fit:contain;padding:4px;border-radius:14px;background:var(--glass2);border:1px solid var(--stroke);box-shadow:0 10px 32px var(--shadow)}.mark-fallback{display:grid;place-items:center;font-size:23px;font-weight:700;color:var(--accent)}
.brand-name{font-size:13px;letter-spacing:.22em;text-transform:uppercase;font-weight:650;color:var(--muted)}
h1{font-size:clamp(30px,4vw,43px);font-weight:620;letter-spacing:-.045em;margin:0 0 12px}
.sub{font-size:14px;color:var(--muted);margin:0 0 30px}
.glass{background:var(--glass);border:1px solid var(--stroke);border-radius:26px;padding:12px;box-shadow:0 24px 80px var(--shadow),inset 0 1px 0 rgba(255,255,255,.22);backdrop-filter:blur(26px) saturate(145%);-webkit-backdrop-filter:blur(26px) saturate(145%)}
.search{height:60px;display:flex;align-items:center;gap:13px;background:var(--field);border:1px solid var(--stroke);border-radius:18px;padding:0 20px;}
.search:focus-within{border-color:var(--accent);box-shadow:0 0 0 4px color-mix(in srgb,var(--accent) 15%,transparent);transform:translateY(-1px)}
.search-icon{font-size:22px;color:var(--muted)}
input{width:100%;border:0;outline:0;background:transparent;color:var(--text);font:16px "Segoe UI",sans-serif;-webkit-user-select:text;user-select:text}
input::placeholder{color:var(--muted)}
.hint{font-size:12px;color:var(--muted);margin:16px 0 0}
.tiles{display:flex;flex-wrap:wrap;justify-content:center;gap:12px;margin:26px auto 0;max-width:680px;min-height:104px;align-content:flex-start}
 .workspace-launch-wrap{display:flex;justify-content:center;width:100%;margin:22px auto 0;position:relative;z-index:4}
 #workspace-launch{display:inline-flex;align-items:center;justify-content:center;gap:12px;min-width:220px;min-height:44px;padding:0 18px;border:1px solid var(--stroke);border-radius:15px;background:var(--glass2);color:var(--text);font:600 12px "Segoe UI",sans-serif;letter-spacing:.015em;cursor:pointer;box-shadow:0 10px 28px var(--shadow),inset 0 1px 0 rgba(255,255,255,.16);backdrop-filter:blur(20px) saturate(140%);-webkit-backdrop-filter:blur(20px) saturate(140%);transition:transform .18s ease,border-color .18s ease,background .18s ease,box-shadow .18s ease}
 #workspace-launch:hover{transform:translateY(-2px);border-color:var(--accent);background:var(--glass);box-shadow:0 15px 34px var(--shadow),inset 0 1px 0 rgba(255,255,255,.2)}
 #workspace-launch:active{transform:translateY(0)}
 #workspace-launch:focus-visible{outline:2px solid var(--accent);outline-offset:3px}
 .workspace-launch-icon{display:grid;place-items:center;width:23px;height:23px;border:1px solid color-mix(in srgb,var(--accent) 45%,var(--stroke));border-radius:7px;color:var(--accent);font-size:15px}
 .workspace-launch-arrow{margin-left:2px;color:var(--muted);font-size:15px}

.tile{width:96px;height:96px;border-radius:22px;background:var(--glass);border:1px solid var(--stroke);display:flex;flex-direction:column;align-items:center;justify-content:center;gap:9px;text-decoration:none;color:var(--text);font-size:12px;backdrop-filter:blur(20px) saturate(150%);-webkit-backdrop-filter:blur(20px) saturate(150%);box-shadow:inset 0 1px 0 rgba(255,255,255,.18),0 10px 26px var(--shadow);transition:transform .32s cubic-bezier(.22,1,.36,1),box-shadow .32s,border-color .25s,background .25s;will-change:transform;touch-action:none;user-select:none;cursor:grab;overflow:hidden}
.tile:hover{transform:translateY(-4px);border-color:var(--accent);box-shadow:inset 0 1px 0 rgba(255,255,255,.26),0 18px 38px var(--shadow)}
.tile .dot{width:34px;height:34px;border-radius:12px;display:grid;place-items:center;font-weight:650;font-size:15px;background:var(--glass2);border:1px solid var(--stroke);color:var(--accent);overflow:hidden}.tile .dot img{width:100%;height:100%;object-fit:cover;border-radius:inherit}
.tile .name{max-width:84px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.tile.dragging{cursor:grabbing;z-index:5;transform:scale(1.07);background:var(--glass2);border-color:var(--accent);box-shadow:inset 0 1px 0 rgba(255,255,255,.3),0 26px 56px var(--shadow)}
main{animation:hub-enter .14s ease-out both}
#hub-edit{animation:hub-enter .14s ease-out both}
@keyframes hub-enter{from{opacity:.6;transform:translateY(6px)}to{opacity:1;transform:translateY(0)}}
.tile-edit{position:absolute;right:7px;top:7px;width:27px;height:27px;padding:0;display:none;align-items:center;justify-content:center;border:1px solid var(--stroke);border-radius:9px;background:var(--glass2);color:var(--text);cursor:pointer;font:14px Segoe UI;z-index:3;transition:background .15s,border-color .15s}
.tile-delete{position:absolute;left:7px;top:7px;width:27px;height:27px;padding:0;display:none;align-items:center;justify-content:center;border:1px solid color-mix(in srgb,#ff7f8b 45%,var(--stroke));border-radius:9px;background:var(--glass2);color:#ff8792;cursor:pointer;font:16px Segoe UI;z-index:3;transition:background .15s,border-color .15s}
.tile-edit:hover{border-color:var(--accent);background:var(--glass)}.tile-delete:hover{border-color:#ff8792;background:color-mix(in srgb,#ff7f8b 18%,var(--glass2))}
body.edit-mode .tile-edit,body.edit-mode .tile-delete{display:flex}
body.edit-mode .tile{border-color:color-mix(in srgb,var(--accent) 60%,var(--stroke));cursor:pointer}
.tile-add{width:96px;height:96px;border:1px dashed color-mix(in srgb,var(--accent) 65%,var(--stroke));border-radius:22px;background:color-mix(in srgb,var(--accent) 9%,var(--glass));color:var(--accent);font:32px Segoe UI;cursor:pointer;display:grid;place-items:center;transition:.2s}
.tile-add:hover{background:color-mix(in srgb,var(--accent) 16%,var(--glass));transform:translateY(-3px)}
#hub-edit{position:fixed;top:16px;right:18px;z-index:8;width:42px;height:42px;padding:0;border:1px solid var(--stroke);border-radius:14px;background:var(--glass2);color:var(--text);font:18px Segoe UI;cursor:pointer;backdrop-filter:blur(18px);box-shadow:0 8px 24px var(--shadow);display:grid;place-items:center}
#hub-edit:hover{border-color:var(--accent);transform:translateY(-1px)}
.tile-overlay[hidden]{display:none}
.tile-overlay{position:fixed;inset:0;z-index:30;display:grid;place-items:center;padding:18px;background:rgba(8,10,16,.55);backdrop-filter:blur(12px)}
.tile-dialog{width:min(520px,94vw);max-height:min(760px,92vh);overflow:auto;border:1px solid var(--stroke);border-radius:22px;padding:22px;background:var(--glass2);color:var(--text);box-shadow:0 28px 90px var(--shadow);text-align:left}
.tile-dialog h2{margin:0 0 5px;font-size:19px}.tile-dialog .dialog-sub{margin:0 0 18px;color:var(--muted);font-size:12px}
.tile-field{display:block;margin:12px 0 0;color:var(--muted);font-size:11px;font-weight:650}
.tile-field input{display:block;width:100%;height:40px;margin-top:6px;padding:0 12px;border:1px solid var(--stroke);border-radius:11px;background:var(--field);color:var(--text);font:13px Segoe UI;outline:none}
.tile-field input:focus{border-color:var(--accent);box-shadow:0 0 0 3px color-mix(in srgb,var(--accent) 15%,transparent)}
.tile-image-row{display:flex;align-items:center;gap:10px;margin-top:12px}
.tile-image-preview{width:42px;height:42px;border-radius:11px;border:1px solid var(--stroke);background:var(--glass);object-fit:cover;display:grid;place-items:center;color:var(--muted)}
.tile-image-row button,.tile-dialog .dialog-actions button,.suggestion-chip{border:1px solid var(--stroke);border-radius:10px;background:var(--glass);color:var(--text);padding:8px 11px;font:12px Segoe UI;cursor:pointer}
.tile-image-row button:hover,.tile-dialog .dialog-actions button:hover,.suggestion-chip:hover{border-color:var(--accent)}
.suggestion-group{margin-top:16px}.suggestion-title{font-size:10px;color:var(--muted);font-weight:700;letter-spacing:.08em;text-transform:uppercase;margin-bottom:7px}
.suggestion-list{display:flex;flex-wrap:wrap;gap:6px}.suggestion-chip{max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.dialog-actions{display:flex;gap:8px;justify-content:flex-end;margin-top:20px;flex-wrap:wrap}
.dialog-actions .primary{background:var(--accent);color:white;border-color:transparent}.dialog-actions .danger{color:#ff8792}
body.edit-mode .tiles{min-height:112px}
#tile-image-preview[hidden],#tile-image-empty[hidden],#tile-delete[hidden]{display:none!important}
@media(max-width:560px){body{grid-template-rows:minmax(8px,1fr) auto minmax(28px,1fr)}main{width:96vw;padding:12px}.glass{border-radius:21px}.tiles{gap:8px}.tile{width:80px;height:80px;border-radius:18px}}
@media(prefers-reduced-motion:reduce){.fluid{display:none}}
</style>
</head>
<body data-theme="__THEME__" data-ps-page="start">
<div class="ambient"><div class="orb a"></div><div class="orb b"></div><div class="orb c"></div></div>
<canvas class="fluid" id="fluid" aria-hidden="true"></canvas>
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
  <div class="workspace-launch-wrap"><button id="workspace-launch" type="button" aria-label="Открыть Первичный бульон"><span class="workspace-launch-icon">▦</span><span>Первичный бульон</span><span class="workspace-launch-arrow">↗</span></button></div>
 </main>
 <button id="hub-edit" type="button" title="Редактировать плитки" aria-label="Редактировать плитки">✎</button>
 <div class="tile-overlay" id="tile-overlay" hidden>
   <section class="tile-dialog" role="dialog" aria-modal="true" aria-labelledby="tile-dialog-title">
     <h2 id="tile-dialog-title">Новая плитка</h2>
     <p class="dialog-sub">Добавьте сайт вручную или выберите его из недавно открытых.</p>
     <form id="tile-form">
       <label class="tile-field">Название<input id="tile-title" maxlength="48" autocomplete="off" placeholder="Например, ChatGPT" required></label>
       <label class="tile-field">Адрес сайта<input id="tile-url" maxlength="2048" autocomplete="url" placeholder="https://example.com" required></label>
       <div class="tile-image-row">
         <img class="tile-image-preview" id="tile-image-preview" alt="" hidden>
         <div class="tile-image-preview" id="tile-image-empty">＋</div>
         <button type="button" id="tile-image-pick">Выбрать изображение из файлов</button>
         <button type="button" id="tile-image-clear">Убрать</button>
       </div>
       <div id="tile-suggestions"></div>
       <div class="dialog-actions">
         <button type="button" id="tile-delete" class="danger" hidden>Удалить</button>
         <button type="button" id="tile-cancel">Отмена</button>
         <button type="submit" class="primary">Сохранить плитку</button>
       </div>
     </form>
   </section>
 </div>
<script>
const links = __QUICKLINKS__;
const suggestions = __SUGGESTIONS__;
const grid = document.getElementById('tiles');
let drag = null, startX = 0, startY = 0, active = false, moved = false;
let editMode = false, editingIndex = -1, draftImagePath = '';
const tileOverlay = document.getElementById('tile-overlay');
const tileTitle = document.getElementById('tile-title');
const tileUrl = document.getElementById('tile-url');
const tileImagePreview = document.getElementById('tile-image-preview');
const tileImageEmpty = document.getElementById('tile-image-empty');
const tileSuggestions = document.getElementById('tile-suggestions');
const tileDelete = document.getElementById('tile-delete');

// --- Liquid background. One canvas paints three things that share one clock:
//     the soft body, the trace the pointer leaves, and the wave fronts that cross the page.
const canvas = document.getElementById('fluid');
const ctx = canvas.getContext('2d', { alpha: true });
const reduced = !!(window.matchMedia && matchMedia('(prefers-reduced-motion: reduce)').matches);
let W = 1, H = 1, dpr = 1;

function parseColor(value) {
  const m = /rgba?\(([^)]+)\)/.exec(value || '');
  if (!m) return null;
  const p = m[1].split(',').map(v => parseFloat(v));
  if (p.length < 3 || p.some(v => isNaN(v))) return null;
  return { r: p[0], g: p[1], b: p[2], a: p.length > 3 && !isNaN(p[3]) ? p[3] : 1 };
}
const pal = {
  glowA: { r: 158, g: 126, b: 255, a: 1 }, glowB: { r: 94, g: 146, b: 255, a: 1 },
  glowC: { r: 230, g: 148, b: 255, a: 1 }, waveA: { r: 196, g: 176, b: 255, a: 1 },
  waveB: { r: 150, g: 204, b: 255, a: 1 }, k: .7
};
function tint(color, alpha) {
  if (!color) return 'rgba(0,0,0,0)';
  const a = Math.max(0, Math.min(1, alpha * (color.a === undefined ? 1 : color.a)));
  return 'rgba(' + Math.round(color.r) + ',' + Math.round(color.g) + ',' + Math.round(color.b) + ',' + a.toFixed(3) + ')';
}
function readTheme() {
  const style = getComputedStyle(document.body);
  const grab = name => parseColor(style.getPropertyValue(name));
  pal.glowA = grab('--glow-a') || pal.glowA;
  pal.glowB = grab('--glow-b') || pal.glowB;
  pal.glowC = grab('--glow-c') || pal.glowC;
  pal.waveA = grab('--ripple') || pal.waveA;
  pal.waveB = grab('--ripple-2') || pal.waveB;
  // The theme colour sets the hue; the strength below sets the weight, so both themes read the same.
  ['glowA', 'glowB', 'glowC', 'waveA', 'waveB'].forEach(name => { pal[name].a = 1; });
  pal.k = parseFloat(style.getPropertyValue('--glow-strength')) || .7;
  paint();
  kick();
}

const pt = { x: innerWidth * .55, y: innerHeight * .4, inside: false };
const body = { x: pt.x, y: pt.y, vx: 0, vy: 0, speed: 0, angle: 0, stretch: 0, alpha: 0 };
const trace = [];
const waves = [];
const queue = [];
const seedA = Math.random() * 6.28, seedB = Math.random() * 6.28;
const MAX_WAVES = 10, MAX_TRACE = 12, TRACE_MS = 620;
let raf = 0, last = 0, lastSpawn = 0, lastMove = 0, energy = 0;

// Three fronts leave one touch: the first near, then wider and weaker ones.
const LAYERS = [
  { tier: 0, alpha: .78, speed: 400, delay: 0, spread: .60, sx: 1.20, sy: .84, color: 'waveA', second: 'glowB' },
  { tier: 1, alpha: .58, speed: 290, delay: 180, spread: .80, sx: .86, sy: 1.18, color: 'waveB', second: 'glowC' },
  { tier: 2, alpha: .44, speed: 210, delay: 380, spread: 1.02, sx: 1.10, sy: .92, color: 'glowC', second: 'waveA' }
];

function resize() {
  dpr = Math.min((navigator.hardwareConcurrency || 8) <= 4 ? 1.1 : 1.4, window.devicePixelRatio || 1);
  W = Math.max(1, innerWidth); H = Math.max(1, innerHeight);
  canvas.width = Math.round(W * dpr);
  canvas.height = Math.round(H * dpr);
  canvas.style.width = W + 'px';
  canvas.style.height = H + 'px';
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  paint();
  kick();
}
readTheme();
new MutationObserver(readTheme).observe(document.body, { attributes: true, attributeFilter: ['data-theme'] });
resize();

// An organic contour: a few slow sine terms, never a perfect ellipse.
function shape(radius, seedOne, seedTwo, wob) {
  const steps = 32;
  ctx.beginPath();
  for (let i = 0; i <= steps; i++) {
    const t = i / steps * Math.PI * 2;
    const r = radius * (1 + wob * (Math.sin(t * 3 + seedOne) * .55 +
      Math.sin(t * 5 - seedTwo) * .28 + Math.sin(t * 2 + seedTwo * .6) * .42));
    const x = Math.cos(t) * r, y = Math.sin(t) * r;
    if (i) ctx.lineTo(x, y); else ctx.moveTo(x, y);
  }
  ctx.closePath();
}

function paintLayer(radius, alpha, colorA, colorB, wob, seed, ox, oy) {
  if (alpha <= .002) return;
  ctx.save();
  ctx.translate(ox || 0, oy || 0);
  const g = ctx.createRadialGradient(-radius * .1, -radius * .12, radius * .05, 0, 0, radius);
  g.addColorStop(0, tint(colorA, alpha * 1.15));
  g.addColorStop(.38, tint(colorA, alpha * .85));
  g.addColorStop(.66, tint(colorB, alpha * .5));
  g.addColorStop(.88, tint(colorB, alpha * .14));
  g.addColorStop(1, tint(colorB, 0));
  ctx.fillStyle = g;
  shape(radius * .97, seed, seed * 1.7, wob);
  ctx.fill();
  ctx.restore();
}

function drawBody() {
  if (body.alpha < .01) return;
  const base = Math.min(W, H) * .155;
  const k = pal.k * body.alpha;
  ctx.save();
  ctx.translate(body.x, body.y);
  ctx.rotate(body.angle);
  ctx.scale(1 + body.stretch, 1 - body.stretch * .42);
  // The lobes sit off-centre and lag behind the motion, so the shape is never a plain oval.
  paintLayer(base * 1.75, .14 * k, pal.glowB, pal.glowC, .13, seedB, 0, 0);
  paintLayer(base, .46 * k, pal.glowA, pal.glowB, .11, seedA, 0, 0);
  paintLayer(base * .58, .32 * k, pal.glowC, pal.glowA, .12, seedB, -base * .34, base * .16);
  paintLayer(base * .42, .24 * k, pal.glowB, pal.waveA, .14, seedA, base * .38, -base * .22);
  ctx.restore();
}

function softDot(x, y, radius, alpha, color) {
  if (alpha <= .002 || radius <= 1) return;
  const g = ctx.createRadialGradient(x, y, 0, x, y, radius);
  g.addColorStop(0, tint(color, alpha));
  g.addColorStop(.5, tint(color, alpha * .55));
  g.addColorStop(1, tint(color, 0));
  ctx.fillStyle = g;
  ctx.fillRect(x - radius, y - radius, radius * 2, radius * 2);
}

function drawTrace(now) {
  for (let i = 0; i < trace.length; i++) {
    const p = trace[i];
    const age = (now - p.t) / TRACE_MS;
    if (age >= 1) continue;
    const left = (1 - age) * (1 - age);
    const radius = 46 + Math.min(110, p.speed * .07) * (1 - age * .45);
    softDot(p.x, p.y, radius, .17 * left * (1 + Math.min(.7, p.speed / 1600)), p.speed > 700 ? pal.waveA : pal.glowB);
  }
}

function drawWave(w) {
  const life = w.r / w.maxR;
  const fade = w.alpha * Math.pow(1 - life, 1.6) * Math.min(1, life * 7);
  if (fade < .003) return;
  ctx.save();
  ctx.translate(w.x, w.y);
  ctx.rotate(w.rot);
  ctx.scale(w.sx, w.sy);
  const g = ctx.createRadialGradient(0, 0, w.r * .1, 0, 0, w.r);
  g.addColorStop(0, tint(w.color, 0));
  g.addColorStop(.52, tint(w.color, 0));
  g.addColorStop(.66, tint(w.color, fade * .30));
  g.addColorStop(.78, tint(w.color, fade * .78));
  g.addColorStop(.89, tint(w.color2, fade * .52));
  g.addColorStop(1, tint(w.color2, 0));
  ctx.fillStyle = g;
  shape(w.r, w.seed, w.seed2, w.wob);
  ctx.fill();
  ctx.restore();
}

function paint() {
  if (reduced) return;
  ctx.clearRect(0, 0, W, H);
  for (let i = 0; i < waves.length; i++) drawWave(waves[i]);
  drawTrace(last || performance.now());
  // Removed the cursor-following multi-lobed blob that looked like an unwanted oval.
}

// A new front starts as a small local swell and grows out to the page edges.
function addWave(x, y, layer, power) {
  if (waves.length >= MAX_WAVES) return;
  const diag = Math.hypot(W, H);
  waves.push({
    x, y, r: 8 + Math.random() * 10,
    maxR: diag * layer.spread * (.86 + Math.random() * .28),
    speed: layer.speed * (.85 + Math.random() * .3),
    alpha: layer.alpha * power * (.8 + Math.random() * .4) * pal.k,
    color: pal[layer.color],
    color2: pal[layer.second],
    tier: layer.tier,
    sx: layer.sx * (.9 + Math.random() * .2),
    sy: layer.sy * (.9 + Math.random() * .2),
    rot: Math.random() * Math.PI * 2,
    seed: Math.random() * 6.28, seed2: Math.random() * 6.28,
    wob: .09 + Math.random() * .07,
    reflected: false
  });
}

function spawn(x, y, power) {
  if (reduced) return;
  const now = performance.now();
  for (let i = 0; i < LAYERS.length; i++) {
    const layer = LAYERS[i];
    queue.push({ t: now + layer.delay * (.85 + Math.random() * .4), x, y, layer, power });
  }
  kick();
}

// The page edge sends part of the front back into the field, softer than it arrived.
function reflect(w) {
  if (w.reflected || w.tier > 1 || waves.length >= MAX_WAVES) return;
  const edges = [w.x, W - w.x, w.y, H - w.y];
  let side = 0;
  for (let i = 1; i < 4; i++) if (edges[i] < edges[side]) side = i;
  if (w.r < edges[side] * .92) return;
  w.reflected = true;
  let x = w.x, y = w.y;
  if (side === 0) x = -w.x; else if (side === 1) x = 2 * W - w.x;
  else if (side === 2) y = -w.y; else y = 2 * H - w.y;
  waves.push({
    x, y, r: 4, maxR: w.maxR,
    speed: w.speed * .95,
    alpha: w.alpha * .38,
    color: w.color, color2: w.color2, tier: 2, sx: w.sx, sy: w.sy,
    rot: w.rot, seed: w.seed + 1.7, seed2: w.seed2 + 2.3,
    wob: w.wob, reflected: true
  });
}

function update(now, dt) {
  for (let i = queue.length - 1; i >= 0; i--) {
    if (queue[i].t > now) continue;
    const item = queue[i];
    queue.splice(i, 1);
    addWave(item.x, item.y, item.layer, item.power);
  }

  // A damped spring: the body lags, keeps a little momentum and settles after the stop.
  const k = 26, c = 8.6;
  body.vx += (pt.x - body.x) * k * dt;
  body.vy += (pt.y - body.y) * k * dt;
  body.vx -= body.vx * c * dt;
  body.vy -= body.vy * c * dt;
  body.x += body.vx * dt;
  body.y += body.vy * dt;
  body.speed = Math.hypot(body.vx, body.vy);

  if (body.speed > 14) {
    const want = Math.atan2(body.vy, body.vx);
    let diff = ((want - body.angle + Math.PI * 3) % (Math.PI * 2)) - Math.PI;
    body.angle += diff * Math.min(1, dt * 4.5);
  }
  const wantStretch = Math.min(.38, body.speed / 2500);
  body.stretch += (wantStretch - body.stretch) * Math.min(1, dt * 5);

  const wantAlpha = pt.inside ? 1 : 0;
  body.alpha += (wantAlpha - body.alpha) * Math.min(1, dt * (pt.inside ? 2.6 : 1.5));

  for (let i = trace.length - 1; i >= 0; i--) if (now - trace[i].t > TRACE_MS) trace.splice(i, 1);
  for (let i = waves.length - 1; i >= 0; i--) {
    const w = waves[i];
    w.r += w.speed * dt;
    if (w.r > w.maxR) { waves.splice(i, 1); continue; }
    reflect(w);
  }
  for (let i = queue.length - 1; i >= 0; i--) if (now - queue[i].t > 2000) queue.splice(i, 1);
  energy *= Math.exp(-2.1 * dt);
}

function busy() {
  if (waves.length || queue.length || trace.length) return true;
  if (!pt.inside && body.alpha > .01) return true;
  return Math.abs(pt.x - body.x) > .4 || Math.abs(pt.y - body.y) > .4 || body.speed > 6 || body.stretch > .004;
}

function frame(now) {
  raf = 0;
  const dt = last ? Math.min(.05, (now - last) / 1000) : .016;
  last = now;
  update(now, dt);
  paint();
  if (busy()) raf = requestAnimationFrame(frame);
  else last = 0;
}

function kick() { if (!raf && !reduced) raf = requestAnimationFrame(frame); }

addEventListener('pointermove', e => {
  const now = performance.now();
  const dx = e.clientX - pt.x, dy = e.clientY - pt.y;
  const dist = Math.sqrt(dx * dx + dy * dy);
  const wasInside = pt.inside;
  pt.x = e.clientX; pt.y = e.clientY; pt.inside = true;
  const speed = Math.min(3400, dist / Math.max(.012, (now - lastMove) / 1000));
  lastMove = now;
  if (dist > 1.5) {
    trace.push({ x: pt.x, y: pt.y, t: now, speed });
    if (trace.length > MAX_TRACE) trace.shift();
    energy = Math.min(1, energy + dist / 900);
  }
  if (!wasInside) {
    body.x = pt.x; body.y = pt.y; body.vx = 0; body.vy = 0;
  }
  const fast = Math.min(1, Math.max(0, (speed - 70) / 1300));
  if (dist > 3 && now - lastSpawn > 380) {
    lastSpawn = now;
    spawn(body.x, body.y, .38 + .62 * fast);
  }
  kick();
}, { passive: true });

addEventListener('pointerdown', e => {
  if (e.button !== 0) return;
  const now = performance.now();
  pt.x = e.clientX; pt.y = e.clientY; pt.inside = true;
  energy = Math.min(1, energy + .45);
  lastSpawn = now;
  spawn(e.clientX, e.clientY, 1);
  kick();
}, { passive: true });

addEventListener('pointerup', () => { energy = Math.min(1, energy + .12); kick(); }, { passive: true });
addEventListener('pointerleave', () => { pt.inside = false; kick(); });
document.addEventListener('mouseleave', () => { pt.inside = false; kick(); });
addEventListener('blur', () => { pt.inside = false; kick(); });
document.addEventListener('visibilitychange', () => {
  if (document.hidden) {
    if (raf) cancelAnimationFrame(raf);
    raf = 0; last = 0;
  } else kick();
});
addEventListener('pagehide', () => { if (raf) cancelAnimationFrame(raf); raf = 0; });

// The page never scrolls, so a tab that is shown again cannot sit a few pixels off.
addEventListener('scroll', () => { if (scrollX || scrollY) window.scrollTo(0, 0); }, { passive: true });
addEventListener('resize', () => { window.scrollTo(0, 0); resize(); }, { passive: true });

const field = document.getElementById('q');
function focusField() { try { field.focus({ preventScroll: true }); } catch (err) { } }
focusField();
addEventListener('load', focusField);

function makeTile(item, index) {
  const a = document.createElement('a');
  a.className = 'tile'; a.href = item.url; a.dataset.url = item.url; a.draggable = false; a.title = item.url;
  const dot = document.createElement('span'); dot.className = 'dot';
  const fallback = item.initial || (item.title || '?').charAt(0).toUpperCase();
  if (item.image || item.url) {
    const img = document.createElement('img'); img.alt = ''; img.decoding = 'async'; img.fetchPriority = 'high'; img.referrerPolicy = 'no-referrer';
    const hostIcon = (() => { try { return new URL('/favicon.ico', item.url).href; } catch { return ''; } })();
    const googleIcon = (() => { try { return 'https://www.google.com/s2/favicons?domain=' + encodeURIComponent(new URL(item.url).hostname) + '&sz=64'; } catch { return hostIcon; } })();
    let triedFallback = false;
    img.onerror = () => {
      if (!triedFallback && !item.image) { triedFallback = true; img.src = hostIcon; }
      else { img.remove(); dot.textContent = fallback; }
    };
    img.src = item.image && item.image.startsWith('local:') ? hostIcon : (item.image || googleIcon); dot.append(img);
  } else dot.textContent = fallback;
  const name = document.createElement('span'); name.className = 'name'; name.textContent = item.title;
  a.append(dot, name);
  a.addEventListener('click', e => { if (editMode) { e.preventDefault(); openTileEditor(index); return; } if (moved) { e.preventDefault(); moved = false; } });
  a.addEventListener('pointerdown', e => begin(e, a)); a.addEventListener('pointermove', move); a.addEventListener('pointerup', end); a.addEventListener('pointercancel', end);
  if (editMode) {
    const gear = document.createElement('button'); gear.type = 'button'; gear.className = 'tile-edit'; gear.textContent = '⚙'; gear.title = 'Изменить плитку';
    gear.addEventListener('click', e => { e.preventDefault(); e.stopPropagation(); openTileEditor(index); });
    const remove = document.createElement('button'); remove.type = 'button'; remove.className = 'tile-delete'; remove.textContent = '×'; remove.title = 'Удалить плитку';
    remove.addEventListener('click', e => {
      e.preventDefault(); e.stopPropagation();
      links.splice(index, 1);
      renderTiles();
      window.chrome?.webview?.postMessage('quicklinks:save:' + JSON.stringify(links));
    });
    a.append(gear, remove);
  }
  return a;
}
function renderTiles() {
  grid.replaceChildren();
  links.forEach((item, index) => grid.append(makeTile(item, index)));
  if (editMode) {
    const add = document.createElement('button'); add.type = 'button'; add.className = 'tile-add'; add.textContent = '+'; add.title = 'Добавить плитку';
    add.addEventListener('click', () => openTileEditor(-1)); grid.append(add);
  }
  document.getElementById('hub-edit').textContent = editMode ? '✓' : '✎';
  document.getElementById('hub-edit').title = editMode ? 'Готово' : 'Редактировать плитки';
  document.getElementById('hub-edit').setAttribute('aria-label', editMode ? 'Готово' : 'Редактировать плитки');
  document.body.classList.toggle('edit-mode', editMode);
}
function setImagePreview(dataUri) {
  if (dataUri) { tileImagePreview.src = dataUri; tileImagePreview.hidden = false; tileImageEmpty.hidden = true; }
  else { tileImagePreview.removeAttribute('src'); tileImagePreview.hidden = true; tileImageEmpty.hidden = false; }
}
function renderTileSuggestions() {
  tileSuggestions.replaceChildren();
  const addGroup = (title, items) => {
    if (!items || !items.length) return;
    const section = document.createElement('div'); section.className = 'suggestion-group';
    const heading = document.createElement('div'); heading.className = 'suggestion-title'; heading.textContent = title;
    const list = document.createElement('div'); list.className = 'suggestion-list';
    items.forEach(item => {
      const chip = document.createElement('button'); chip.type = 'button'; chip.className = 'suggestion-chip'; chip.textContent = item.title; chip.title = item.url;
      chip.addEventListener('click', () => { tileTitle.value = item.title; tileUrl.value = item.url; tileUrl.focus(); }); list.append(chip);
    });
    section.append(heading, list); tileSuggestions.append(section);
  };
  addGroup('Недавно открывали', suggestions.recent || []);
  addGroup('Популярные сайты', suggestions.popular || []);
}
function openTileEditor(index) {
  editingIndex = index; const item = index >= 0 ? links[index] : null;
  document.getElementById('tile-dialog-title').textContent = item ? 'Изменить плитку' : 'Новая плитка';
  tileTitle.value = item?.title || ''; tileUrl.value = item?.url || '';
  draftImagePath = item?.imagePath || ''; setImagePreview(item?.image || '');
  tileDelete.hidden = !item; renderTileSuggestions(); tileOverlay.hidden = false; tileTitle.focus();
}
function closeTileEditor() { tileOverlay.hidden = true; editingIndex = -1; }
function saveTiles() {
  const title = tileTitle.value.trim(), value = tileUrl.value.trim();
  if (!title) { tileTitle.focus(); return; }
  let url; try { url = new URL(value.includes('://') ? value : 'https://' + value); } catch { tileUrl.focus(); return; }
  if (!['http:','https:'].includes(url.protocol)) { tileUrl.focus(); return; }
  const item = { title, url: url.href, initial: title.slice(0,1).toUpperCase(), image: draftImagePath || null, imagePath: draftImagePath || null };
  if (editingIndex >= 0) links[editingIndex] = item; else links.push(item);
  editMode = true; renderTiles(); window.chrome?.webview?.postMessage('quicklinks:save:' + JSON.stringify(links)); closeTileEditor();
}
function removeTile() {
  if (editingIndex < 0) return;
  links.splice(editingIndex, 1); renderTiles();
  window.chrome?.webview?.postMessage('quicklinks:save:' + JSON.stringify(links)); closeTileEditor();
}
renderTiles();
document.getElementById('hub-edit').addEventListener('click', () => { editMode = !editMode; renderTiles(); });
document.getElementById('workspace-launch').addEventListener('click', () => window.chrome?.webview?.postMessage('workspace:open'));
document.getElementById('tile-form').addEventListener('submit', e => { e.preventDefault(); saveTiles(); });
document.getElementById('tile-cancel').addEventListener('click', closeTileEditor);
document.getElementById('tile-delete').addEventListener('click', removeTile);
tileOverlay.addEventListener('click', e => { if (e.target === tileOverlay) closeTileEditor(); });
document.getElementById('tile-image-pick').addEventListener('click', () => window.chrome?.webview?.postMessage('quicklinks:pick-image'));
document.getElementById('tile-image-clear').addEventListener('click', () => { draftImagePath = ''; setImagePreview(''); });
if (window.chrome?.webview) chrome.webview.addEventListener('message', e => {
  const data = e.data || {};
  if (data.type === 'quicklinks-image') { draftImagePath = data.path || ''; setImagePreview(data.dataUri || ''); }
});
document.getElementById('search-form').addEventListener('submit', e => {
  e.preventDefault();
  const q = document.getElementById('q').value.trim();
  if (q && window.chrome && chrome.webview) chrome.webview.postMessage('search:' + q);
});
// The shared keyboard router asks this guard before it leaves the start page.
window.psCanNavigate = () => document.getElementById('tile-overlay')?.hidden !== false && !drag;
window.psBeforeLeave = () => { drag = null; active = false; };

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
  const urls = [...grid.querySelectorAll('.tile[data-url]')].map(t => t.dataset.url);
  const ordered = urls.map(url => links.find(item => item.url === url)).filter(Boolean);
  links.splice(0, links.length, ...ordered);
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

        var options = new CoreWebView2EnvironmentOptions
        {
            AreBrowserExtensionsEnabled = true
        };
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
                !template.Contains('"') &&
                Uri.TryCreate(template.Replace("{?dns}", ""), UriKind.Absolute, out var resolver) &&
                resolver.Scheme == Uri.UriSchemeHttps)
            {
                var mode = settings.DohMode == "secure" ? "secure" : "automatic";
                options.AdditionalBrowserArguments =
                    $"--dns-over-https-mode={mode} --dns-over-https-templates=\"{template}\"";
            }
        }
        else
        {
            options.AdditionalBrowserArguments = "--dns-over-https-mode=off";
        }

        _environmentTask = CoreWebView2Environment.CreateAsync(null, folder, options);
        return _environmentTask;
    }

    private void SelectTab(BrowserTab tab)
    {
        _downloadsPopup.Visible = false;
        _downloadsPopupTimer.Stop();
        if (_active is { IsWorkspace: false } previous && previous != tab)
            _lastNonWorkspaceTabId = previous.Id;
        if (!tab.IsWorkspace)
            _lastNonWorkspaceTabId = tab.Id;
        // Save the current board before the workspace is hidden by a tab switch.
        if (_active is { IsWorkspace: true } oldWorkspace && oldWorkspace != tab && oldWorkspace.View.CoreWebView2 is { } oldCore)
        {
            try { _ = oldCore.ExecuteScriptAsync("window.psSaveLayout && window.psSaveLayout()"); }
            catch { /* the previous tab may be closing */ }
        }
        _active = tab;
        foreach (var item in _tabs)
            StyleTab(item, item == tab || item.Button.ClientRectangle.Contains(item.Button.PointToClient(Cursor.Position)));
        UpdateViewVisibility(tab);
        if (_downloadsPopup.Visible) _downloadsPopup.BringToFront();
        SetAddress(tab.Url);
        UpdateNavigationButtons();
        UpdateSecurityBadge();
        _ = UpdatePageChromeAsync();
        if (tab.IsWorkspace && tab.View.CoreWebView2 is { } workspaceCore)
            ShowWorkspacePage(tab, workspaceCore);
        else
            FocusActiveViewSoon(tab);
    }

    private static bool IsRealGroup(string? group)
    {
        var name = group?.Trim() ?? string.Empty;
        return name.Length > 0 && !name.Equals("Без группы", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Accent that stays readable on the current toolbar, in normal and adaptive themes.</summary>
    private Color CurrentTabAccent(GlassPalette palette, Color toolbar, bool adaptive)
    {
        if (!adaptive) return palette.Accent;
        var accent = GlassButton.Blend(toolbar, palette.Accent, .55f);
        if (ContrastRatio(accent, toolbar) < 2.6 || ContrastRatio(accent, _tabStrip.BackColor) < 2.4)
            accent = GlassButton.Blend(toolbar, ReadableText(_adaptivePainted), .62f);
        return accent;
    }

    private Color CurrentTabText(GlassPalette palette, bool adaptive) =>
        adaptive ? ReadableText(_adaptivePainted) : palette.Text;

    private void StyleTab(BrowserTab tab, bool highlighted)
    {
        highlighted = highlighted || tab == _active;
        var palette = GlassTheme.Get(_settings.Theme);
        var adaptive = _lastAdaptiveChromeColor is not null;
        var toolbar = _addressBar.BackColor;
        var active = tab == _active;
        var accent = CurrentTabAccent(palette, toolbar, adaptive);
        var text = CurrentTabText(palette, adaptive);
        var grouped = IsRealGroup(tab.Group);
        var darkStrip = RelativeLuminance(_tabStrip.BackColor) < 0.42;
        var groupSurface = GlassButton.Blend(_tabStrip.BackColor, accent, darkStrip ? .20f : .14f);

        tab.Button.IsHighlighted = highlighted || active;
        tab.Button.ActiveTab = active;
        // The active tab takes the toolbar colour and joins it below. Grouped idle tabs share one
        // solid group plate; ungrouped idle tabs stay transparent until hovered.
        tab.Button.Grouped = grouped;
        tab.Button.GroupFillColor = groupSurface;
        tab.Button.FillColor = active ? toolbar : grouped ? groupSurface : Color.FromArgb(0, toolbar);
        tab.Button.HoverColor = active
            ? toolbar
            : grouped
                ? GlassButton.Blend(groupSurface, text, .09f)
                : GlassButton.Blend(toolbar, text, .12f);
        tab.Button.OutlineColor = Color.Transparent;
        tab.Button.AccentColor = accent;
        tab.Button.GroupName = tab.Group;
        // The window erase colour stays the strip colour: a moving tab can never show a dark corner.
        tab.Button.BackColor = _tabStrip.BackColor;
        tab.Button.ForeColor = text;
        tab.Button.Invalidate();
        _tabStrip.Invalidate();
        UpdateTabLabel(tab);
    }

    /// <summary>Tab labels shrink in steps: full title, then the first word, then only the page icon.</summary>
    private void UpdateTabLabel(BrowserTab tab)
    {
        var title = string.IsNullOrWhiteSpace(tab.Title) ? "Новая вкладка" : tab.Title.Trim();
        var hovered = !_draggingTab && tab.Button.ClientRectangle.Contains(tab.Button.PointToClient(Cursor.Position));
        tab.Button.ShowCloseIcon = tab.Button.Width >= 68 && hovered;
        // Keep the actual page title in the control. Its owner-drawn painter handles ellipsis;
        // replacing it with an empty string here made titles disappear during width animation.
        tab.Button.Text = title;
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

    /// <summary>Keep tabs belonging to the same named group adjacent in the top strip.</summary>
    private void ReorderTabsByGroup()
    {
        var ordered = new List<BrowserTab>(_tabs.Count);
        var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tab in _tabs)
        {
            var name = tab.Group?.Trim() ?? string.Empty;
            if (name.Length == 0 || name.Equals("Без группы", StringComparison.OrdinalIgnoreCase))
            {
                ordered.Add(tab);
                continue;
            }

            if (emitted.Add(name))
                ordered.AddRange(_tabs.Where(item => string.Equals(item.Group?.Trim(), name, StringComparison.OrdinalIgnoreCase)));
        }

        if (_tabs.SequenceEqual(ordered)) return;
        _tabs.Clear();
        _tabs.AddRange(ordered);
        LayoutTabs();
    }

    private static List<List<BrowserTab>> BuildTabBlocks(IReadOnlyList<BrowserTab> tabs)
    {
        var blocks = new List<List<BrowserTab>>();
        var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tab in tabs)
        {
            var name = tab.Group?.Trim() ?? string.Empty;
            if (name.Length == 0 || name.Equals("Без группы", StringComparison.OrdinalIgnoreCase))
            {
                blocks.Add(new List<BrowserTab> { tab });
                continue;
            }

            if (emitted.Add(name))
                blocks.Add(tabs.Where(item => string.Equals(item.Group?.Trim(), name, StringComparison.OrdinalIgnoreCase)).ToList());
        }
        return blocks;
    }

    /// <summary>Computes the slot of every tab. A dragged tab follows the pointer and leaves one gap.</summary>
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

        int WidthOf(BrowserTab tab) => tab.Button.WidthOverride > 0 ? tab.Button.WidthOverride : baseWidth;

        var dragging = _draggingTab && _draggedTabs.Count > 0;
        var gapWidth = dragging ? _draggedBlockWidth : 0;
        var showGap = dragging && !_tabDetached;

        // The order is never changed here. The dragged tab is taken out of the row and one gap
        // of its own width opens at the insert place, so neighbours only ever slide to a fixed slot.
        var x = TabStripInset;
        var placed = 0;
        foreach (var tab in _tabs)
        {
            if (dragging && _draggedTabs.Contains(tab)) continue;
            if (showGap && placed == _dragInsert)
            {
                x += gapWidth + TabGap;
                showGap = false;
            }
            var width = WidthOf(tab);
            tab.Button.TargetLeft = x;
            tab.Button.TargetWidth = width;
            tab.Button.TargetTop = TabTop;
            x += width + TabGap;
            placed++;
        }
        if (showGap) x += gapWidth + TabGap;

        _addTargetLeft = Math.Clamp(x - TabGap + 2, TabStripInset, Math.Max(TabStripInset, _tabStrip.ClientSize.Width - addSlot));
        _tabStrip.Invalidate();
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
        if (moving) _tabStrip.Invalidate();
        else _tabAnimTimer.Stop();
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
        var speed = button.FollowSpeed;
        var left = Approach(button.Left, button.TargetLeft, ref moving, speed);
        var top = Approach(button.Top, button.TargetTop, ref moving, speed);
        var width = Approach(button.Width, Math.Max(0, button.TargetWidth), ref moving, speed);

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
    private static int Approach(int current, int target, ref bool moving, float speed = .28f)
    {
        if (current == target) return current;
        var diff = target - current;
        var step = Math.Max(1, (int)Math.Ceiling(Math.Abs(diff) * speed));
        if (step >= Math.Abs(diff)) return target;
        moving = true;
        return current + Math.Sign(diff) * step;
    }

    private bool StepAddButton()
    {
        if (_newTab.IsDisposed) return false;
        var moving = false;
        var top = TabTop + (TabHeight - _newTab.Height) / 2;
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
        var top = TabTop + (TabHeight - _newTab.Height) / 2;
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
        var groupName = tab.Group;
        var isGrouped = !string.IsNullOrWhiteSpace(groupName) && !groupName.Equals("Без группы", StringComparison.OrdinalIgnoreCase);
        _draggedTabs.Clear();
        if (isGrouped && !_dragSingleTab)
            _draggedTabs.AddRange(_tabs.Where(item => item.Group.Equals(groupName, StringComparison.OrdinalIgnoreCase)));
        else
            _draggedTabs.Add(tab);

        _draggedOffsets.Clear();
        var groupLeft = _draggedTabs.Min(item => item.Button.Left);
        foreach (var member in _draggedTabs)
        {
            _draggedOffsets[member] = member.Button.Left - groupLeft;
            member.Button.Lifted = true;
            member.Button.FollowSpeed = .55f;
            member.Button.BringToFront();
        }
        _dragAnchorOffset = tab.Button.Left - groupLeft + tab.Button.Width / 2;
        _draggedBlockWidth = _draggedTabs.Sum(item => Math.Max(1, item.Button.Width)) + TabGap * Math.Max(0, _draggedTabs.Count - 1);
        var remaining = _tabs.Where(item => !_draggedTabs.Contains(item)).ToList();
        if (_dragSingleTab && isGrouped)
        {
            var firstGroupIndex = _tabs.FindIndex(item => item.Group.Equals(groupName, StringComparison.OrdinalIgnoreCase));
            _dragInsertBase = _tabs.Take(firstGroupIndex).Count(item => !_draggedTabs.Contains(item));
            var groupMembers = remaining.Where(item => item.Group.Equals(groupName, StringComparison.OrdinalIgnoreCase)).ToList();
            _dragSlots = groupMembers.Select(item => item.Button.TargetLeft + item.Button.TargetWidth / 2).ToArray();
            _dragSlotCounts = Enumerable.Range(1, _dragSlots.Length).ToArray();
        }
        else
        {
            _dragInsertBase = 0;
            var blocks = BuildTabBlocks(remaining);
            _dragSlots = blocks.Select(block =>
                (block.First().Button.TargetLeft + block.Last().Button.TargetLeft + block.Last().Button.TargetWidth) / 2).ToArray();
            var inserted = 0;
            _dragSlotCounts = blocks.Select(block => { inserted += block.Count; return inserted; }).ToArray();
        }
        UpdateDragInsert(groupLeft + _draggedBlockWidth / 2);
        UpdateTabTargets();
        foreach (var member in _draggedTabs) member.Button.TargetTop = TabTop - 4;
        _tabStrip.Invalidate();
        _tabAnimTimer.Start();
    }

    private void DragTabTo(BrowserTab tab)
    {
        var local = _tabStrip.PointToClient(Cursor.Position);
        var groupLeft = local.X - _dragAnchorOffset;
        UpdateDragInsert(groupLeft + _draggedBlockWidth / 2);
        _tabDetached = !_tabStrip.ClientRectangle.Contains(local) &&
            (local.Y < -18 || local.Y > _tabStrip.ClientSize.Height + 18 || local.X < -32 || local.X > _tabStrip.ClientSize.Width + 32);
        UpdateTabTargets();
        foreach (var member in _draggedTabs)
        {
            member.Button.Detached = _tabDetached;
            member.Button.Lifted = true;
            member.Button.TargetLeft = groupLeft + _draggedOffsets.GetValueOrDefault(member);
            member.Button.TargetTop = TabTop - 4;
            member.Button.FollowSpeed = .55f;
        }
        _tabStrip.Invalidate();
        _tabAnimTimer.Start();
    }

    private void UpdateDragInsert(int cursorX)
    {
        var insert = 0;
        for (var index = 0; index < _dragSlots.Length; index++)
        {
            if (cursorX <= _dragSlots[index] + DragSwapMargin) break;
            insert = _dragSlotCounts.Length > index ? _dragSlotCounts[index] : index + 1;
        }
        _dragInsert = _dragInsertBase + Math.Clamp(insert, 0, _tabs.Count - _draggedTabs.Count);
    }

    private void EndTabDrag(BrowserTab tab)
    {
        _tabDetached = false;
        var moving = _draggedTabs.ToList();
        foreach (var member in moving)
        {
            member.Button.Lifted = false;
            member.Button.Detached = false;
            member.Button.FollowSpeed = .28f;
            member.Button.TargetTop = TabTop;
            member.Button.Cursor = Cursors.Hand;
        }

        if (moving.Count > 0 && _tabs.Count > moving.Count)
        {
            if (_dragSingleTab && !tab.Group.Equals("Без группы", StringComparison.OrdinalIgnoreCase))
            {
                var groupName = tab.Group;
                var members = _tabs.Where(item => item.Group.Equals(groupName, StringComparison.OrdinalIgnoreCase)).ToList();
                var firstIndex = _tabs.FindIndex(item => item.Group.Equals(groupName, StringComparison.OrdinalIgnoreCase));
                members.Remove(tab);
                var localInsert = Math.Clamp(_dragInsert - _dragInsertBase, 0, members.Count);
                members.Insert(localInsert, tab);
                _tabs.RemoveAll(item => item.Group.Equals(groupName, StringComparison.OrdinalIgnoreCase));
                _tabs.InsertRange(Math.Max(0, firstIndex), members);
            }
            else
            {
                var remaining = _tabs.Where(item => !moving.Contains(item)).ToList();
                var insert = Math.Clamp(_dragInsert, 0, remaining.Count);
                var orderedMoving = moving.OrderBy(item => _tabs.IndexOf(item)).ToList();
                remaining.InsertRange(insert, orderedMoving);
                _tabs.Clear();
                _tabs.AddRange(remaining);
            }
        }
        foreach (var member in moving) StyleTab(member, member == _active);
        ReorderTabsByGroup();
        _draggingTab = false;
        _dragTab = null;
        _dragSingleTab = false;
        _draggedTabs.Clear();
        _draggedOffsets.Clear();
        _draggedBlockWidth = 0;
        _dragSlots = Array.Empty<int>();
        _dragSlotCounts = Array.Empty<int>();
        _tabStrip.Invalidate();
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

    private async Task CheckForUpdatesAsync()
    {
        if (IsDisposed) return;
        try
        {
            var result = await UpdateService.CheckAsync(_settings);
            if (result.Update is null) return;
            _pendingUpdate = result.Update;
            _updateBannerText.Text = $"Доступно обновление PacketStauzer {result.Update.Version}";
            _updateBanner.Visible = true;
            _updateBanner.Invalidate();
        }
        catch { /* A temporary GitHub outage must not interrupt browsing. */ }
    }

    private async Task CheckForUpdatesManuallyAsync()
    {
        _checkUpdates.Enabled = false;
        try
        {
            var result = await UpdateService.CheckAsync(_settings);
            if (result.Update is not null)
            {
                _pendingUpdate = result.Update;
                _updateBannerText.Text = $"Доступно обновление PacketStauzer {result.Update.Version}";
                _updateBanner.Visible = true;
                _updateBanner.BringToFront();
                MessageBox.Show(this, $"Найдена версия {result.Update.Version}. Баннер установки появился под панелью адреса.",
                    "Проверка обновлений", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
                MessageBox.Show(this, result.Message ?? "Установлена последняя версия.",
                    "Проверка обновлений", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось проверить GitHub: " + ex.Message,
                "Проверка обновлений", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { if (!IsDisposed) _checkUpdates.Enabled = true; }
    }

    private async Task InstallPendingUpdateAsync()
    {
        if (_pendingUpdate is null) return;
        _updateInstall.Enabled = false;
        _updateInstall.Text = "Загрузка…";
        try
        {
            await UpdateService.DownloadAndInstallAsync(_settings, _pendingUpdate);
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось установить обновление.\n\n" + ex.Message,
                "PacketStauzer Update", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _updateInstall.Enabled = true;
            _updateInstall.Text = "Установить";
        }
    }

    private void DrawTabGroupFrames(Graphics graphics)
    {
        if (_tabStrip.IsDisposed) return;
        var palette = GlassTheme.Get(_settings.Theme);
        var adaptive = _lastAdaptiveChromeColor is not null;
        var toolbar = _addressBar.BackColor;
        var accent = CurrentTabAccent(palette, toolbar, adaptive);
        var darkStrip = RelativeLuminance(_tabStrip.BackColor) < 0.42;
        var groupSurface = GlassButton.Blend(_tabStrip.BackColor, accent, darkStrip ? .20f : .14f);
        var groups = _tabs.Where(item => IsRealGroup(item.Group) &&
                !item.Button.IsDisposed && item.Button.Width > 0)
            .GroupBy(item => item.Group.Trim(), StringComparer.OrdinalIgnoreCase);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var stripBottom = _tabStrip.ClientSize.Height;
        foreach (var group in groups)
        {
            var visible = group.OrderBy(item => item.Button.TargetLeft).ToList();
            if (visible.Count == 0) continue;
            // One rounded plate wraps the whole group. Tabs paint the same solid colour inside,
            // so gaps and corners show no seams and there are no per-tab rectangular outlines.
            var gap = UiRadius.TabGap;
            var left = Math.Max(1, visible.Min(item => Math.Min(item.Button.Left, item.Button.TargetLeft)) - gap);
            var right = Math.Min(_tabStrip.ClientSize.Width - 1, visible.Max(item => Math.Max(item.Button.Right, item.Button.TargetLeft + item.Button.TargetWidth)) + gap);
            var top = TabTop - 3;
            if (right - left < 24 || stripBottom - top < 16) continue;
            var radius = (float)UiRadius.Group;
            var bounds = new RectangleF(left + .5f, top + .5f, right - left - 1, stripBottom - top - 1);
            using (var plate = UiGeometry.Rounded(bounds, radius, radius, 0, 0))
            using (var wash = new SolidBrush(groupSurface))
                graphics.FillPath(wash, plate);
            // An open contour: top corners and two sides end at the toolbar, never a closed box.
            using var contour = new GraphicsPath();
            contour.StartFigure();
            contour.AddLine(bounds.Left, bounds.Bottom, bounds.Left, bounds.Top + radius);
            contour.AddArc(bounds.Left, bounds.Top, radius * 2, radius * 2, 180, 90);
            contour.AddArc(bounds.Right - radius * 2, bounds.Top, radius * 2, radius * 2, 270, 90);
            contour.AddLine(bounds.Right, bounds.Top + radius, bounds.Right, bounds.Bottom);
            using var pen = new Pen(Color.FromArgb(160, accent), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            graphics.DrawPath(pen, contour);

            // Group names are intentionally omitted from the top tab strip.
        }
    }

    private void OpenSettings()
    {
        var oldDohEnabled = _settings.DohEnabled;
        var oldDohMode = _settings.DohMode;
        var oldDohProvider = _settings.DohProvider;
        var oldCustomDohUrl = _settings.CustomDohUrl;
        using var dialog = new SettingsForm(_settings, ApplyTheme, _historyStore);
        var result = dialog.ShowDialog(this);
        ApplyTheme();
        if (_settings.Theme == "По цвету страницы") _ = UpdatePageChromeAsync();

        var dohChanged = oldDohEnabled != _settings.DohEnabled ||
                         !string.Equals(oldDohMode, _settings.DohMode, StringComparison.Ordinal) ||
                         !string.Equals(oldDohProvider, _settings.DohProvider, StringComparison.Ordinal) ||
                         !string.Equals(oldCustomDohUrl, _settings.CustomDohUrl, StringComparison.Ordinal);
        if (result == DialogResult.OK && dohChanged)
        {
            // WebView2 reads DNS-over-HTTPS command-line switches when its environment is created.
            // Save the current tabs first; the new process creates a fresh environment with the selected resolver.
            SaveSession();
            Application.Restart();
            Close();
        }
    }

    private void ApplyTheme()
    {
        var palette = GlassTheme.Get(_settings.Theme);
        var barColor = palette.ToolbarEnd;
        BackColor = palette.Chrome;
        if (!string.Equals(_settings.Theme, "По цвету страницы", StringComparison.OrdinalIgnoreCase))
        {
            _adaptiveAnimTimer.Stop();
            _lastAdaptiveChromeColor = null;
            _adaptiveIconTheme = null;
        }
        _updateBanner.BackColor = palette.Glass;
        _updateBannerText.ForeColor = palette.Text;
        _updateInstall.BackColor = palette.Accent;
        _updateInstall.ForeColor = Color.White;
        if (_updateInstall is GlassButton updateInstallButton)
        {
            updateInstallButton.IsFlat = false;
            updateInstallButton.FillTop = palette.Accent;
            updateInstallButton.FillBottom = palette.Accent;
            updateInstallButton.BorderColor = Color.Transparent;
            updateInstallButton.HoverTint = Color.White;
            updateInstallButton.Invalidate();
        }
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
        // The shell is one continuous surface: toolbar, left tool rail and the corner gutters
        // around the rounded WebView2 stage use the same colour.
        _content.BackColor = barColor;
        _browserHost.BackColor = barColor;
        _browserHost.SurfaceColor = palette.Page;
        _browserHost.Invalidate(true);
        _toolRail.BackColor = barColor;
        _toolRail.Invalidate();
        _sidebarHost.BackColor = barColor;
        _sidebarHost.Invalidate();
        _rightSidebar.BackColor = palette.Surface;
        _rightSidebar.FillTop = palette.Surface;
        _rightSidebar.FillBottom = palette.Surface;
        _rightSidebar.BorderColor = palette.Border;
        _rightSidebar.OutsideColor = barColor;
        _rightSidebar.Invalidate();
        _sidebarHeader.BackColor = palette.Surface;
        _sidebarHeader.LineColor = palette.Border;
        _sidebarHeader.Invalidate();
        _sidebarContent.BackColor = Color.Transparent;
        _sidebarGrip.BackColor = palette.Border;
        _sidebarHome.ForeColor = palette.Muted;
        _sidebarTitleLabel.ForeColor = palette.Text;
        _downloadsPopup.BackColor = palette.Surface;
        _downloadsPopup.FillTop = palette.Surface;
        _downloadsPopup.FillBottom = palette.Surface;
        _downloadsPopup.BorderColor = palette.Border;
        _downloadsPopup.OutsideColor = barColor;
        _downloadsPopupTitle.ForeColor = palette.Text;
        _downloadsPopupList.BackColor = Color.Transparent;
        _downloadsPopup.Invalidate();
        _assistantSidebarView.DefaultBackgroundColor = Color.FromArgb(0, palette.Surface);
        _downloadsSidebarView.DefaultBackgroundColor = Color.FromArgb(0, palette.Surface);
        foreach (var button in new[] { _back, _forward, _reload, _home, _settingsButton, _downloads, _checkUpdates, _toolExtensionsButton, _closeAll })
            ApplyFlatIconButton(button, button.Parent?.BackColor ?? barColor, palette.Text);
        foreach (var button in new[] { _toolChatButton, _toolPasswordsButton, _toolDownloadsButton })
            ApplyFlatIconButton(button, _toolRail.BackColor, palette.Text);
        _extensionsPanel?.ApplyTheme(_settings.Theme);
        ApplyFlatIconButton(_sidebarCloseButton, _sidebarHeader.BackColor, palette.Text);
        ApplyFlatIconButton(_downloadsPopupClose, _downloadsPopup.BackColor, palette.Text);
        if (_downloadsPopup.Visible)
        {
            _downloadsPopupFingerprint = "\0";
            RefreshDownloadsPopup();
        }
        _windowButtons.BackColor = palette.Chrome;
        _appMark.Image = IconAssets.GetLogo(_settings.Theme, 36);
        _addressFrame.Padding = new Padding(6, 6, 8, 6);
        _addressFrame.Invalidate();

        _security.SecureColor = kind == ThemeKind.Dark ? Color.FromArgb(112, 209, 148) : Color.FromArgb(31, 138, 76);
        _security.MutedColor = palette.Muted;
        _security.ErrorColor = kind == ThemeKind.Dark ? Color.FromArgb(255, 138, 128) : Color.FromArgb(191, 60, 48);
        _security.BackColor = palette.Input;
        _security.Invalidate();
        UpdateSecurityBadge();

        ApplyButtonIcon(_back, "nav-back", "‹");
        ApplyButtonIcon(_forward, "nav-forward", "›");
        ApplyButtonIcon(_reload, "nav-reload", "⟳");
        ApplyButtonIcon(_home, "nav-home", "⌂");
        ApplyButtonIcon(_downloads, "action-downloads", "↓");
        ApplyButtonIcon(_checkUpdates, "action-update", "↻");
        ApplyButtonIcon(_settingsButton, "action-settings", "⚙");
        // The new-tab button paints its own centred cross; an asset image would draw a second glyph over it.
        _newTab.Image?.Dispose();
        _newTab.Image = null;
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
            if (tab.IsHistory && tab.View.CoreWebView2 is { } historyCore)
            {
                try { ShowHistoryPage(tab, historyCore); }
                catch { /* the tab can be closing */ }
            }
            if (tab.IsWorkspace && tab.View.CoreWebView2 is { } workspaceCore)
            {
                try { workspaceCore.ExecuteScriptAsync($"window.setTheme && window.setTheme('{(kind == ThemeKind.Dark ? "dark" : "light")}')"); }
                catch { /* the page may still be loading */ }
            }
            if (tab.IsDownloads && tab.View.CoreWebView2 is { } downloadsCore)
            {
                try { downloadsCore.NavigateToString(downloadsHtml); }
                catch { /* the tab can be closing */ }
            }
        }
        if (_downloadsSidebarReady && _downloadsSidebarView.CoreWebView2 is { } downloadsSidebarCore)
        {
            try { downloadsSidebarCore.NavigateToString(downloadsHtml); }
            catch { /* the sidebar can be closing */ }
        }

        LayoutToolSidebar();
        _topBar.Invalidate();
        _addressBar.Invalidate();
        _addressFrame.Invalidate();
        _content.Invalidate();
        _browserHost.Invalidate(true);
        LayoutTabs(animate: false);
    }


    private async Task UpdatePageChromeAsync()
    {
        if (_adaptiveChromeUpdating || IsDisposed ||
            !string.Equals(_settings.Theme, "По цвету страницы", StringComparison.OrdinalIgnoreCase))
            return;

        var tab = _active;
        if (tab is null || tab.IsStartPage || tab.IsWorkspace || tab.IsDownloads || tab.IsHistory ||
            tab.View.IsDisposed || tab.View.CoreWebView2 is not { } core)
        {
            if (_lastAdaptiveChromeColor is not null)
            {
                _adaptiveAnimTimer.Stop();
                _lastAdaptiveChromeColor = null;
                ApplyTheme();
            }
            return;
        }

        _adaptiveChromeUpdating = true;
        try
        {
            const string script = """
(() => {
 const parse = value => {
  const match = String(value || '').match(/rgba?\(([^)]+)\)/i);
  if (!match) return null;
  const parts = (match[1].match(/[\d.]+/g) || []).map(Number);
  if (parts.length < 3) return null;
  let alpha = parts.length > 3 && Number.isFinite(parts[3]) ? parts[3] : 1;
  if (alpha > 1) alpha /= 100;
  return alpha < .18 ? null : parts.slice(0,3).map(v => Math.max(0,Math.min(255,v)));
 };
 const sample = (x,y) => {
  let node = document.elementFromPoint(x,y);
  while (node && node !== document.documentElement) {
   const color = parse(getComputedStyle(node).backgroundColor);
   if (color) return color;
   node = node.parentElement;
  }
  return null;
 };
 const canvasFallback = () => {
  const scheme = (getComputedStyle(document.documentElement).colorScheme || '') + ' ' + (getComputedStyle(document.body).colorScheme || '');
  return /dark/i.test(scheme) ? [18,18,18] : [255,255,255];
 };
 const w = Math.max(1, innerWidth), h = Math.max(1, innerHeight);
 // Sample the real page chrome first. Brand accents and logos must not tint the browser shell.
 const points = [
  [5,5],[Math.min(44,w-1),8],[Math.round(w*.22),8],[Math.round(w*.5),8],
  [Math.round(w*.78),8],[Math.max(1,w-8),8],
  [Math.min(12,w-1),Math.min(38,h-1)],[Math.round(w*.28),Math.min(38,h-1)],
  [Math.round(w*.5),Math.min(38,h-1)],[Math.round(w*.78),Math.min(38,h-1)],
  [Math.min(12,w-1),Math.min(72,h-1)]
 ];
 const colors = points.map(p=>sample(p[0],p[1])).filter(Boolean);
 if (colors.length) {
  const buckets = new Map();
  for (const c of colors) {
   const key = c.map(v=>Math.round(v/20)).join(',');
   const item = buckets.get(key) || {sum:[0,0,0],count:0};
   for(let i=0;i<3;i++) item.sum[i]+=c[i];
   item.count++;
   buckets.set(key,item);
  }
  const best = [...buckets.values()].sort((a,b)=>b.count-a.count)[0];
  return best.sum.map(v=>Math.round(v/best.count));
 }
 // theme-color is only a fallback: sites often use their brand purple as an accent here.
 for (const candidate of document.querySelectorAll('meta[name="theme-color"]')) {
  const media = candidate.getAttribute('media');
  if (media && window.matchMedia && !window.matchMedia(media).matches) continue;
  const value = String(candidate.getAttribute('content') || '').trim();
  let rgb = null;
  if (/^#[0-9a-f]{6}$/i.test(value)) rgb = [parseInt(value.slice(1,3),16),parseInt(value.slice(3,5),16),parseInt(value.slice(5,7),16)];
  else if (/^#[0-9a-f]{3}$/i.test(value)) rgb = [...value.slice(1)].map(c=>parseInt(c+c,16));
  else rgb = parse(value);
  if (rgb && rgb.length===3) return rgb;
 }
 return canvasFallback();
})()
""";
            var result = await core.ExecuteScriptAsync(script);
            // A tab switch or a new navigation may finish while the script is running; never paint stale colours.
            if (_active != tab || tab.View.IsDisposed || tab.View.CoreWebView2 != core) return;
            if (string.IsNullOrWhiteSpace(result) || result == "null") return;
            var rgb = JsonSerializer.Deserialize<int[]>(result);
            if (rgb is not { Length: 3 }) return;
            var sampled = Color.FromArgb(Math.Clamp(rgb[0], 0, 255), Math.Clamp(rgb[1], 0, 255), Math.Clamp(rgb[2], 0, 255));
            if (_lastAdaptiveChromeColor is { } previous &&
                Math.Abs(previous.R - sampled.R) + Math.Abs(previous.G - sampled.G) + Math.Abs(previous.B - sampled.B) < 18)
                return;
            ApplyAdaptiveChrome(sampled);
        }
        catch
        {
            // Some pages block script execution during redirects or protected navigations.
        }
        finally
        {
            _adaptiveChromeUpdating = false;
        }
    }

    private void ApplyAdaptiveChrome(Color pageColor)
    {
        if (_lastAdaptiveChromeColor is null)
        {
            _lastAdaptiveChromeColor = pageColor;
            _adaptivePainted = pageColor;
            _adaptiveProgress = 1f;
            PaintAdaptiveChrome(pageColor);
            return;
        }
        if (Math.Abs(_lastAdaptiveChromeColor.Value.R - pageColor.R) +
            Math.Abs(_lastAdaptiveChromeColor.Value.G - pageColor.G) +
            Math.Abs(_lastAdaptiveChromeColor.Value.B - pageColor.B) < 6) return;
        _adaptiveFrom = _adaptivePainted;
        _adaptiveTo = pageColor;
        _lastAdaptiveChromeColor = pageColor;
        _adaptiveProgress = 0f;
        _adaptiveAnimTimer.Stop();
        _adaptiveAnimTimer.Start();
    }

    private void StepAdaptiveAnimation()
    {
        if (IsDisposed || _adaptiveProgress >= 1f) { _adaptiveAnimTimer.Stop(); return; }
        _adaptiveProgress = Math.Min(1f, _adaptiveProgress + .14f);
        var eased = 1f - (float)Math.Pow(1f - _adaptiveProgress, 3);
        PaintAdaptiveChrome(GlassButton.Blend(_adaptiveFrom, _adaptiveTo, eased));
        if (_adaptiveProgress >= 1f) _adaptiveAnimTimer.Stop();
    }

    private static double LinearChannel(int value)
    {
        var c = value / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static double RelativeLuminance(Color color) =>
        0.2126 * LinearChannel(color.R) + 0.7152 * LinearChannel(color.G) + 0.0722 * LinearChannel(color.B);

    /// <summary>WCAG contrast ratio. The text and icon colour is chosen by this, not by copying the page colour.</summary>
    private static double ContrastRatio(Color a, Color b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static Color ReadableText(Color background)
    {
        var light = Color.FromArgb(244, 244, 249);
        var dark = Color.FromArgb(35, 39, 51);
        return ContrastRatio(light, background) >= ContrastRatio(dark, background) ? light : dark;
    }

    private void PaintAdaptiveChrome(Color pageColor)
    {
        _adaptivePainted = pageColor;
        var palette = GlassTheme.Get(_settings.Theme);
        var text = ReadableText(pageColor);
        var dark = RelativeLuminance(text) > 0.5;
        var muted = GlassButton.Blend(pageColor, text, .72f);
        var chrome = GlassButton.Blend(pageColor, dark ? Color.Black : Color.White, .055f);
        var toolbar = GlassButton.Blend(pageColor, dark ? Color.White : Color.Black, dark ? .035f : .045f);
        var input = GlassButton.Blend(pageColor, dark ? Color.White : Color.Black, dark ? .085f : .055f);
        var surface = GlassButton.Blend(pageColor, dark ? Color.White : Color.Black, dark ? .075f : .035f);
        var border = GlassButton.Blend(toolbar, text, .24f);
        // Accent must stay visible on the new surface; if the page colour cancels it, use the text colour.
        var accent = GlassButton.Blend(toolbar, palette.Accent, .55f);
        if (ContrastRatio(accent, toolbar) < 2.6 || ContrastRatio(accent, surface) < 2.6)
            accent = GlassButton.Blend(toolbar, text, .62f);
        var onAccent = ReadableText(accent);
        BackColor = chrome;

        // Bitmap icons are recoloured for the new background instead of keeping the system variant.
        var iconTheme = dark ? "Тёмная" : "Светлая";
        if (_adaptiveIconTheme != iconTheme)
        {
            _adaptiveIconTheme = iconTheme;
            ApplyButtonIcon(_back, "nav-back", "‹", iconTheme);
            ApplyButtonIcon(_forward, "nav-forward", "›", iconTheme);
            ApplyButtonIcon(_reload, "nav-reload", "⟳", iconTheme);
            ApplyButtonIcon(_home, "nav-home", "⌂", iconTheme);
            ApplyButtonIcon(_downloads, "downloads", "↓", iconTheme);
            ApplyButtonIcon(_checkUpdates, "updates", "↻", iconTheme);
            ApplyButtonIcon(_toolPasswordsButton, "passwords", "⌑", iconTheme);
            ApplyButtonIcon(_toolDownloadsButton, "downloads", "↓", iconTheme);
            ApplyButtonIcon(_toolExtensionsButton, "extensions", "🧩", iconTheme);
            ApplyButtonIcon(_settingsButton, "action-settings", "⚙", iconTheme);
            ApplyButtonIcon(_closeAll, "action-close-all-tabs", "××", iconTheme);
            ApplyButtonIcon(_minimize, "window-minimize", "—", iconTheme);
            ApplyButtonIcon(_maximize, WindowState == FormWindowState.Maximized ? "window-restore" : "window-maximize", "□", iconTheme);
            ApplyButtonIcon(_closeWindow, "window-close", "×", iconTheme);
            foreach (var item in _tabs) item.Button.CloseIcon = IconAssets.Get("tab-close", iconTheme, 16);
        }

        _updateBanner.BackColor = surface;
        _updateBannerText.ForeColor = text;
        _updateInstall.BackColor = accent;
        _updateInstall.ForeColor = onAccent;
        if (_updateInstall is GlassButton installButton)
        {
            installButton.IsFlat = false;
            installButton.FillTop = accent;
            installButton.FillBottom = accent;
            installButton.BorderColor = Color.Transparent;
            installButton.HoverTint = onAccent;
            installButton.Invalidate();
        }
        _topBar.BackColor = chrome;
        _tabStrip.BackColor = chrome;
        _tabActions.BackColor = chrome;
        _windowButtons.BackColor = chrome;
        _addressBar.BackColor = toolbar;
        _nav.BackColor = toolbar;
        _navRight.BackColor = toolbar;
        _toolbarReserve.BackColor = toolbar;
        _content.BackColor = toolbar;
        _sidebarHost.BackColor = toolbar;
        _browserHost.BackColor = toolbar;
        _browserHost.SurfaceColor = pageColor;
        _browserHost.Invalidate(true);
        _toolRail.BackColor = toolbar;
        _toolRail.Invalidate();
        _rightSidebar.BackColor = surface;
        _rightSidebar.FillTop = surface;
        _rightSidebar.FillBottom = surface;
        _rightSidebar.BorderColor = border;
        _rightSidebar.OutsideColor = toolbar;
        _rightSidebar.Invalidate();
        _sidebarHeader.BackColor = surface;
        _sidebarHeader.LineColor = border;
        _sidebarHeader.Invalidate();
        _sidebarContent.BackColor = Color.Transparent;
        _sidebarGrip.BackColor = border;
        _sidebarHome.ForeColor = muted;
        _sidebarTitleLabel.ForeColor = text;
        _downloadsPopup.BackColor = surface;
        _downloadsPopup.FillTop = surface;
        _downloadsPopup.FillBottom = surface;
        _downloadsPopup.BorderColor = border;
        _downloadsPopup.OutsideColor = toolbar;
        _downloadsPopup.Invalidate();
        _downloadsPopupTitle.ForeColor = text;
        _downloadsPopupList.BackColor = Color.Transparent;
        _addressFrame.BackColor = input;
        _addressFrame.FillColor = input;
        _addressFrame.BorderColor = border;
        _addressFrame.AccentColor = accent;
        _addressFrame.Invalidate();
        _address.ForeColor = text;
        _address.BackColor = input;
        _address.Invalidate();
        _security.BackColor = input;
        _security.MutedColor = muted;
        _security.SecureColor = dark ? Color.FromArgb(125, 220, 160) : Color.FromArgb(22, 128, 68);
        _security.ErrorColor = dark ? Color.FromArgb(255, 150, 140) : Color.FromArgb(184, 52, 42);
        _security.Invalidate();

        foreach (var button in new[] { _back, _forward, _reload, _home, _settingsButton,
                     _downloads, _checkUpdates, _toolExtensionsButton, _closeAll, _sidebarCloseButton, _downloadsPopupClose, _downloadsPopupAll })
            ApplyFlatIconButton(button, button.Parent?.BackColor ?? toolbar, text);
        foreach (var button in new[] { _toolChatButton, _toolPasswordsButton, _toolDownloadsButton })
            ApplyFlatIconButton(button, toolbar, text);
        foreach (var button in new[] { _minimize, _maximize, _closeWindow })
        {
            button.BackColor = chrome;
            button.ForeColor = text;
            button.IsFlat = true;
            button.FillTop = chrome;
            button.FillBottom = chrome;
            button.BorderColor = Color.Transparent;
            button.HoverTint = text;
            button.Invalidate();
        }
        _toolRailButtons.BackColor = Color.Transparent;
        foreach (var tab in _tabs)
        {
            tab.View.DefaultBackgroundColor = pageColor;
            StyleTab(tab, tab == _active);
            tab.Button.ForeColor = text;
            tab.Button.BackColor = chrome;
            tab.Button.Invalidate();
        }
        _newTab.BackColor = chrome;
        _newTab.ForeColor = text;
        _newTab.IsFlat = true;
        _newTab.FillTop = chrome;
        _newTab.FillBottom = chrome;
        _newTab.BorderColor = Color.Transparent;
        _newTab.HoverTint = text;
        _newTab.Invalidate();
        _closeWindow.HoverTint = Color.FromArgb(196, 43, 28);
        _topBar.Invalidate();
        _addressBar.Invalidate();
        _content.Invalidate();
        _tabStrip.Invalidate();
        _sidebarHost.Invalidate();
    }

    private static void ApplyFlatIconButton(Button button, Color surface, Color text)
    {
        button.BackColor = surface;
        button.ForeColor = text;
        if (button is GlassButton glass)
        {
            glass.IsFlat = true;
            glass.FillTop = surface;
            glass.FillBottom = surface;
            glass.BorderColor = Color.Transparent;
            glass.HoverTint = text;
            glass.Invalidate();
        }
    }

    private void ApplyButtonIcon(Button button, string assetName, string fallback, string? themeOverride = null)
    {
        var image = IconAssets.Get(assetName, themeOverride ?? _settings.Theme, 20);
        if (!ReferenceEquals(button.Image, image)) button.Image = image;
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
    private const string SecureNote = "Соединение защищено. Сертификат сайта прошёл проверку, данные шифруются (HTTPS).";
    private const string ConnectingNote = "Проверяется защищённое HTTPS-соединение и сертификат сайта.";
    private const string InsecureNote = "Соединение не защищено. Сайт открыт по HTTP, данные передаются открыто.";
    private const string InternalNote = "Внутренняя страница браузера. Соединение с интернетом не используется.";

    /// <summary>The engine decides the scheme. HTTP is never shown as protected.</summary>
    private void UpdateSecurityForUrl(BrowserTab tab, string url, bool certificateValidated = false)
    {
        if (string.IsNullOrEmpty(url) || url.Equals("about:blank", StringComparison.OrdinalIgnoreCase) || url.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            SetSecurity(tab, ConnectionSecurity.Internal, InternalNote);
            return;
        }
        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            SetSecurity(tab, certificateValidated ? ConnectionSecurity.Secure : ConnectionSecurity.Connecting,
                certificateValidated ? SecureNote : ConnectingNote);
        else if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            SetSecurity(tab, ConnectionSecurity.Insecure, InsecureNote);
        else
            SetSecurity(tab, ConnectionSecurity.Internal, InternalNote);
    }

    private void SetSecurity(BrowserTab tab, ConnectionSecurity state, string note)
    {
        tab.Security = state;
        tab.SecurityNote = note ?? string.Empty;
        if (_active == tab) UpdateSecurityBadge();
    }

    private void UpdateSecurityBadge()
    {
        if (_security.IsDisposed) return;
        var tab = _active;
        var show = tab is not null && !tab.IsStartPage && !tab.IsDownloads;
        _security.Visible = show;
        _security.Enabled = show;
        if (!show) return;
        _security.State = tab!.Security;
        _security.AccessibleName = tab.SecurityNote;
        _securityTip.SetToolTip(_security, tab.SecurityNote);
        _security.Invalidate();
    }

    /// <summary>Opens the information card of the current connection, as Firefox does.</summary>
    private void ShowSecurityInfo()
    {
        if (_active is not { } tab) return;
        var canContinue = tab.Security == ConnectionSecurity.CertificateError &&
            !string.IsNullOrEmpty(tab.CertificateHost) && !_allowedCertificateHosts.Contains(tab.CertificateHost!);
        var recorded = tab.Security == ConnectionSecurity.CertificateError && !canContinue && !string.IsNullOrEmpty(tab.CertificateHost);
        if (!SecurityInfoDialog.ShowInfo(this, _settings.Theme, tab.Security, tab.Url, tab.SecurityNote, canContinue, recorded))
            return;

        // The user accepted the risk for this host. The engine still reports the error next time.
        if (tab.CertificateHost is { Length: > 0 } host) _allowedCertificateHosts.Add(host);
        if (tab.View.CoreWebView2 is { } core && !string.IsNullOrEmpty(tab.CertificateUrl))
            core.Navigate(tab.CertificateUrl);
    }

    /// <summary>A failed certificate check stops the page. It is bypassed only by an explicit choice.</summary>
    private void OnCertificateError(BrowserTab tab, CoreWebView2ServerCertificateErrorDetectedEventArgs e)
    {
        var host = string.Empty;
        try { host = new Uri(e.RequestUri).Host; } catch { }
        var detail = DescribeCertificateError(e.ErrorStatus);
        tab.CertificateHost = host;
        tab.CertificateUrl = e.RequestUri;

        if (host.Length > 0 && _allowedCertificateHosts.Contains(host))
        {
            e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
            SetSecurity(tab, ConnectionSecurity.CertificateError,
                detail + " Вы разрешили это соединение в текущей сессии.");
            return;
        }

        e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
        SetSecurity(tab, ConnectionSecurity.CertificateError, detail);
    }

    private void RecordHistoryForTab(BrowserTab tab, string? url)
    {
        if (tab.IsStartPage || tab.IsDownloads || tab.IsWorkspace || tab.IsHistory) return;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return;
        _historyStore.Add(uri.AbsoluteUri, tab.Title);
    }

    private void OnNavigationCompleted(BrowserTab tab, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess)
        {
            tab.FallbackHttpsUrl = null;
            tab.FallbackHttpUrl = null;
        }
        if (_active == tab)
        {
            UpdateNavigationButtons();
            if (e.IsSuccess) _ = UpdatePageChromeAsync();
        }
        if (tab.IsStartPage) ApplyStartPageTheme(tab);
        if (e.IsSuccess && !tab.IsStartPage && !tab.IsDownloads && !tab.IsWorkspace && !tab.IsHistory &&
            tab.View.CoreWebView2 is { } faviconCore)
            _ = LoadTabFaviconAsync(tab, faviconCore);
        if (e.IsSuccess && !tab.IsStartPage && !tab.IsDownloads && !tab.IsWorkspace && !tab.IsHistory &&
            Uri.TryCreate(tab.Url, UriKind.Absolute, out var historyUri) &&
            (historyUri.Scheme == Uri.UriSchemeHttp || historyUri.Scheme == Uri.UriSchemeHttps))
            _historyStore.Add(tab.Url, tab.Title);
        if (e.IsSuccess && tab.IsWorkspace && tab.View.CoreWebView2 is { } workspaceCore)
        {
            tab.WorkspaceLoaded = true;
            ShowWorkspacePage(tab, workspaceCore);
        }

        if (!e.IsSuccess)
        {
            if (tab.Security != ConnectionSecurity.CertificateError)
            {
                // A typed address is opened as https first. If the host speaks only http,
                // one fallback opens it, as Firefox does. Nothing is retried twice.
                if (IsConnectionFailure(e.WebErrorStatus) && !string.IsNullOrEmpty(tab.FallbackHttpsUrl) &&
                    SameUrl(tab.Url, tab.FallbackHttpsUrl))
                {
                    var fallback = tab.FallbackHttpUrl;
                    tab.FallbackHttpsUrl = null;
                    tab.FallbackHttpUrl = null;
                    if (!string.IsNullOrEmpty(fallback) && tab.View.CoreWebView2 is { } core)
                    {
                        SetSecurity(tab, ConnectionSecurity.Insecure, InsecureNote);
                        try { core.Navigate(fallback); } catch { }
                        ScheduleSessionSave();
                        return;
                    }
                }
                var failedUrl = tab.Url;
                var scheme = failedUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? "HTTPS" :
                    failedUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? "HTTP" : "Сетевое соединение";
                SetSecurity(tab, ConnectionSecurity.ConnectionFailed,
                    $"{scheme}: не удалось загрузить страницу. {DescribeWebError(e.WebErrorStatus)}");
            }
            if (_active == tab) UpdateSecurityBadge();
        }
        else if (!tab.IsStartPage && !tab.IsDownloads && tab.Security != ConnectionSecurity.CertificateError)
        {
            UpdateSecurityForUrl(tab, tab.Url, certificateValidated: true);
        }

        ScheduleSessionSave();
    }

    private static bool IsConnectionFailure(CoreWebView2WebErrorStatus status) => status is
        CoreWebView2WebErrorStatus.ConnectionAborted or
        CoreWebView2WebErrorStatus.ConnectionReset or
        CoreWebView2WebErrorStatus.Disconnected or
        CoreWebView2WebErrorStatus.CannotConnect or
        CoreWebView2WebErrorStatus.HostNameNotResolved or
        CoreWebView2WebErrorStatus.Timeout or
        CoreWebView2WebErrorStatus.ServerUnreachable or
        CoreWebView2WebErrorStatus.ErrorHttpInvalidServerResponse or
        CoreWebView2WebErrorStatus.UnexpectedError;

    private static bool SameUrl(string? left, string? right) =>
        !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right) &&
        Uri.TryCreate(left, UriKind.Absolute, out var a) && Uri.TryCreate(right, UriKind.Absolute, out var b) &&
        string.Equals(a.AbsoluteUri, b.AbsoluteUri, StringComparison.OrdinalIgnoreCase);

    private static string DescribeCertificateError(CoreWebView2WebErrorStatus status) => status switch
    {
        CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect =>
            "Сертификат сайта выдан на другое имя. Соединение не защищено.",
        CoreWebView2WebErrorStatus.CertificateExpired =>
            "Срок действия сертификата сайта истёк. Соединение не защищено.",
        CoreWebView2WebErrorStatus.CertificateRevoked =>
            "Сертификат сайта отозван. Соединение не защищено.",
        CoreWebView2WebErrorStatus.ClientCertificateContainsErrors =>
            "Сертификат клиента содержит ошибки. Соединение не защищено.",
        CoreWebView2WebErrorStatus.CertificateIsInvalid =>
            "Сертификат сайта недействителен. Соединение не защищено.",
        _ => "Не удалось проверить подлинность сертификата сайта. Соединение не защищено.",
    };

    private static string DescribeWebError(CoreWebView2WebErrorStatus status) => status switch
    {
        CoreWebView2WebErrorStatus.HostNameNotResolved => "адрес не найден (DNS).",
        CoreWebView2WebErrorStatus.ErrorHttpInvalidServerResponse => "сервер вернул ответ, который WebView2 не смог разобрать. Возможна несовместимость HTTP и HTTPS.",
        CoreWebView2WebErrorStatus.CannotConnect => "сервер не отвечает.",
        CoreWebView2WebErrorStatus.ConnectionAborted or CoreWebView2WebErrorStatus.ConnectionReset => "соединение прервано.",
        CoreWebView2WebErrorStatus.Timeout => "время ожидания истекло.",
        CoreWebView2WebErrorStatus.Disconnected => "сеть недоступна.",
        CoreWebView2WebErrorStatus.ServerUnreachable => "сервер недоступен.",
        _ => "ошибка сети.",
    };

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
        else if (e.Control && e.KeyCode == Keys.H) { OpenHistory(); e.SuppressKeyPress = true; }
        else if (e.Control && e.KeyCode == Keys.Oemcomma) { OpenSettings(); e.SuppressKeyPress = true; }
        else if (!e.Control && !e.Alt && !e.Shift && !IsTextEntryFocused())
        {
            // Fallback for focus that sits on browser chrome instead of the page. The page router
            // handles the same keys inside WebView2; these two paths never run for one key press.
            if (e.KeyCode == Keys.Right && _active is { } startTab && startTab.IsStartPage && startTab.View.CoreWebView2 is { } startCore)
            {
                e.SuppressKeyPress = true;
                OpenWorkspaceFor(startTab, startCore);
            }
            else if (e.KeyCode == Keys.Left && _active is { } workspaceTab && workspaceTab.IsWorkspace && workspaceTab.View.CoreWebView2 is { } workspaceCore)
            {
                e.SuppressKeyPress = true;
                ReturnFromWorkspace(workspaceTab, workspaceCore);
            }
        }
    }

    private bool IsTextEntryFocused()
    {
        if (!_address.Focused) return false;
        // An empty address bar has nothing to edit, so the arrow can navigate. Any typed text owns it.
        return _address.TextLength > 0;
    }

    private void NavigateAddress(string input)
    {
        var value = input.Trim();
        if (string.IsNullOrWhiteSpace(value)) return;
        if (_active is not { } tab || tab.View.CoreWebView2 is not { } core) return;
        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            tab.FallbackHttpsUrl = null;
            tab.FallbackHttpUrl = null;
            core.Navigate(value);
        }
        else if (LooksLikeAddress(value))
        {
            var target = ResolveAddress(value);
            // A typed address is tried over https first. One http fallback is allowed if https fails.
            if (!value.StartsWith("file:", StringComparison.OrdinalIgnoreCase) && !value.StartsWith("about:", StringComparison.OrdinalIgnoreCase) &&
                target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                tab.FallbackHttpsUrl = target;
                tab.FallbackHttpUrl = "http://" + value;
            }
            else
            {
                tab.FallbackHttpsUrl = null;
                tab.FallbackHttpUrl = null;
            }
            core.Navigate(target);
        }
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

    private bool HandlePasswordWebMessage(BrowserTab tab, CoreWebView2 core, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!PasswordAssistant.TryNormalizeOrigin(e.Source, out var sourceOrigin)) return false;

        string message;
        try { message = e.TryGetWebMessageAsString(); }
        catch { return false; }
        if (string.IsNullOrWhiteSpace(message) || !message.StartsWith("password:", StringComparison.Ordinal))
            return false;

        try
        {
            using var document = JsonDocument.Parse(message["password:".Length..]);
            var root = document.RootElement;
            var action = root.TryGetProperty("action", out var actionElement) ? actionElement.GetString() : null;
            var requestedOrigin = root.TryGetProperty("origin", out var originElement) ? originElement.GetString() : null;
            if (!PasswordAssistant.OriginsEqual(sourceOrigin, requestedOrigin)) return true;

            string Read(string name, int maximum)
            {
                if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
                    return string.Empty;
                var text = value.GetString() ?? string.Empty;
                return text.Length <= maximum ? text : text[..maximum];
            }

            if (action == "lookup")
            {
                var accounts = _passwordVault.FindAccountsForOrigin(sourceOrigin);
                core.PostWebMessageAsString("password:accounts:" + JsonSerializer.Serialize(new { origin = sourceOrigin, accounts }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                return true;
            }

            if (action == "save")
            {
                var username = Read("username", 1024).Trim();
                var password = Read("password", 4096);
                var site = Read("site", 512);
                if (password.Length == 0) return true;

                var key = tab.Id + "|" + sourceOrigin + "|" + username;
                if (!tab.PasswordPromptKeys.Add(key)) return true;

                void AskToSave()
                {
                    if (IsDisposed || tab.View.IsDisposed) return;
                    var exists = _passwordVault.FindAccountsForOrigin(sourceOrigin)
                        .Any(account => account.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
                    var title = exists ? "Обновить сохранённый пароль?" : "Сохранить пароль?";
                    var prompt = $"Сохранить учётные данные для {new Uri(sourceOrigin).Host}?\n\nЛогин: {username}\n\nПароль будет зашифрован средствами Windows DPAPI и останется на этом компьютере.";
                    var answer = MessageBox.Show(this, prompt, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (answer != DialogResult.Yes) return;
                    try
                    {
                        if (_passwordVault.SaveOrUpdate(sourceOrigin, site, username, password))
                        {
                            _passwordSidebar?.RefreshEmbedded();
                            var accounts = _passwordVault.FindAccountsForOrigin(sourceOrigin);
                            core.PostWebMessageAsString("password:accounts:" + JsonSerializer.Serialize(new { origin = sourceOrigin, accounts }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                        }
                    }
                    catch
                    {
                        MessageBox.Show(this, "Не удалось сохранить пароль в защищённом хранилище.",
                            "Пароли", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }

                if (IsHandleCreated && InvokeRequired) BeginInvoke(new Action(AskToSave));
                else AskToSave();
                return true;
            }

            if (action == "fill")
            {
                var id = Read("id", 80);
                var saved = _passwordVault.FindForOrigin(id, sourceOrigin);
                if (saved is null) return true;
                var answer = MessageBox.Show(this,
                    $"Заполнить логин и пароль для {new Uri(sourceOrigin).Host}?\n\nЛогин: {saved.Username}\n\nФорма не будет отправлена автоматически.",
                    "Автозаполнение пароля", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes && !tab.View.IsDisposed && tab.View.CoreWebView2 == core)
                {
                    core.PostWebMessageAsString("password:fill:" + JsonSerializer.Serialize(new
                    {
                        origin = sourceOrigin,
                        username = saved.Username,
                        password = saved.Password
                    }));
                }
                return true;
            }
        }
        catch
        {
            // Invalid or stale password messages are ignored and never written to logs.
            return true;
        }

        return true;
    }

    /// <summary>Internal pages loaded with NavigateToString send their search here. No custom scheme is used.</summary>
    private void OnWebMessageReceived(BrowserTab tab, CoreWebView2 core, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (HandlePasswordWebMessage(tab, core, e)) return;

        // Internal pages are loaded with NavigateToString: their source is about:blank or a data:text/html URL.
        if (!string.IsNullOrEmpty(e.Source) &&
            !e.Source.StartsWith("about:", StringComparison.OrdinalIgnoreCase) &&
            !e.Source.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)) return;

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

        if (message == "history:clear")
        {
            _historyStore.Clear();
            if (tab.View.CoreWebView2 is { } historyCore) ShowHistoryPage(tab, historyCore);
            return;
        }
        const string historyOpenPrefix = "history:open:";
        if (message.StartsWith(historyOpenPrefix, StringComparison.Ordinal))
        {
            try
            {
                var targetUrl = Uri.UnescapeDataString(message[historyOpenPrefix.Length..]);
                if (Uri.TryCreate(targetUrl, UriKind.Absolute, out var targetUri) &&
                    (targetUri.Scheme == Uri.UriSchemeHttp || targetUri.Scheme == Uri.UriSchemeHttps))
                {
                    tab.IsHistory = false;
                    core.Navigate(targetUri.AbsoluteUri);
                }
            }
            catch { }
            return;
        }

        if (message == "workspace:open")
        {
            OpenWorkspaceFor(tab, core);
            return;
        }
        if (message == "workspace:home")
        {
            ReturnFromWorkspace(tab, core);
            return;
        }
        const string workspaceActivatePrefix = "workspace:activate:";
        if (message.StartsWith(workspaceActivatePrefix, StringComparison.Ordinal))
        {
            var id = message[workspaceActivatePrefix.Length..];
            var target = _tabs.FirstOrDefault(item => item.Id == id && item != tab);
            if (target is not null) SelectTab(target);
            return;
        }
        if (message == "workspace:previous")
        {
            var previous = _tabs.FirstOrDefault(item => item.Id == _lastNonWorkspaceTabId && item != tab && !item.IsWorkspace)
                ?? _tabs.LastOrDefault(item => item != tab && !item.IsWorkspace);
            if (previous is not null) SelectTab(previous);
            else ShowStartPage(tab, core);
            return;
        }
        const string workspaceClosePrefix = "workspace:close:";
        if (message.StartsWith(workspaceClosePrefix, StringComparison.Ordinal))
        {
            var id = message[workspaceClosePrefix.Length..];
            var target = _tabs.FirstOrDefault(item => item.Id == id && item != tab);
            if (target is not null) CloseTab(target);
            return;
        }
        const string workspaceCloseSelectedPrefix = "workspace:close-selected:";
        if (message.StartsWith(workspaceCloseSelectedPrefix, StringComparison.Ordinal))
        {
            try
            {
                var ids = JsonSerializer.Deserialize<HashSet<string>>(message[workspaceCloseSelectedPrefix.Length..]);
                if (ids is not null)
                {
                    var targets = _tabs.Where(item => item != tab && ids.Contains(item.Id)).ToArray();
                    foreach (var target in targets) CloseTab(target, deferWorkspaceRefresh: true);
                    if (targets.Length > 0 && _active is { IsWorkspace: true } workspace &&
                        workspace.View.CoreWebView2 is { } workspaceCore)
                        ShowWorkspacePage(workspace, workspaceCore);
                }
            }
            catch { }
            return;
        }
        if (message == "workspace:close-all")
        {
            foreach (var target in _tabs.Where(item => item != tab && !item.IsWorkspace).ToArray())
                CloseTab(target);
            return;
        }
        const string workspaceSavePrefix = "workspace:layout:";
        if (message.StartsWith(workspaceSavePrefix, StringComparison.Ordinal))
        {
            try
            {
                var layouts = JsonSerializer.Deserialize<List<WorkspaceTabLayout>>(message[workspaceSavePrefix.Length..], new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (layouts is not null)
                {
                    var state = _workspaceStore.Load();
                    state.Tabs = layouts;
                    _workspaceStore.Save(state);
                    var groupOrderChanged = false;
                    foreach (var layout in layouts)
                    {
                        var sourceTab = _tabs.FirstOrDefault(item => item.Id == layout.Id);
                        if (sourceTab is null) continue;
                        var nextGroup = string.IsNullOrWhiteSpace(layout.Group) ? "Без группы" : layout.Group;
                        if (!string.Equals(sourceTab.Group, nextGroup, StringComparison.Ordinal))
                        {
                            sourceTab.Group = nextGroup;
                            groupOrderChanged = true;
                        }
                        StyleTab(sourceTab, sourceTab == _active);
                    }
                    if (groupOrderChanged) ReorderTabsByGroup();
                }
            }
            catch { }
            return;
        }
        if (message.StartsWith("downloads:", StringComparison.Ordinal))
        {
            HandleDownloadsMessage(core, message);
            return;
        }

        if (message == "quicklinks:pick-image")
        {
            PickQuickLinkImage(core);
            return;
        }
        const string quickLinksSavePrefix = "quicklinks:save:";
        if (message.StartsWith(quickLinksSavePrefix, StringComparison.Ordinal))
        {
            SaveQuickLinks(message[quickLinksSavePrefix.Length..]);
            ShowStartPage(tab, core);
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

    private static Button MakeSidebarButton(string text, Action action)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, Height = 32, FlatStyle = FlatStyle.Flat,
            ForeColor = Color.FromArgb(230, 232, 242), BackColor = Color.FromArgb(38, 42, 57),
            Font = new Font("Segoe UI", 8.5f), Margin = new Padding(2, 1, 2, 1), Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        button.Click += (_, _) => action();
        return button;
    }

    private void LayoutToolSidebar()
    {
        if (_sidebarHost.IsDisposed || _content.IsDisposed) return;
        // Dock.Left already keeps the host full height. Only clamp the width to the free room.
        var limit = Math.Max(SidebarMinWidth, _content.ClientSize.Width - _toolRail.Width - SidebarMinBrowserWidth);
        if (_sidebarHost.Width > limit) _sidebarHost.Width = limit;
    }

    private int ClampSidebarWidth(int width)
    {
        var limit = Math.Max(SidebarMinWidth, _content.ClientSize.Width - _toolRail.Width - SidebarMinBrowserWidth);
        return Math.Clamp(width, SidebarMinWidth, limit);
    }

    private void StartSidebarAnimation(int target)
    {
        _sidebarSlideTarget = target;
        _sidebarAnimationStartWidth = _sidebarHost.Width;
        _sidebarAnimationStart = Environment.TickCount64;
        _sidebarSlideTimer.Stop();
        _sidebarSlideTimer.Start();
    }

    private void OpenToolSidebar()
    {
        var target = ClampSidebarWidth(_sidebarPreferredWidth);
        if (_sidebarHost.Visible && _rightSidebar.Visible && _sidebarSlideTarget == target && _sidebarHost.Width == target) return;
        _sidebarHost.Visible = true;
        _rightSidebar.Visible = true;
        if (_sidebarHost.Width <= 0) _sidebarHost.Width = 1;
        StartSidebarAnimation(target);
    }

    private void AnimateToolSidebar()
    {
        if (_sidebarHost.IsDisposed || _rightSidebar.IsDisposed) { _sidebarSlideTimer.Stop(); return; }
        var target = _sidebarSlideTarget;
        var elapsed = Math.Max(0, Environment.TickCount64 - _sidebarAnimationStart);
        const double durationMs = 190d;
        var progress = Math.Clamp(elapsed / durationMs, 0d, 1d);
        // Cubic ease-out starts immediately, then settles without the old stepwise width jumps.
        var eased = 1d - Math.Pow(1d - progress, 3d);
        var next = (int)Math.Round(_sidebarAnimationStartWidth +
            (target - _sidebarAnimationStartWidth) * eased);

        if (_sidebarHost.Width != next)
            _sidebarHost.Width = Math.Max(0, next);

        if (progress >= 1d)
        {
            _sidebarHost.Width = target;
            _sidebarSlideTimer.Stop();
            if (target == 0)
            {
                _rightSidebar.Visible = false;
                _sidebarHost.Visible = false;
                _content.PerformLayout();
            }
        }
    }

    private void ShowSidebarHome()
    {
        _sidebarHome.Visible = true;
        _assistantSidebarView.Visible = false;
        _downloadsSidebarView.Visible = false;
        if (_passwordSidebar is not null) _passwordSidebar.Visible = false;
        if (_extensionsPanel is not null) _extensionsPanel.Visible = false;
        OpenToolSidebar();
    }

    private void ShowToolPanel(Control selected)
    {
        _downloadsPopup.Visible = false;
        _downloadsPopupTimer.Stop();
        _sidebarHome.Visible = false;
        _assistantSidebarView.Visible = false;
        _downloadsSidebarView.Visible = false;
        if (_passwordSidebar is not null) _passwordSidebar.Visible = false;
        if (_extensionsPanel is not null) _extensionsPanel.Visible = false;
        selected.Visible = true;
        selected.BringToFront();
        OpenToolSidebar();
        _sidebarHeader.BringToFront();
        _sidebarGrip.BringToFront();
    }

    private void HideSidebar()
    {
        _assistantSidebarView.Visible = false;
        _downloadsSidebarView.Visible = false;
        if (_passwordSidebar is not null) _passwordSidebar.Visible = false;
        if (_extensionsPanel is not null) _extensionsPanel.Visible = false;
        if (_sidebarHost.Visible) StartSidebarAnimation(0);
    }

    private async Task ShowAssistantSidebarAsync()
    {
        ShowToolPanel(_assistantSidebarView);
        if (_assistantSidebarReady) return;
        try
        {
            await _assistantSidebarView.EnsureCoreWebView2Async(await GetEnvironmentAsync(_settings));
            var core = _assistantSidebarView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.IsStatusBarEnabled = false;
            if (!_assistantSidebarEventsAttached)
            {
                core.ServerCertificateErrorDetected += (_, e) =>
                    e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
                core.NavigationCompleted += (_, e) =>
                {
                    _assistantSidebarReady = e.IsSuccess;
                    if (!e.IsSuccess && !IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (!IsDisposed)
                                MessageBox.Show(this,
                                    $"ChatGPT не загрузился через HTTPS. Ошибка WebView2: {DescribeWebError(e.WebErrorStatus)} Проверьте DoH и сертификат соединения.",
                                    "ChatGPT", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }));
                    }
                };
                _assistantSidebarEventsAttached = true;
            }
            core.Navigate("https://chatgpt.com/");
        }
        catch (Exception ex)
        {
            _assistantSidebarReady = false;
            _assistantSidebarView.Visible = false;
            _sidebarHome.Visible = true;
            MessageBox.Show(this, "Не удалось открыть ChatGPT: " + ex.Message,
                "Инструменты", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task ShowExtensionsWindowAsync()
    {
        if (_extensionsWindow is not null && !_extensionsWindow.IsDisposed)
        {
            if (_extensionsWindow.WindowState == FormWindowState.Minimized)
                _extensionsWindow.WindowState = FormWindowState.Normal;
            _extensionsWindow.Activate();
            return;
        }

        var panel = new BrowserExtensionsPanel(
            () => _active?.View.CoreWebView2 ?? _tabs.FirstOrDefault(item => item.View.CoreWebView2 is not null)?.View.CoreWebView2,
            _settings.Theme)
        {
            Dock = DockStyle.Fill
        };
        var window = new Form
        {
            Text = "Расширения",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimizeBox = true,
            MaximizeBox = true,
            ShowInTaskbar = false,
            MinimumSize = new Size(620, 440),
            ClientSize = new Size(860, 620),
            Padding = new Padding(10),
            BackColor = GlassTheme.Get(_settings.Theme).Page,
            Font = new Font("Segoe UI", 9.5f)
        };
        window.Shown += (_, _) => ApplyRoundedWindowCorners(window);
        window.Controls.Add(panel);
        _extensionsWindow = window;
        window.FormClosed += (_, _) =>
        {
            if (ReferenceEquals(_extensionsWindow, window)) _extensionsWindow = null;
            panel.Dispose();
        };
        window.Show(this);
        await panel.RefreshAsync();
    }

    private void ShowPasswordsSidebar()
    {
        if (_passwordSidebar is null || !string.Equals(_passwordSidebarTheme, _settings.Theme, StringComparison.Ordinal))
        {
            if (_passwordSidebar is not null)
            {
                _sidebarContent.Controls.Remove(_passwordSidebar);
                _passwordSidebar.Dispose();
            }
            _passwordSidebar = new PasswordManagerForm(_settings.Theme, embedded: true)
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None,
                Dock = DockStyle.Fill,
                TopMost = false
            };
            _passwordSidebarTheme = _settings.Theme;
            _sidebarContent.Controls.Add(_passwordSidebar);
        }

        ShowToolPanel(_passwordSidebar);
        _passwordSidebar.RefreshEmbedded();
        if (!_passwordSidebar.Visible) _passwordSidebar.Show();
        _passwordSidebar.BringToFront();
        _sidebarHeader.BringToFront();
        _sidebarGrip.BringToFront();
    }

    private async Task ShowDownloadsSidebarAsync()
    {
        ShowToolPanel(_downloadsSidebarView);
        if (_downloadsSidebarReady) return;
        try
        {
            await _downloadsSidebarView.EnsureCoreWebView2Async(await GetEnvironmentAsync(_settings));
            var core = _downloadsSidebarView.CoreWebView2;
            DownloadManager.Instance.Attach(core);
            core.Settings.IsStatusBarEnabled = false;
            core.WebMessageReceived += (_, e) =>
            {
                try { HandleDownloadsMessage(core, e.TryGetWebMessageAsString()); }
                catch { }
            };
            var palette = ThemePalette.FromPalette(GlassTheme.Get(_settings.Theme),
                GlassTheme.IsDark(_settings.Theme) ? ThemeKind.Dark : ThemeKind.Light);
            core.NavigateToString(DownloadsPage.Html(palette));
            _downloadsSidebarReady = true;
        }
        catch (Exception ex)
        {
            _downloadsSidebarView.Visible = false;
            _sidebarHome.Visible = true;
            MessageBox.Show(this, "Не удалось открыть загрузки: " + ex.Message,
                "Инструменты", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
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

    private void BuildDownloadsPopup()
    {
        _downloadsPopup.Size = new Size(360, 330);
        _downloadsPopup.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _downloadsPopupTitle.Dock = DockStyle.None;
        _downloadsPopupTitle.SetBounds(12, 8, 294, 30);
        _downloadsPopupClose.Size = new Size(28, 28);
        _downloadsPopupClose.Location = new Point(318, 7);
        _downloadsPopupClose.Click += (_, _) => { _downloadsPopup.Visible = false; _downloadsPopupTimer.Stop(); };
        _downloadsPopupList.Dock = DockStyle.None;
        _downloadsPopupList.SetBounds(10, 48, 338, 218);
        _downloadsPopupAll.Size = new Size(338, 34);
        _downloadsPopupAll.Location = new Point(10, 284);
        _downloadsPopupAll.Click += (_, _) => { _downloadsPopup.Visible = false; _downloadsPopupTimer.Stop(); OpenDownloads(); };
        _downloadsPopup.Controls.Add(_downloadsPopupList);
        _downloadsPopup.Controls.Add(_downloadsPopupTitle);
        _downloadsPopup.Controls.Add(_downloadsPopupClose);
        _downloadsPopup.Controls.Add(_downloadsPopupAll);
        _content.Controls.Add(_downloadsPopup);
    }

    private void ToggleDownloadsPopup()
    {
        if (_downloadsPopup.Visible)
        {
            _downloadsPopup.Visible = false;
            _downloadsPopupTimer.Stop();
            return;
        }
        _downloadsPopupFingerprint = "\0";
        RefreshDownloadsPopup();
        _downloadsPopup.Location = new Point(Math.Max(8, _content.ClientSize.Width - _downloadsPopup.Width - 14), 12);
        _downloadsPopup.Visible = true;
        _downloadsPopupTimer.Start();
        _downloadsPopup.BringToFront();
    }

    private void RefreshDownloadsPopup()
    {
        var palette = GlassTheme.Get(_settings.Theme);
        _downloadsPopup.BackColor = palette.Surface;
        _downloadsPopup.FillTop = GlassButton.Blend(palette.Surface, palette.Glass, .25f);
        _downloadsPopup.FillBottom = GlassButton.Blend(palette.Surface, palette.Chrome, .20f);
        _downloadsPopup.BorderColor = palette.Border;
        _downloadsPopup.OutsideColor = _content.BackColor;
        _downloadsPopup.Invalidate();
        _downloadsPopupTitle.ForeColor = palette.Text;
        if (_downloadsPopupClose is GlassButton close)
        {
            close.FillTop = palette.Surface;
            close.FillBottom = palette.Surface;
            close.BackColor = palette.Surface;
            close.ForeColor = palette.Text;
        }
        if (_downloadsPopupAll is GlassButton all)
        {
            all.FillTop = palette.Accent;
            all.FillBottom = palette.Accent;
            all.BackColor = palette.Accent;
            all.ForeColor = Color.White;
        }

        var items = DownloadManager.Instance.Snapshot()
            .OrderByDescending(item => item.StartedAt)
            .Take(5)
            .ToList();
        var fingerprint = string.Join("|", items.Select(item => $"{item.Id}:{item.State}:{item.ReceivedBytes}:{item.TotalBytes}"));
        if (fingerprint == _downloadsPopupFingerprint) return;
        _downloadsPopupFingerprint = fingerprint;
        _downloadsPopupList.Controls.Clear();
        if (items.Count == 0)
        {
            _downloadsPopupList.Controls.Add(new Label
            {
                Text = "Загрузок пока нет",
                Width = 318,
                Height = 54,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = palette.Muted,
                BackColor = Color.Transparent
            });
            return;
        }

        foreach (var item in items)
        {
            var row = new GlassCard
            {
                Width = 318,
                Height = 56,
                Radius = 13,
                FillTop = GlassButton.Blend(palette.Surface, palette.Glass, .30f),
                FillBottom = GlassButton.Blend(palette.Surface, palette.Chrome, .16f),
                BorderColor = palette.Border,
                OutsideColor = palette.Surface,
                BackColor = palette.Surface,
                Margin = new Padding(0, 0, 0, 7),
                Padding = new Padding(8, 4, 4, 4)
            };
            var name = new Label
            {
                Text = item.FileName,
                Location = new Point(4, 4),
                Size = new Size(224, 20),
                AutoEllipsis = true,
                ForeColor = palette.Text,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI Semibold", 8.5f)
            };
            var statusText = item.State switch
            {
                DownloadManager.StateCompleted => "Завершено",
                DownloadManager.StateInProgress => item.TotalBytes > 0
                    ? $"{Math.Clamp(item.ReceivedBytes * 100d / item.TotalBytes, 0, 100):0}% · Загружается"
                    : "Загружается",
                DownloadManager.StateInterrupted => "Прервано",
                DownloadManager.StateCancelled => "Отменено",
                _ => item.State
            };
            var status = new Label
            {
                Text = statusText,
                Location = new Point(4, 26),
                Size = new Size(224, 18),
                AutoEllipsis = true,
                ForeColor = palette.Muted,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 8f)
            };
            var open = MakeButton(item.State == DownloadManager.StateCompleted ? "Открыть" : "Папка", "Открыть загрузку");
            open.Size = new Size(72, 30);
            open.Location = new Point(236, 10);
            open.Font = new Font("Segoe UI", 8f);
            open.Click += (_, _) =>
            {
                var error = item.State == DownloadManager.StateCompleted
                    ? DownloadManager.Instance.OpenFile(item.Id)
                    : DownloadManager.Instance.OpenFolder(item.Id);
                if (error is not null)
                    MessageBox.Show(this, error, "Загрузки", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshDownloadsPopup();
            };
            row.Controls.Add(name);
            row.Controls.Add(status);
            row.Controls.Add(open);
            _downloadsPopupList.Controls.Add(row);
        }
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
            SearchQueryStore.Add(value);
            _historyStore.Add(SearchEngines.Yandex(value).AbsoluteUri, "Поиск: " + value);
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
        SearchQueryStore.Add(value);
        _historyStore.Add(SearchBackend.SearchUri(value).AbsoluteUri, "Поиск: " + value);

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

    /// <summary>Single entry point for entering the workspace, used by the page router and the form keys.</summary>
    private void OpenWorkspaceFor(BrowserTab tab, CoreWebView2 core)
    {
        if (tab.IsWorkspace && tab.WorkspaceLoaded) return;
        if (tab.View.IsDisposed) return;
        try { ShowWorkspacePage(tab, core); }
        catch (Exception ex) { tab.WorkspaceLoaded = false; System.Diagnostics.Debug.WriteLine("workspace open failed: " + ex.Message); }
    }

    /// <summary>Single entry point for returning to the start page from the workspace.</summary>
    private void ReturnFromWorkspace(BrowserTab tab, CoreWebView2 core)
    {
        if (!tab.IsWorkspace) return;
        ShowStartPage(tab, core);
        tab.Title = "Новая вкладка";
        UpdateTabLabel(tab);
        if (_active == tab) SetAddress(string.Empty);
        ScheduleSessionSave();
    }

    private void GoHome()
    {
        if (_active?.View.CoreWebView2 is { } core)
        {
            _active.Url = string.Empty;
            _active.IsDownloads = false;
            _active.WorkspaceLoaded = false;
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

    private void CloseTab(BrowserTab tab, bool deferWorkspaceRefresh = false)
    {
        var index = _tabs.IndexOf(tab);
        if (index < 0) return;
        var wasActive = _active == tab;
        _tabs.Remove(tab);
        if (_dragTab == tab || _draggedTabs.Contains(tab)) { _dragTab = null; _draggingTab = false; _tabDetached = false; _dragSlots = Array.Empty<int>(); _dragSlotCounts = Array.Empty<int>(); _draggedTabs.Clear(); _draggedOffsets.Clear(); }
        if (_resizeTab == tab) _resizeTab = null;
        _browserHost.Controls.Remove(tab.View);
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
        if (!deferWorkspaceRefresh && _active is { IsWorkspace: true } workspace &&
            workspace.View.CoreWebView2 is { } workspaceCore)
            ShowWorkspacePage(workspace, workspaceCore);
        ScheduleSessionSave();
    }

    private async Task CloseAllTabsAsync()
    {
        foreach (var tab in _tabs.ToArray())
        {
            _browserHost.Controls.Remove(tab.View);
            _tabStrip.Controls.Remove(tab.Button);
            tab.View.Dispose();
            tab.Button.Image?.Dispose();
            tab.Button.Dispose();
        }
        foreach (var tab in _closingTabs.ToArray()) FinishClosingTab(tab);
        _tabs.Clear();
        _dragTab = null;
        _resizeTab = null;
        _dragSlots = Array.Empty<int>();
        _dragSlotCounts = Array.Empty<int>();
        _draggedTabs.Clear();
        _draggedOffsets.Clear();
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
                    Id = tab.Id,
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
            // Build tab shells immediately, then initialize WebView2 instances in a bounded queue.
            var restoreTasks = tabs.Select(item =>
                item.Downloads
                    ? CreateTabAsync(null, true, item.Id)
                    : CreateTabAsync(string.IsNullOrWhiteSpace(item.Url) ? null : item.Url, false, item.Id))
                .ToArray();
            await Task.WhenAll(restoreTasks);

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
