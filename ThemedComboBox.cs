using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace Browser;

/// <summary>A buffered tab strip that always paints its own theme surface, avoiding stale system-colour bands.</summary>
internal sealed class BrowserTabStrip : FlowLayoutPanel
{
    public BrowserTabStrip()
    {
        DoubleBuffered = true;
        BorderStyle = BorderStyle.None;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(BackColor);
}

/// <summary>Owner-drawn combo box chrome. The native white dropdown button is painted over with the active palette.</summary>
internal sealed class ThemedComboBox : ComboBox
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FieldColor { get; set; } = Color.FromArgb(37, 39, 53);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TextColor { get; set; } = Color.White;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(78, 77, 101);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get; set; } = Color.FromArgb(66, 62, 88);

    public ThemedComboBox()
    {
        FlatStyle = FlatStyle.Flat;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 27;
        IntegralHeight = false;
        DropDownHeight = 220;
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x000F || m.Msg == 0x0005 || m.Msg == 0x0014)
            PaintDropdownChrome();
    }

    private void PaintDropdownChrome()
    {
        if (!IsHandleCreated || IsDisposed || ClientSize.Width < 24 || ClientSize.Height < 8) return;
        try
        {
            using var g = Graphics.FromHwnd(Handle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var width = Math.Min(28, ClientSize.Width / 3);
            var left = ClientSize.Width - width - 1;
            var hover = Enabled && (DroppedDown || ClientRectangle.Contains(PointToClient(Cursor.Position)));
            using (var fill = new SolidBrush(hover ? HoverColor : FieldColor))
                g.FillRectangle(fill, left, 1, width, ClientSize.Height - 2);
            using (var separator = new Pen(BorderColor, 1f))
                g.DrawLine(separator, left, 5, left, ClientSize.Height - 6);
            using (var border = new Pen(BorderColor, 1f))
                g.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            var cx = left + width / 2f;
            var cy = ClientSize.Height / 2f + (DroppedDown ? -1f : 1f);
            using var arrow = new Pen(TextColor, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            if (DroppedDown)
            {
                g.DrawLine(arrow, cx - 4f, cy + 2f, cx, cy - 2f);
                g.DrawLine(arrow, cx, cy - 2f, cx + 4f, cy + 2f);
            }
            else
            {
                g.DrawLine(arrow, cx - 4f, cy - 2f, cx, cy + 2f);
                g.DrawLine(arrow, cx, cy + 2f, cx + 4f, cy - 2f);
            }
        }
        catch
        {
            // Native combo painting remains the fallback if the handle is being recreated.
        }
    }
}
