using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Browser;

internal sealed class BrowserExtensionsPanel : UserControl
{
    private sealed class RoundedSurface : Panel
    {
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 16;
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = Color.Transparent;

        public RoundedSurface()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
            if (Width < 2 || Height < 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using var path = UiGeometry.Rounded(new RectangleF(.5f, .5f, Width - 1f, Height - 1f), CornerRadius);
            using var brush = new SolidBrush(BackColor);
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2 || BorderColor.A == 0) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = UiGeometry.Rounded(new RectangleF(.5f, .5f, Width - 1f, Height - 1f), CornerRadius);
            using var pen = new Pen(BorderColor, 1f);
            e.Graphics.DrawPath(pen, path);
        }
    }

    private sealed class RoundedActionButton : Button
    {
        private bool _hovered;
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color BorderColor { get; set; } = Color.Transparent;
        [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int CornerRadius { get; set; } = 9;

        public RoundedActionButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Parent?.BackColor ?? BackColor);
            var bounds = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
            using var path = UiGeometry.Rounded(bounds, CornerRadius);
            var fill = !Enabled ? ControlPaint.Dark(BackColor, .04f) : _hovered ? ControlPaint.Light(BackColor, .07f) : BackColor;
            using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
            if (BorderColor.A > 0)
            {
                using var pen = new Pen(BorderColor, 1f);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    private readonly Func<CoreWebView2?> _getCore;
    private readonly RoundedSurface _header = new() { Dock = DockStyle.Top, Height = 126, CornerRadius = 18, Padding = new Padding(16, 12, 14, 8) };
    private readonly PictureBox _headerIcon = new() { Size = new Size(38, 38), Location = new Point(16, 16), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
    private readonly Label _title = new() { Text = "Расширения", Location = new Point(64, 13), Size = new Size(500, 28), Font = new Font("Segoe UI Semibold", 15f), AutoEllipsis = true, BackColor = Color.Transparent };
    private readonly Label _description = new()
    {
        Text = "Дополнения для сайтов и интерфейса браузера. Поддерживаются распакованные расширения Chromium.",
        Location = new Point(64, 43), Size = new Size(690, 36), Font = new Font("Segoe UI", 8.5f), AutoEllipsis = true, BackColor = Color.Transparent
    };
    private readonly FlowLayoutPanel _actions = new()
    {
        Dock = DockStyle.Bottom, Height = 38, WrapContents = false, FlowDirection = FlowDirection.LeftToRight,
        BackColor = Color.Transparent, Padding = new Padding(62, 0, 0, 0)
    };
    private readonly RoundedActionButton _install = new() { Text = "Добавить расширение", Width = 164, Height = 32, CornerRadius = 10, Font = new Font("Segoe UI Semibold", 8.5f) };
    private readonly RoundedActionButton _refresh = new() { Text = "Обновить список", Width = 142, Height = 32, CornerRadius = 10, Font = new Font("Segoe UI", 8.5f) };
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 34, Padding = new Padding(5, 9, 8, 4), AutoEllipsis = true };
    private readonly FlowLayoutPanel _list = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        AutoScroll = true, Padding = new Padding(4, 8, 10, 12), BackColor = Color.Transparent
    };
    private string _theme;

    public BrowserExtensionsPanel(Func<CoreWebView2?> getCore, string theme)
    {
        _getCore = getCore;
        _theme = theme;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Padding = new Padding(14, 12, 14, 12);
        _header.Controls.Add(_headerIcon);
        _header.Controls.Add(_description);
        _header.Controls.Add(_title);
        _header.Controls.Add(_actions);
        _actions.Controls.Add(_install);
        _actions.Controls.Add(_refresh);
        Controls.Add(_list);
        Controls.Add(_status);
        Controls.Add(_header);
        _install.Click += async (_, _) => await InstallAsync();
        _refresh.Click += async (_, _) => await RefreshAsync();
        ClientSizeChanged += (_, _) => ResizeRows();
        ApplyTheme(theme);
    }

    public void ApplyTheme(string theme)
    {
        _theme = theme;
        var palette = GlassTheme.Get(theme);
        BackColor = palette.Page;
        _header.BackColor = palette.Surface;
        _header.BorderColor = palette.Border;
        _headerIcon.Image = IconAssets.Get("extensions", theme, 32);
        _title.ForeColor = palette.Text;
        _description.ForeColor = palette.Muted;
        _status.ForeColor = palette.Muted;
        _list.BackColor = Color.Transparent;
        foreach (var button in new[] { _install, _refresh })
        {
            button.BackColor = button == _install ? palette.Accent : palette.Chrome;
            button.ForeColor = button == _install ? Color.White : palette.Text;
            button.BorderColor = button == _install ? Color.Transparent : palette.Border;
            button.Invalidate();
        }
        foreach (Control row in _list.Controls)
        {
            if (row is RoundedSurface surface)
            {
                surface.BackColor = palette.Surface;
                surface.BorderColor = palette.Border;
            }
            foreach (Control child in row.Controls)
            {
                if (child is Label label) label.ForeColor = label.Name == "extension-id" ? palette.Muted : palette.Text;
                if (child is CheckBox checkBox) checkBox.ForeColor = palette.Text;
                if (child is RoundedActionButton button)
                {
                    button.BackColor = palette.Chrome;
                    button.ForeColor = palette.Text;
                    button.BorderColor = palette.Border;
                    button.Invalidate();
                }
            }
        }
        Invalidate(true);
    }

    public async Task RefreshAsync()
    {
        var core = _getCore();
        if (core is null)
        {
            _status.Text = "Сначала дождитесь загрузки хотя бы одной вкладки.";
            return;
        }
        _install.Enabled = false;
        _refresh.Enabled = false;
        _status.Text = "Получаем список расширений…";
        _list.SuspendLayout();
        _list.Controls.Clear();
        try
        {
            var extensions = await core.Profile.GetBrowserExtensionsAsync();
            if (extensions.Count == 0)
            {
                _status.Text = "Расширений пока нет. Нажмите «Добавить расширение».";
                return;
            }
            _status.Text = $"Установлено расширений: {extensions.Count}";
            foreach (var extension in extensions.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
                _list.Controls.Add(BuildRow(extension));
            ResizeRows();
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось получить список расширений.";
            MessageBox.Show(this, ex.Message, "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _list.ResumeLayout(true);
            _install.Enabled = true;
            _refresh.Enabled = true;
        }
    }

    private Control BuildRow(CoreWebView2BrowserExtension extension)
    {
        var palette = GlassTheme.Get(_theme);
        var row = new RoundedSurface
        {
            Width = Math.Max(220, _list.ClientSize.Width - 30), Height = 94, CornerRadius = 14,
            Margin = new Padding(0, 0, 0, 9), Padding = new Padding(14, 8, 12, 6),
            BackColor = palette.Surface, BorderColor = palette.Border
        };
        var name = new Label
        {
            Text = extension.Name, Location = new Point(12, 8),
            Size = new Size(Math.Max(120, row.Width - 32), 23), AutoEllipsis = true,
            Font = new Font("Segoe UI Semibold", 9.5f), ForeColor = palette.Text, BackColor = Color.Transparent
        };
        var id = new Label
        {
            Name = "extension-id", Text = extension.Id, Location = new Point(12, 32),
            Size = new Size(Math.Max(120, row.Width - 32), 17), AutoEllipsis = true,
            Font = new Font("Segoe UI", 7.5f), ForeColor = palette.Muted, BackColor = Color.Transparent
        };
        var toggle = new CheckBox
        {
            Text = extension.IsEnabled ? "Включено" : "Выключено",
            Checked = extension.IsEnabled, AutoSize = true, Location = new Point(12, 59),
            Font = new Font("Segoe UI", 8f), ForeColor = palette.Text, BackColor = Color.Transparent
        };
        var remove = new RoundedActionButton
        {
            Text = "Удалить", Size = new Size(82, 28), Location = new Point(Math.Max(120, row.Width - 98), 55),
            CornerRadius = 9, BackColor = palette.Chrome, ForeColor = palette.Text,
            Font = new Font("Segoe UI", 8f), BorderColor = palette.Border
        };
        var changing = false;
        toggle.CheckedChanged += async (_, _) =>
        {
            if (changing) return;
            toggle.Enabled = false;
            try
            {
                await extension.EnableAsync(toggle.Checked);
                toggle.Text = toggle.Checked ? "Включено" : "Выключено";
            }
            catch (Exception ex)
            {
                changing = true;
                toggle.Checked = extension.IsEnabled;
                toggle.Text = toggle.Checked ? "Включено" : "Выключено";
                changing = false;
                MessageBox.Show(this, ex.Message, "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { toggle.Enabled = true; }
        };
        remove.Click += async (_, _) =>
        {
            if (MessageBox.Show(this, $"Удалить расширение «{extension.Name}»?", "Расширения",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            remove.Enabled = false;
            try
            {
                await extension.RemoveAsync();
                await RefreshAsync();
            }
            catch (Exception ex)
            {
                remove.Enabled = true;
                MessageBox.Show(this, ex.Message, "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        row.Controls.Add(name);
        row.Controls.Add(id);
        row.Controls.Add(toggle);
        row.Controls.Add(remove);
        return row;
    }

    private void ResizeRows()
    {
        if (_list.IsDisposed) return;
        var width = Math.Max(220, _list.ClientSize.Width - _list.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth - 8);
        foreach (Control control in _list.Controls)
        {
            if (control is not RoundedSurface row) continue;
            row.Width = width;
            foreach (Control child in row.Controls)
            {
                if (child is Label label)
                    label.Width = Math.Max(100, width - 32);
                else if (child is RoundedActionButton button)
                    button.Left = Math.Max(120, width - button.Width - 18);
            }
        }
    }

    private async Task InstallAsync()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Выберите папку распакованного расширения Chromium, в которой находится manifest.json.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var path = dialog.SelectedPath;
        if (!File.Exists(Path.Combine(path, "manifest.json")))
        {
            MessageBox.Show(this, "В выбранной папке нет manifest.json.", "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var core = _getCore();
        if (core is null) return;
        _install.Enabled = false;
        try
        {
            var installed = await core.Profile.AddBrowserExtensionAsync(path);
            _status.Text = $"Добавлено: {installed.Name}";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось установить расширение.";
            MessageBox.Show(this, ex.Message, "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { _install.Enabled = true; }
    }
}
