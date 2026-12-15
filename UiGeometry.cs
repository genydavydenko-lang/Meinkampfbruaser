using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace Browser;

/// <summary>
/// One geometry system for the whole shell. Every rounded surface takes its radius
/// from these tokens, so neighbouring corners agree in both themes.
/// </summary>
internal static class UiRadius
{
    /// <summary>Outer window rounding is done by DWM; inner surfaces follow the same curve.</summary>
    public const int Window = 10;
    /// <summary>The browser page surface where it meets the toolbar and the tool rail.</summary>
    public const int Shell = 12;
    /// <summary>Floating side panel and popups.</summary>
    public const int Panel = 14;
    /// <summary>Cards inside settings and lists.</summary>
    public const int Card = 14;
    /// <summary>Tabs, buttons, fields and the address capsule.</summary>
    public const int Control = 10;
    /// <summary>Small badges, close buttons and menu items.</summary>
    public const int Small = 8;
    /// <summary>Tab group contour: tab radius plus the gutter between tabs and contour.</summary>
    public const int Group = Control + 3;
    public const int TabGap = 3;
}

internal static class UiGeometry
{
    public static GraphicsPath Rounded(RectangleF bounds, float radius) =>
        Rounded(bounds, radius, radius, radius, radius);

    /// <summary>Builds a rounded rectangle with independent corner radii (tl, tr, br, bl).</summary>
    public static GraphicsPath Rounded(RectangleF bounds, float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        var limit = Math.Min(bounds.Width, bounds.Height) / 2f;
        topLeft = Math.Clamp(topLeft, 0, limit);
        topRight = Math.Clamp(topRight, 0, limit);
        bottomRight = Math.Clamp(bottomRight, 0, limit);
        bottomLeft = Math.Clamp(bottomLeft, 0, limit);

        if (topLeft > 0) path.AddArc(bounds.X, bounds.Y, topLeft * 2, topLeft * 2, 180, 90);
        else path.AddLine(bounds.Left, bounds.Top, bounds.Left, bounds.Top);

        if (topRight > 0) path.AddArc(bounds.Right - topRight * 2, bounds.Y, topRight * 2, topRight * 2, 270, 90);
        else path.AddLine(bounds.Right, bounds.Top, bounds.Right, bounds.Top);

        if (bottomRight > 0) path.AddArc(bounds.Right - bottomRight * 2, bounds.Bottom - bottomRight * 2, bottomRight * 2, bottomRight * 2, 0, 90);
        else path.AddLine(bounds.Right, bounds.Bottom, bounds.Right, bounds.Bottom);

        if (bottomLeft > 0) path.AddArc(bounds.X, bounds.Bottom - bottomLeft * 2, bottomLeft * 2, bottomLeft * 2, 90, 90);
        else path.AddLine(bounds.Left, bounds.Bottom, bounds.Left, bounds.Bottom);

        path.CloseFigure();
        return path;
    }

    /// <summary>Clips a control (including a WebView2 HWND) to a rounded shape. Call again on resize.</summary>
    public static void ApplyRoundedRegion(Control control, float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        if (control.IsDisposed || control.Width < 2 || control.Height < 2) return;
        var bounds = new RectangleF(0, 0, control.Width, control.Height);
        using var path = Rounded(bounds, topLeft, topRight, bottomRight, bottomLeft);
        var region = new Region(path);
        var old = control.Region;
        control.Region = region;
        old?.Dispose();
    }

    public static void ApplyRoundedRegion(Control control, float radius) =>
        ApplyRoundedRegion(control, radius, radius, radius, radius);

    public static void ClearRegion(Control control)
    {
        if (control.IsDisposed) return;
        var old = control.Region;
        control.Region = null;
        old?.Dispose();
    }
}

/// <summary>
/// Hosts the WebView2 tabs. It paints the shell colour first and then the rounded page
/// surface, so the four corners behind every clipped WebView2 always show the right colour.
/// </summary>
internal sealed class BrowserStage : Panel
{
    private Color _surfaceColor = Color.FromArgb(17, 19, 27);

    public BrowserStage()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color SurfaceColor
    {
        get => _surfaceColor;
        set
        {
            if (_surfaceColor == value) return;
            _surfaceColor = value;
            Invalidate();
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (Width < 2 || Height < 2) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var bounds = new RectangleF(0, 0, Width, Height);
        using var path = UiGeometry.Rounded(bounds, UiRadius.Shell);
        using var brush = new SolidBrush(_surfaceColor);
        e.Graphics.FillPath(brush, path);
    }
}

/// <summary>Flat panel with a single bottom hairline. Used for the side panel header so it
/// never paints a second rounded contour inside the panel card.</summary>
internal sealed class SidebarHeaderPanel : Panel
{
    private Color _lineColor = Color.FromArgb(78, 77, 101);

    public SidebarHeaderPanel()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color LineColor
    {
        get => _lineColor;
        set { if (_lineColor != value) { _lineColor = value; Invalidate(); } }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (Width > 1 && Height > 1)
        {
            using var pen = new Pen(_lineColor);
            e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }
}
