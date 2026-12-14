using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using Browser.Settings;

namespace Browser.Theming;

/// <summary>
/// Preview card for the settings dialog. It is drawn completely with GDI+ on an opaque background:
/// no Control.Region, no layered transparency and no parent panel behind rounded corners, so the
/// corners cannot turn black. Anti-aliasing blends the arc with the actual parent color.
/// </summary>
public sealed class ThemePreviewControl : Control
{
    private bool _selected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ThemeKind Kind { get; set; } = ThemeKind.Dark;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Invalidate();
        }
    }

    public ThemePreviewControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = new Size(330, 176);
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var palette = ThemePalette.For(Kind);
        var g = e.Graphics;
        Gfx.Prepare(g);
        g.Clear(Parent?.BackColor ?? palette.Surface);

        var card = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var path = Gfx.RoundedRect(card, 14))
        using (var fill = new SolidBrush(palette.Surface))
        using (var border = new Pen(Selected ? palette.Accent : palette.Border, Selected ? 2f : 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        var inner = Rectangle.Inflate(card, -10, -10);

        // Mini tab strip.
        var tabArea = new Rectangle(inner.X, inner.Y, inner.Width, 22);
        using (var strip = new SolidBrush(palette.Chrome))
        using (var stripPath = Gfx.RoundedRect(tabArea, 7))
            g.FillPath(strip, stripPath);

        DrawMiniTab(g, palette, new Rectangle(tabArea.X + 5, tabArea.Y + 4, 62, 14), true);
        DrawMiniTab(g, palette, new Rectangle(tabArea.X + 72, tabArea.Y + 4, 52, 14), false);
        DrawMiniTab(g, palette, new Rectangle(tabArea.X + 129, tabArea.Y + 4, 40, 14), false);

        // Mini address bar.
        var address = new Rectangle(inner.X, inner.Y + 29, inner.Width, 22);
        using (var path = Gfx.RoundedRect(address, 8))
        using (var fill = new SolidBrush(palette.AddressFrame))
        using (var border = new Pen(palette.Border, 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }
        using (var accent = new SolidBrush(palette.Accent))
            g.FillEllipse(accent, address.X + 7, address.Y + 8, 6, 6);
        using (var dot = new SolidBrush(palette.Muted))
        {
            g.FillRectangle(dot, address.X + 19, address.Y + 10, 76, 3);
            g.FillRectangle(dot, address.X + 101, address.Y + 10, 34, 3);
        }

        // Mini page content with two cards.
        var page = new Rectangle(inner.X, inner.Y + 58, inner.Width, inner.Bottom - inner.Y - 58 - 24);
        using (var path = Gfx.RoundedRect(page, 9))
        using (var fill = new SolidBrush(palette.ContentBack))
            g.FillPath(fill, path);

        var tileWidth = (page.Width - 24) / 2;
        DrawTile(g, palette, new Rectangle(page.X + 8, page.Y + 8, tileWidth, page.Height - 16));
        DrawTile(g, palette, new Rectangle(page.X + 16 + tileWidth, page.Y + 8, tileWidth, page.Height - 16));

        // Label.
        using var font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        TextRenderer.DrawText(g, Kind == ThemeKind.Dark ? "Тёмная тема" : "Светлая тема",
            font, new Rectangle(10, Height - 22, 150, 18), palette.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        if (Selected)
        {
            var check = new Rectangle(Width - 34, 12, 20, 20);
            using var fill = new SolidBrush(palette.Accent);
            g.FillEllipse(fill, check);
            using var pen = new Pen(Color.White, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLines(pen, new[]
            {
                new Point(check.X + 5, check.Y + 10),
                new Point(check.X + 9, check.Y + 14),
                new Point(check.X + 15, check.Y + 6),
            });
        }
    }

    private static void DrawMiniTab(Graphics g, ThemePalette palette, Rectangle bounds, bool active)
    {
        using var path = Gfx.RoundedRect(bounds, 5);
        using var fill = new SolidBrush(active ? palette.ActiveTab : palette.Hover);
        g.FillPath(fill, path);
        using var dot = new SolidBrush(active ? palette.Accent : palette.Muted);
        g.FillEllipse(dot, bounds.X + 4, bounds.Y + 5, 4, 4);
        using var line = new SolidBrush(active ? palette.Text : palette.Muted);
        g.FillRectangle(line, bounds.X + 12, bounds.Y + 6, Math.Max(8, bounds.Width - 18), 2);
    }

    private static void DrawTile(Graphics g, ThemePalette palette, Rectangle bounds)
    {
        using var path = Gfx.RoundedRect(bounds, 7);
        using var fill = new SolidBrush(palette.SurfaceAlt);
        using var border = new Pen(palette.Border, 1f);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
        using var line = new SolidBrush(palette.Muted);
        g.FillRectangle(line, bounds.X + 8, bounds.Y + 9, Math.Max(10, bounds.Width - 26), 3);
        g.FillRectangle(line, bounds.X + 8, bounds.Y + 16, Math.Max(8, bounds.Width - 40), 3);
        using var accent = new SolidBrush(palette.Accent);
        g.FillEllipse(accent, bounds.X + 8, bounds.Bottom - 18, 8, 8);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }
}
