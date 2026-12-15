using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace Browser;

/// <summary>
/// A small live model of the PacketStauzer window. Every surface is drawn inside one rounded
/// path, so no square plate or leftover strip can appear around the preview.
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
        // The control region follows the same curve as the outer path it paints.
        Resize += (_, _) => UiGeometry.ApplyRoundedRegion(this, UiRadius.Shell);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Everything is painted in OnPaint inside the clipped rounded region.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 24 || Height < 18) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.Clear(GlassTheme.Get(_theme).Surface);

        var palette = GlassTheme.Get(_theme);
        var outer = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
        using var card = UiGeometry.Rounded(outer, UiRadius.Shell);
        using (var fill = new SolidBrush(palette.Surface))
            g.FillPath(fill, card);

        var inner = new RectangleF(outer.X + 4f, outer.Y + 4f, outer.Width - 8f, outer.Height - 8f);
        using var innerPath = UiGeometry.Rounded(inner, UiRadius.Shell - 3);
        var saved = g.Save();
        g.SetClip(innerPath, CombineMode.Replace);
        try
        {
            var topHeight = Math.Max(14f, inner.Height * 0.24f);
            var addressHeight = Math.Max(15f, inner.Height * 0.24f);
            using (var topBar = new SolidBrush(palette.Chrome))
                g.FillRectangle(topBar, inner.X, inner.Y, inner.Width, topHeight);

            // Tabs: one active, one idle, same top-rounded shape as the real strip.
            var tabWidth = Math.Max(18f, inner.Width * 0.27f);
            var tabHeight = topHeight - 5f;
            using (var active = new SolidBrush(palette.ActiveTab))
            using (var activePath = UiGeometry.Rounded(new RectangleF(inner.X + 5f, inner.Y + 3f, tabWidth, tabHeight + 4f), 5f, 5f, 0, 0))
                g.FillPath(active, activePath);
            using (var idle = new SolidBrush(palette.Glass))
            using (var idlePath = UiGeometry.Rounded(new RectangleF(inner.X + 9f + tabWidth, inner.Y + 3f, tabWidth, tabHeight + 4f), 5f, 5f, 0, 0))
                g.FillPath(idle, idlePath);

            // Address row: navigation dots, address field, downloads glyph.
            var rowY = inner.Y + topHeight;
            using (var row = new SolidBrush(palette.ToolbarEnd))
                g.FillRectangle(row, inner.X, rowY, inner.Width, addressHeight);
            var buttonSize = Math.Max(6f, addressHeight * 0.42f);
            var dotY = rowY + (addressHeight - buttonSize) / 2f;
            for (var i = 0; i < 4; i++)
                DrawPill(g, new RectangleF(inner.X + 6f + i * (buttonSize + 4f), dotY, buttonSize, buttonSize), palette.Glass, Color.Transparent);

            var fieldX = inner.X + 6f + 4f * (buttonSize + 4f) + 4f;
            var fieldWidth = inner.Width - (fieldX - inner.X) - 6f - buttonSize - 6f;
            var fieldHeight = Math.Max(8f, addressHeight * 0.56f);
            var fieldY = rowY + (addressHeight - fieldHeight) / 2f;
            DrawPill(g, new RectangleF(fieldX, fieldY, fieldWidth, fieldHeight), palette.Input, palette.Border);
            DrawPill(g, new RectangleF(inner.X + inner.Width - 6f - buttonSize, dotY, buttonSize, buttonSize), palette.Glass, Color.Transparent);

            // Page area with two cards and a progress line. It ends inside the same clipped path.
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
            g.Restore(saved);
        }

        // One outline, drawn last, so no inner surface can cut through it.
        using var border = new Pen(palette.Border, 1f);
        g.DrawPath(border, card);
    }

    private static void DrawPill(Graphics g, RectangleF bounds, Color fill, Color border)
    {
        if (bounds.Width <= 1f || bounds.Height <= 1f) return;
        var radius = Math.Min(bounds.Height / 2f, 6f);
        using var path = UiGeometry.Rounded(bounds, radius);
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);
        if (border.A > 0)
        {
            using var pen = new Pen(border, 1f);
            g.DrawPath(pen, path);
        }
    }
}
