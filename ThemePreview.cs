using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace Browser;

/// <summary>
/// A small live model of the PacketStauzer window. It uses the same GlassPalette as the real chrome,
/// so a theme preview can not show something that the browser does not draw.
/// </summary>
internal sealed class ThemePreview : Control
{
    private string _theme = "Тёмная";

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Theme
    {
        get => _theme;
        set
        {
            if (_theme == value) return;
            _theme = value;
            Invalidate();
        }
    }

    public ThemePreview()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        // The preview sits on a rounded settings card. Clipping its own window to the same
        // curve removes the square plate that used to show around the rounded model.
        Resize += (_, _) => UiGeometry.ApplyRoundedRegion(this, UiRadius.Shell);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // The settings card behind this model is a flat Surface fill, so we paint the same
        // colour here. A transparent background is not allowed on a plain Control: it throws.
        if (Width < 1 || Height < 1) return;
        e.Graphics.Clear(GlassTheme.Get(_theme).Surface);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 24 || Height < 18) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;

        var palette = GlassTheme.Get(_theme);
        var outer = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
        using var card = Rounded(outer, 14f);
        using (var fill = new LinearGradientBrush(outer, palette.Window, palette.Page, LinearGradientMode.Vertical))
            g.FillPath(fill, card);
        using (var pen = new Pen(palette.Border, 1f))
            g.DrawPath(pen, card);

        var inner = new RectangleF(outer.X + 5f, outer.Y + 5f, outer.Width - 10f, outer.Height - 10f);
        var clip = g.Clip;
        g.SetClip(inner, CombineMode.Intersect);
        try
        {
            var topHeight = Math.Max(14f, inner.Height * 0.22f);
            var addressHeight = Math.Max(15f, inner.Height * 0.24f);
            using (var topBar = new SolidBrush(palette.Chrome))
                g.FillRectangle(topBar, inner.X, inner.Y, inner.Width, topHeight);

            // Tabs: one active, one idle.
            var tabWidth = Math.Max(18f, inner.Width * 0.28f);
            var tabHeight = topHeight - 6f;
            DrawPill(g, new RectangleF(inner.X + 5f, inner.Y + 3f, tabWidth, tabHeight), palette.ActiveTab, palette.Border);
            DrawPill(g, new RectangleF(inner.X + 8f + tabWidth, inner.Y + 3f, tabWidth, tabHeight), palette.Glass, palette.Chrome);

            // Address row: navigation dots, address field, downloads glyph.
            var rowY = inner.Y + topHeight;
            using (var row = new SolidBrush(palette.Chrome))
                g.FillRectangle(row, inner.X, rowY, inner.Width, addressHeight);
            var buttonSize = Math.Max(6f, addressHeight * 0.42f);
            var dotY = rowY + (addressHeight - buttonSize) / 2f;
            for (var i = 0; i < 4; i++)
                DrawPill(g, new RectangleF(inner.X + 6f + i * (buttonSize + 4f), dotY, buttonSize, buttonSize), palette.Glass, Color.Transparent);

            var fieldX = inner.X + 6f + 4f * (buttonSize + 4f) + 4f;
            var fieldWidth = inner.Width - (fieldX - inner.X) - 6f - buttonSize - 6f;
            var fieldY = rowY + (addressHeight - Math.Max(8f, addressHeight * 0.56f)) / 2f;
            var fieldHeight = Math.Max(8f, addressHeight * 0.56f);
            DrawPill(g, new RectangleF(fieldX, fieldY, fieldWidth, fieldHeight), palette.Input, palette.Border);
            DrawPill(g, new RectangleF(inner.X + inner.Width - 6f - buttonSize, dotY, buttonSize, buttonSize), palette.Glass, Color.Transparent);

            // Page area with two cards and a progress line.
            var pageY = rowY + addressHeight;
            using (var page = new SolidBrush(palette.Page))
                g.FillRectangle(page, inner.X, pageY, inner.Width, inner.Bottom - pageY);
            var contentTop = pageY + 7f;
            var contentWidth = inner.Width - 12f;
            var cardHeight = Math.Max(12f, (inner.Bottom - contentTop - 14f) * 0.52f);
            DrawPill(g, new RectangleF(inner.X + 6f, contentTop, contentWidth, cardHeight), palette.Surface, palette.Border);
            DrawPill(g, new RectangleF(inner.X + 6f, contentTop + cardHeight + 5f, contentWidth * 0.62f, cardHeight * 0.62f), palette.Surface, palette.Border);

            var barY = contentTop + cardHeight + 5f + cardHeight * 0.62f + 6f;
            var barWidth = contentWidth * 0.82f;
            var barHeight = Math.Max(4f, inner.Height * 0.035f);
            if (barY + barHeight < inner.Bottom - 3f)
            {
                DrawPill(g, new RectangleF(inner.X + 6f, barY, barWidth, barHeight), palette.Glass, palette.Border);
                DrawPill(g, new RectangleF(inner.X + 6f, barY, barWidth * 0.58f, barHeight), palette.Accent, Color.Transparent);
            }
        }
        finally
        {
            g.Clip = clip;
        }
    }

    private static void DrawPill(Graphics g, RectangleF bounds, Color fill, Color border)
    {
        if (bounds.Width <= 1f || bounds.Height <= 1f) return;
        var radius = Math.Min(bounds.Height / 2f, 6f);
        using var path = Rounded(bounds, radius);
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);
        if (border.A > 0)
        {
            using var pen = new Pen(border, 1f);
            g.DrawPath(pen, path);
        }
    }

    private static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        var d = Math.Max(2f, Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height)));
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
