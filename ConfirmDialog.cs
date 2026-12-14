using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Browser;

/// <summary>A small themed question box. Used for actions that can not be undone.</summary>
internal sealed class ConfirmDialog : Form
{
    private readonly GlassPalette _palette;
    private readonly string _message;
    private readonly Button _confirm;
    private readonly Button _cancel;

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private ConfirmDialog(string theme, string title, string message, string confirmText, string cancelText)
    {
        _palette = GlassTheme.Get(theme);
        _message = message;

        Text = title;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        ClientSize = new Size(440, 186);
        Font = new Font("Segoe UI", 9.5f);
        DoubleBuffered = true;
        BackColor = _palette.Window;

        var heading = new Label
        {
            Text = title,
            AutoSize = true,
            Location = new Point(26, 24),
            Font = new Font("Segoe UI Semibold", 13f),
            ForeColor = _palette.Text,
            BackColor = Color.Transparent,
        };
        var body = new Label
        {
            Text = message,
            Location = new Point(26, 60),
            Size = new Size(ClientSize.Width - 52, 52),
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = _palette.Muted,
            BackColor = Color.Transparent,
        };
        _confirm = MakeButton(confirmText, true);
        _cancel = MakeButton(cancelText, false);
        _confirm.SetBounds(ClientSize.Width - 26 - 148, 126, 148, 38);
        _cancel.SetBounds(ClientSize.Width - 26 - 148 - 8 - 120, 126, 120, 38);
        _confirm.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.Add(heading);
        Controls.Add(body);
        Controls.Add(_confirm);
        Controls.Add(_cancel);

        // The dialog has no caption bar, so the card itself moves the window.
        foreach (Control control in new Control[] { this, heading, body })
        {
            control.MouseDown += (_, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };
        }

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); }
        };
        Shown += (_, _) => { GlassTheme.ApplyBackdrop(this); _cancel.Focus(); };
    }

    public static bool Ask(IWin32Window? owner, string theme, string title, string message, string confirmText, string cancelText)
    {
        using var dialog = new ConfirmDialog(theme, title, message, confirmText, cancelText);
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }

    private Button MakeButton(string text, bool primary)
    {
        var button = new GlassButton
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 9.5f),
            CornerRadius = 11,
            Cursor = Cursors.Hand,
            TabStop = false,
            FillTop = primary ? _palette.Accent : _palette.Surface,
            FillBottom = primary ? ControlPaint.Dark(_palette.Accent, .06f) : _palette.Surface,
            BorderColor = primary ? _palette.Accent : _palette.Border,
            ForeColor = primary ? Color.White : _palette.Text,
            BackColor = _palette.Window,
        };
        return button;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width < 8 || ClientSize.Height < 8) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(_palette.Window);

        var bounds = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
        const float radius = 18f;
        var d = radius * 2f;
        using var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        using (var fill = new LinearGradientBrush(bounds, _palette.Window, _palette.Page, LinearGradientMode.Vertical))
            g.FillPath(fill, path);
        using (var pen = new Pen(_palette.Border, 1f))
            g.DrawPath(pen, path);
        using (var gloss = new Pen(Color.FromArgb(30, 255, 255, 255), 1f))
            g.DrawLine(gloss, 20, 1.5f, Width - 20, 1.5f);
    }
}
