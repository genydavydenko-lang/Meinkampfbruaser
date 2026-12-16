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

/// <summary>
/// The information card of the current connection. It explains what the engine reported and,
/// for a certificate error only, offers an explicit way to continue at the user's own risk.
/// </summary>
internal sealed class SecurityInfoDialog : Form
{
    private readonly GlassPalette _palette;
    private readonly Button _close;
    private readonly Button? _continue;

    public bool ContinueAnyway { get; private set; }

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private SecurityInfoDialog(string theme, ConnectionSecurity state, string url, string note, bool canContinue, bool recorded)
    {
        _palette = GlassTheme.Get(theme);
        var dark = GlassTheme.IsDark(theme);
        var accent = state switch
        {
            ConnectionSecurity.Secure => dark ? Color.FromArgb(112, 209, 148) : Color.FromArgb(31, 138, 76),
            ConnectionSecurity.Connecting => _palette.Muted,
            ConnectionSecurity.CertificateError or ConnectionSecurity.ConnectionFailed => dark ? Color.FromArgb(255, 138, 128) : Color.FromArgb(191, 60, 48),
            _ => _palette.Muted,
        };
        var heading = state switch
        {
            ConnectionSecurity.Secure => "Соединение защищено",
            ConnectionSecurity.Connecting => "Проверяется защищённое соединение",
            ConnectionSecurity.Insecure => "Соединение не защищено",
            ConnectionSecurity.CertificateError => recorded ? "Соединение разрешено в этой сессии" : "Сертификат сайта не прошёл проверку",
            ConnectionSecurity.ConnectionFailed => "Не удалось установить соединение",
            _ => "Внутренняя страница браузера",
        };

        Text = "Безопасность соединения";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        ClientSize = new Size(540, 268);
        Font = new Font("Segoe UI", 9.5f);
        DoubleBuffered = true;
        BackColor = _palette.Window;

        var icon = new SecurityBadge
        {
            State = state,
            SecureColor = dark ? Color.FromArgb(112, 209, 148) : Color.FromArgb(31, 138, 76),
            MutedColor = _palette.Muted,
            ErrorColor = dark ? Color.FromArgb(255, 138, 128) : Color.FromArgb(191, 60, 48),
            BackColor = _palette.Window,
            Location = new Point(24, 24),
            Size = new Size(32, 32),
            Cursor = Cursors.Default,
            Enabled = false,
        };
        var title = new Label
        {
            Text = heading,
            AutoSize = false,
            Location = new Point(66, 22),
            Size = new Size(ClientSize.Width - 90, 26),
            Font = new Font("Segoe UI Semibold", 12.5f),
            ForeColor = accent,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
        };
        var address = new Label
        {
            Text = string.IsNullOrWhiteSpace(url) ? "—" : url,
            AutoSize = false,
            Location = new Point(66, 50),
            Size = new Size(ClientSize.Width - 90, 20),
            Font = new Font("Segoe UI", 9f),
            ForeColor = _palette.Muted,
            BackColor = Color.Transparent,
            AutoEllipsis = true,
        };
        var body = new Label
        {
            Text = note,
            AutoSize = false,
            Location = new Point(26, 86),
            Size = new Size(ClientSize.Width - 52, 96),
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = _palette.Text,
            BackColor = Color.Transparent,
        };

        _close = MakeButton("Закрыть", true, _palette.Accent);
        _close.SetBounds(ClientSize.Width - 26 - 132, ClientSize.Height - 26 - 38, 132, 38);
        _close.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(_close);

        if (canContinue)
        {
            _continue = MakeButton("Всё равно перейти", false, dark ? Color.FromArgb(255, 138, 128) : Color.FromArgb(191, 60, 48));
            _continue.SetBounds(26, ClientSize.Height - 26 - 38, 186, 38);
            _continue.Click += (_, _) => { ContinueAnyway = true; DialogResult = DialogResult.OK; Close(); };
            Controls.Add(_continue);
        }

        Controls.Add(icon);
        Controls.Add(title);
        Controls.Add(address);
        Controls.Add(body);

        foreach (Control control in new Control[] { this, title, address, body })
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
            if (e.KeyCode is Keys.Escape or Keys.Enter) { DialogResult = DialogResult.Cancel; Close(); }
        };
        Shown += (_, _) => { GlassTheme.ApplyBackdrop(this); _close.Focus(); };
    }

    public static bool ShowInfo(IWin32Window? owner, string theme, ConnectionSecurity state, string url, string note,
        bool canContinue, bool recorded)
    {
        using var dialog = new SecurityInfoDialog(theme, state, url, note, canContinue, recorded);
        dialog.ShowDialog(owner);
        return dialog.ContinueAnyway;
    }

    private Button MakeButton(string text, bool primary, Color tint)
    {
        return new GlassButton
        {
            Text = text,
            Font = new Font("Segoe UI Semibold", 9.5f),
            CornerRadius = 11,
            Cursor = Cursors.Hand,
            TabStop = false,
            FillTop = primary ? _palette.Accent : _palette.Surface,
            FillBottom = primary ? ControlPaint.Dark(_palette.Accent, .06f) : _palette.Surface,
            BorderColor = primary ? _palette.Accent : tint,
            ForeColor = primary ? Color.White : _palette.Text,
            BackColor = _palette.Window,
        };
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
