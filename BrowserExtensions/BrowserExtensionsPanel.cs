using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Browser;

internal sealed class BrowserExtensionsPanel : UserControl
{
    private readonly Func<CoreWebView2?> _getCore;
    private readonly Panel _header = new() { Dock = DockStyle.Top, Height = 126, Padding = new Padding(14, 12, 14, 8) };
    private readonly Label _title = new() { Text = "Расширения", Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI Semibold", 15f), AutoEllipsis = true };
    private readonly Label _description = new()
    {
        Text = "Дополнения для сайтов и интерфейса браузера. Поддерживаются распакованные расширения Chromium.",
        Dock = DockStyle.Top, Height = 44, Font = new Font("Segoe UI", 8.5f), AutoEllipsis = true
    };
    private readonly FlowLayoutPanel _actions = new()
    {
        Dock = DockStyle.Bottom, Height = 38, WrapContents = false, FlowDirection = FlowDirection.LeftToRight
    };
    private readonly Button _install = new() { Text = "Добавить", Width = 104, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
    private readonly Button _refresh = new() { Text = "Обновить", Width = 96, Height = 32, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
    private readonly Label _status = new() { Dock = DockStyle.Top, Height = 30, Padding = new Padding(14, 6, 8, 4), AutoEllipsis = true };
    private readonly FlowLayoutPanel _list = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        AutoScroll = true, Padding = new Padding(10, 6, 10, 12)
    };
    private string _theme;

    public BrowserExtensionsPanel(Func<CoreWebView2?> getCore, string theme)
    {
        _getCore = getCore;
        _theme = theme;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        _header.Controls.Add(_actions);
        _header.Controls.Add(_description);
        _header.Controls.Add(_title);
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
        _title.ForeColor = palette.Text;
        _title.BackColor = Color.Transparent;
        _description.ForeColor = palette.Muted;
        _description.BackColor = Color.Transparent;
        _status.ForeColor = palette.Muted;
        _status.BackColor = palette.Page;
        _list.BackColor = palette.Page;
        foreach (var button in new[] { _install, _refresh })
        {
            button.BackColor = palette.Surface;
            button.ForeColor = palette.Text;
            button.FlatAppearance.BorderColor = palette.Border;
            button.FlatAppearance.MouseOverBackColor = palette.Hover;
        }
        foreach (Control row in _list.Controls)
        {
            row.BackColor = palette.Surface;
            foreach (Control child in row.Controls)
            {
                if (child is Label label) label.ForeColor = label.Name == "extension-id" ? palette.Muted : palette.Text;
                if (child is CheckBox checkBox) checkBox.ForeColor = palette.Text;
                if (child is Button button)
                {
                    button.BackColor = palette.Chrome;
                    button.ForeColor = palette.Text;
                    button.FlatAppearance.BorderColor = palette.Border;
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
                _status.Text = "Расширений пока нет. Нажмите «Добавить».";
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
        var row = new Panel
        {
            Width = Math.Max(190, ClientSize.Width - 24), Height = 82,
            Margin = new Padding(0, 0, 0, 8), Padding = new Padding(10, 8, 8, 6),
            BackColor = palette.Surface
        };
        var name = new Label
        {
            Text = extension.Name, Location = new Point(8, 5),
            Size = new Size(Math.Max(110, row.Width - 30), 24), AutoEllipsis = true,
            Font = new Font("Segoe UI Semibold", 9.5f), ForeColor = palette.Text, BackColor = Color.Transparent
        };
        var id = new Label
        {
            Name = "extension-id", Text = extension.Id, Location = new Point(8, 30),
            Size = new Size(Math.Max(110, row.Width - 30), 18), AutoEllipsis = true,
            Font = new Font("Segoe UI", 7.5f), ForeColor = palette.Muted, BackColor = Color.Transparent
        };
        var toggle = new CheckBox
        {
            Text = extension.IsEnabled ? "Включено" : "Выключено",
            Checked = extension.IsEnabled, AutoSize = true, Location = new Point(8, 53),
            Font = new Font("Segoe UI", 8f), ForeColor = palette.Text, BackColor = Color.Transparent
        };
        var remove = new Button
        {
            Text = "Удалить", Size = new Size(72, 26),
            Location = new Point(Math.Max(105, row.Width - 82), 49),
            FlatStyle = FlatStyle.Flat, BackColor = palette.Chrome, ForeColor = palette.Text,
            Font = new Font("Segoe UI", 8f), Cursor = Cursors.Hand
        };
        remove.FlatAppearance.BorderColor = palette.Border;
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
            if (control is not Panel row) continue;
            row.Width = width;
            foreach (Control child in row.Controls)
            {
                if (child is Label label)
                    label.Width = Math.Max(100, width - 28);
                else if (child is Button button)
                    button.Left = Math.Max(112, width - button.Width - 12);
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
            MessageBox.Show(this,
                "В выбранной папке нет manifest.json. Выберите именно папку расширения, а не ZIP-архив и не родительскую папку.",
                "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var core = _getCore();
        if (core is null)
        {
            MessageBox.Show(this, "WebView2 ещё не готов. Откройте обычную вкладку и повторите установку.",
                "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _install.Enabled = false;
        _status.Text = "Устанавливаем расширение…";
        try
        {
            var installed = await core.Profile.AddBrowserExtensionAsync(path);
            _status.Text = $"Добавлено: {installed.Name}";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _status.Text = "Не удалось установить расширение.";
            MessageBox.Show(this,
                "WebView2 устанавливает расширения из распакованных папок Chromium. Проверьте manifest.json и совместимость дополнения.\n\n" + ex.Message,
                "Расширения", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { _install.Enabled = true; }
    }
}
