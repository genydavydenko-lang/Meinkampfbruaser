using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace Browser;

/// <summary>A buffered panel that always paints its own theme surface, avoiding stale system-colour bands.</summary>
internal sealed class BufferedPanel : Panel
{
    public BufferedPanel()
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

/// <summary>The rounded address capsule. The text box sits inside it, so the corners stay clean.</summary>
internal sealed class AddressField : Panel
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = Color.FromArgb(37, 39, 53);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(78, 77, 101);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color AccentColor { get; set; } = Color.FromArgb(179, 157, 255);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 17;

    private bool _active;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsActive
    {
        get => _active;
        set
        {
            if (_active == value) return;
            _active = value;
            Invalidate();
        }
    }

    public AddressField()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // A solid parent color is used, so no gradient seam can appear around the capsule.
        e.Graphics.Clear(Parent?.BackColor ?? BackColor);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width < 8 || ClientSize.Height < 8) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var bounds = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
        var radius = Math.Max(2f, Math.Min(CornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f));
        using var path = Rounded(bounds, radius);
        using (var fill = new SolidBrush(FillColor))
            g.FillPath(fill, path);
        using (var pen = new Pen(_active ? AccentColor : BorderColor, 1f))
            g.DrawPath(pen, path);

        // A single quiet highlight along the top edge gives depth without noise.
        using (var gloss = new Pen(Color.FromArgb(_active ? 46 : 24, 255, 255, 255), 1f))
            g.DrawLine(gloss, bounds.X + radius + 2f, 1.5f, bounds.Right - radius - 2f, 1.5f);
    }

    internal static GraphicsPath Rounded(RectangleF bounds, float radius)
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

/// <summary>
/// One button for the whole app. It fills its area with a single solid colour, so no
/// gradient banding or top stripes can appear on small heights. Hover and press fade smoothly.
/// </summary>
internal class GlassButton : Button
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 12;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillTop { get; set; } = Color.FromArgb(48, 49, 67);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillBottom { get; set; } = Color.FromArgb(48, 49, 67);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(91, 91, 117);
    /// <summary>When true the button keeps no plate at rest and shows only text or icon.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsFlat { get; set; }
    /// <summary>Hover tint for a flat button, for example a red tint on the close button.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverTint { get; set; } = Color.Empty;

    private readonly System.Windows.Forms.Timer _fade = new() { Interval = 16 };
    private float _hover;
    private bool _hovering;
    private bool _pressed;

    public GlassButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        FlatAppearance.MouseOverBackColor = BackColor;
        FlatAppearance.MouseDownBackColor = BackColor;
        FlatAppearance.BorderColor = BackColor;
        UseVisualStyleBackColor = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _fade.Tick += (_, _) => StepFade();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovering = true;
        _fade.Start();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovering = false;
        _pressed = false;
        _fade.Start();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_pressed) { _pressed = false; Invalidate(); }
        base.OnMouseUp(e);
    }

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    // Do not let the native Button renderer paint its themed hot/pressed bands underneath
    // the custom surface. Those stale native pixels were the thin stripes visible on hover.
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var background = Parent is not null && Parent.BackColor.A == 255
            ? Parent.BackColor
            : BackColor;
        using var brush = new SolidBrush(background);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        var clearColor = Parent is not null && Parent.BackColor.A == 255 ? Parent.BackColor : BackColor;
        var g = e.Graphics;
        g.Clear(clearColor);
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var bounds = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
        var radius = Math.Max(2f, Math.Min(CornerRadius, Math.Min(bounds.Width, bounds.Height) / 2f));
        using var path = AddressField.Rounded(bounds, radius);

        var showPlate = !IsFlat || _hovering || _pressed;
        if (showPlate)
        {
            var top = FillTop;
            var bottom = FillBottom;
            if (!Enabled)
            {
                top = Blend(top, clearColor, .55f);
                bottom = Blend(bottom, clearColor, .55f);
            }
            else if (_pressed)
            {
                var tint = HoverTint.IsEmpty ? Color.Black : HoverTint;
                top = Mix(top, tint, .16f);
                bottom = Mix(bottom, tint, .16f);
            }
            else if (_hover > 0.01f)
            {
                var tint = HoverTint.IsEmpty ? Color.White : HoverTint;
                top = Mix(top, tint, .10f * _hover);
                bottom = Mix(bottom, tint, .10f * _hover);
            }
            using var brush = new LinearGradientBrush(bounds, top, bottom, LinearGradientMode.Vertical);
            g.FillPath(brush, path);
        }

        var border = !Enabled ? Blend(BorderColor, clearColor, .45f) : BorderColor;
        if (border.A > 0)
        {
            using var pen = new Pen(border, 1f);
            g.DrawPath(pen, path);
        }

        if (Image is not null)
        {
            var imageSize = new Size(Math.Min(20, Image.Width), Math.Min(20, Image.Height));
            var imageBounds = new Rectangle((ClientSize.Width - imageSize.Width) / 2,
                (ClientSize.Height - imageSize.Height) / 2, imageSize.Width, imageSize.Height);
            g.DrawImage(Image, imageBounds);
        }
        else
        {
            var textColor = Enabled ? ForeColor : Blend(ForeColor, clearColor, .55f);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
                (TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.LeftAndRightPadding : TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(bounds), textColor, flags);
        }
    }

    private void StepFade()
    {
        var target = _hovering ? 1f : 0f;
        var next = _hover + (target - _hover) * .35f;
        if (Math.Abs(next - target) < .02f) next = target;
        if (Math.Abs(next - _hover) < .002f)
        {
            _hover = target;
            _fade.Stop();
            return;
        }
        _hover = next;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _fade.Dispose();
        base.Dispose(disposing);
    }

    internal static Color Blend(Color from, Color to, float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);
        return Color.FromArgb(
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));
    }

    private static Color Mix(Color baseColor, Color tint, float amount) => Blend(baseColor, tint, amount);

    private static int ColorDelta(Color a, Color b) =>
        Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
}

/// <summary>A window caption button: no plate at rest, a soft round hover, no outline.</summary>
internal sealed class WindowChromeButton : GlassButton
{
    public WindowChromeButton()
    {
        IsFlat = true;
        CornerRadius = 9;
        Height = 34;
        Width = 40;
        Cursor = Cursors.Hand;
        TabStop = false;
        UseVisualStyleBackColor = false;
        Font = new Font("Segoe UI", 11f);
    }
}

/// <summary>The "+" that always sits right after the last tab. It is almost invisible at rest.</summary>
internal sealed class TabAddButton : GlassButton
{
    public TabAddButton()
    {
        IsFlat = true;
        CornerRadius = 9;
        Size = new Size(30, 30);
        Margin = new Padding(5, 3, 0, 0);
        Cursor = Cursors.Hand;
        TabStop = false;
        UseVisualStyleBackColor = false;
        AccessibleName = "Новая вкладка";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var c = Enabled ? ForeColor : Color.FromArgb(120, ForeColor);
        using var pen = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var cx = Width / 2f;
        var cy = Height / 2f;
        const float arm = 6f;
        g.DrawLine(pen, cx - arm, cy, cx + arm, cy);
        g.DrawLine(pen, cx, cy - arm, cx, cy + arm);
    }
}

/// <summary>The state the engine reports for the connection of the current page.</summary>
internal enum ConnectionSecurity
{
    /// <summary>Start page, downloads page or another internal page.</summary>
    Internal,
    /// <summary>https with a certificate the engine accepted.</summary>
    Secure,
    /// <summary>Plain http. Never shown as protected.</summary>
    Insecure,
    /// <summary>The engine reported a certificate error for this page.</summary>
    CertificateError,
}

/// <summary>The shield in the address bar. It repeats the engine state; it never makes one up.</summary>
internal sealed class SecurityBadge : Control
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ConnectionSecurity State { get; set; } = ConnectionSecurity.Internal;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color SecureColor { get; set; } = Color.FromArgb(112, 209, 148);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color MutedColor { get; set; } = Color.FromArgb(164, 167, 184);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color ErrorColor { get; set; } = Color.FromArgb(255, 138, 128);

    private bool _hover;

    public SecurityBadge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    private Color Tint => State switch
    {
        ConnectionSecurity.Secure => SecureColor,
        ConnectionSecurity.CertificateError => ErrorColor,
        _ => MutedColor,
    };

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 10 || Height < 10) return;
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var size = Math.Min(Width, Height) - 8f;
        if (size < 8f) return;
        var rect = new RectangleF((Width - size) / 2f, (Height - size) / 2f, size, size);
        var tint = Tint;
        using var shield = Shield(rect);
        using (var fill = new SolidBrush(Color.FromArgb(_hover ? 62 : 34, tint)))
            g.FillPath(fill, shield);
        using (var pen = new Pen(Color.FromArgb(200, tint), 1.4f))
            g.DrawPath(pen, shield);

        var cx = rect.X + rect.Width / 2f;
        var cy = rect.Y + rect.Height * .53f;
        var u = rect.Width / 20f;
        using var ink = new Pen(Color.FromArgb(235, tint), 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var dot = new SolidBrush(Color.FromArgb(235, tint));
        switch (State)
        {
            case ConnectionSecurity.Secure:
                g.DrawLines(ink, new[]
                {
                    new PointF(cx - 4.4f * u, cy),
                    new PointF(cx - 1.4f * u, cy + 3.2f * u),
                    new PointF(cx + 4.4f * u, cy - 3.2f * u),
                });
                break;
            case ConnectionSecurity.CertificateError:
                g.DrawLine(ink, cx, cy - 3.6f * u, cx, cy + 1.2f * u);
                g.FillEllipse(dot, cx - 1.1f * u, cy + 2.6f * u, 2.2f * u, 2.2f * u);
                break;
            case ConnectionSecurity.Insecure:
                g.FillEllipse(dot, cx - 1.1f * u, cy - 4.6f * u, 2.2f * u, 2.2f * u);
                g.DrawLine(ink, cx, cy - 1.2f * u, cx, cy + 3.4f * u);
                break;
        }
    }

    private static GraphicsPath Shield(RectangleF r)
    {
        var w = r.Width;
        var h = r.Height;
        var path = new GraphicsPath();
        path.AddLine(r.Left + w * .5f, r.Top, r.Right - w * .12f, r.Top + h * .18f);
        path.AddBezier(
            r.Right - w * .12f, r.Top + h * .18f,
            r.Right - w * .08f, r.Top + h * .52f,
            r.Right - w * .22f, r.Top + h * .74f,
            r.Left + w * .5f, r.Bottom);
        path.AddBezier(
            r.Left + w * .22f, r.Top + h * .74f,
            r.Left + w * .08f, r.Top + h * .52f,
            r.Left + w * .12f, r.Top + h * .18f,
            r.Left + w * .5f, r.Top);
        path.CloseFigure();
        return path;
    }
}

/// <summary>A small on/off switch that follows the theme.</summary>
internal sealed class ToggleSwitch : Control
{
    private readonly System.Windows.Forms.Timer _animation = new() { Interval = 16 };
    private bool _checked;
    private float _position;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TrackOff { get; set; } = Color.FromArgb(78, 77, 101);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TrackOn { get; set; } = Color.FromArgb(179, 157, 255);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Knob { get; set; } = Color.White;

    public event EventHandler? CheckedChanged;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            _animation.Start();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public ToggleSwitch()
    {
        Size = new Size(48, 26);
        Cursor = Cursors.Hand;
        TabStop = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _position = 0f;
        _animation.Tick += (_, _) =>
        {
            var target = _checked ? 1f : 0f;
            _position += (target - _position) * .4f;
            if (Math.Abs(target - _position) < .02f) { _position = target; _animation.Stop(); }
            Invalidate();
        };
    }

    protected override void OnClick(EventArgs e)
    {
        if (Enabled) Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 12 || Height < 8) return;
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
        using var track = AddressField.Rounded(bounds, bounds.Height / 2f);
        var trackColor = !Enabled ? Blend(TrackOff, Parent?.BackColor ?? BackColor, .5f)
            : GlassButton.Blend(TrackOff, TrackOn, _position);
        using (var brush = new SolidBrush(trackColor))
            g.FillPath(brush, track);

        var knobSize = bounds.Height - 6f;
        var left = bounds.X + 3f + (bounds.Width - knobSize - 6f) * _position;
        using var knob = new SolidBrush(Enabled ? Knob : Color.FromArgb(210, Knob));
        g.FillEllipse(knob, left, bounds.Y + 3f, knobSize, knobSize);
    }

    private static Color Blend(Color a, Color b, float amount) => GlassButton.Blend(a, b, amount);

    protected override void Dispose(bool disposing)
    {
        if (disposing) _animation.Dispose();
        base.Dispose(disposing);
    }
}
