using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using Browser.Settings;

namespace Browser.Theming;

/// <summary>
/// Owner-drawn tab. Rounded corners are anti-aliased paths on an opaque strip background,
/// not a Region, so tab corners stay smooth in both themes.
/// </summary>
public sealed class TabButton : Button
{
    private bool _hovered;
    private bool _selected;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ThemePalette Palette { get; set; } = ThemePalette.For(ThemeKind.Dark);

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

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Hovered
    {
        get => _hovered;
        set
        {
            if (_hovered == value) return;
            _hovered = value;
            Invalidate();
        }
    }

    public TabButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Gfx.Prepare(g);
        g.Clear(Parent?.BackColor ?? Palette.Chrome);

        var bounds = new Rectangle(1, 2, Width - 3, Height - 5);
        if (bounds.Width <= 2 || bounds.Height <= 2) return;
        using var path = Gfx.RoundedRect(bounds, 8);
        using var fill = new SolidBrush(Selected ? Palette.ActiveTab : Hovered ? Palette.Hover : Palette.Chrome);
        g.FillPath(fill, path);
        if (Selected)
        {
            using var border = new Pen(Palette.Border, 1f);
            g.DrawPath(border, path);
        }

        var left = 9;
        if (Image is not null)
        {
            var top = (Height - 16) / 2;
            g.DrawImage(Image, new Rectangle(left, top, 16, 16));
            left += 21;
        }

        var textBounds = new Rectangle(left, 0, Math.Max(0, Width - left - 8), Height);
        TextRenderer.DrawText(g, Text, Font, textBounds,
            Selected ? Palette.Text : Palette.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Hovered = true;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Hovered = false;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }
}
