using System.Drawing;

namespace Browser;

internal sealed class SettingsForm : Form
{
    private readonly BrowserSettings _settings;
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckBox _doh = new() { Text = "Использовать DNS через HTTPS (DoH)", AutoSize = true };
    private readonly ComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(480, 0), ForeColor = Color.DimGray };

    public SettingsForm(BrowserSettings settings)
    {
        _settings = settings;
        Text = "Настройки браузера";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(560, 500);
        BackColor = Color.FromArgb(27, 29, 36);
        ForeColor = Color.FromArgb(235, 235, 242);
        Font = new Font("Segoe UI", 9.5f);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1,
            RowCount = 5, BackColor = BackColor
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 142));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        Controls.Add(root);

        var heading = new Label
        {
            Text = "Настройки", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 20, FontStyle.Bold),
            ForeColor = Color.FromArgb(190, 166, 255), TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(heading, 0, 0);

        var appearance = CreateSection("ВНЕШНИЙ ВИД");
        _theme.Items.AddRange(new object[] { "Тёмная", "Светлая", "Системная", "Фиолетовая" });
        _theme.SelectedItem = settings.Theme;
        if (_theme.SelectedIndex < 0) _theme.SelectedItem = "Тёмная";
        appearance.Controls.Add(MakeLabel("Тема оформления"));
        appearance.Controls.Add(_theme);
        appearance.Controls.Add(MakeHint("Меняет оформление панели браузера и стартовой страницы."));
        root.Controls.Add(appearance, 0, 1);

        var bypass = CreateSection("ОБХОД БЛОКИРОВОК И DNS");
        _doh.Checked = settings.DohEnabled;
        _provider.Items.AddRange(new object[] { "Cloudflare", "Google", "Quad9" });
        _provider.SelectedItem = settings.DohProvider;
        if (_provider.SelectedIndex < 0) _provider.SelectedItem = "Cloudflare";
        _doh.CheckedChanged += (_, _) => _provider.Enabled = _doh.Checked;
        _provider.Enabled = _doh.Checked;
        bypass.Controls.Add(_doh);
        bypass.Controls.Add(MakeLabel("Провайдер защищённого DNS"));
        bypass.Controls.Add(_provider);
        bypass.Controls.Add(MakeHint("DNS через HTTPS (DoH) шифрует DNS-запросы. Интернет-провайдеру и другим пользователям сети сложнее увидеть, какие домены вы запрашиваете."));
        bypass.Controls.Add(MakeHint("Важно: DoH не скрывает весь трафик и сам по себе не обходит блокировку сайтов по IP-адресу."));
        root.Controls.Add(bypass, 0, 2);

        var general = CreateSection("ПРИВАТНОСТЬ И ОБЩИЕ ПАРАМЕТРЫ");
        general.Controls.Add(MakeHint("Дополнительные параметры появятся здесь в следующих обновлениях."));
        root.Controls.Add(general, 0, 3);

        _status.Text = "Изменения сохраняются на этом компьютере.";
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var save = new Button { Text = "Сохранить", Width = 112, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(119, 88, 190), ForeColor = Color.White, DialogResult = DialogResult.OK };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Тёмная";
            _settings.DohEnabled = _doh.Checked;
            _settings.DohProvider = _provider.SelectedItem?.ToString() ?? "Cloudflare";
            try { _settings.Save(); }
            catch (Exception ex)
            {
                DialogResult = DialogResult.None;
                MessageBox.Show(this, "Не удалось сохранить настройки: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        var cancel = new Button { Text = "Отмена", Width = 92, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(48, 50, 60), ForeColor = ForeColor, DialogResult = DialogResult.Cancel };
        cancel.FlatAppearance.BorderSize = 0;
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);
        footer.Controls.Add(_status);
        root.Controls.Add(footer, 0, 4);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private static FlowLayoutPanel CreateSection(string title)
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = Color.FromArgb(35, 37, 46),
            AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        var header = new Label { Text = title, AutoSize = true, ForeColor = Color.FromArgb(177, 157, 224), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Margin = new Padding(0, 0, 0, 8) };
        panel.Controls.Add(header);
        return panel;
    }

    private static Label MakeLabel(string text) => new()
    {
        Text = text, AutoSize = true, ForeColor = Color.FromArgb(235, 235, 242),
        Margin = new Padding(0, 5, 0, 5)
    };

    private static Label MakeHint(string text) => new()
    {
        Text = text, AutoSize = true, MaximumSize = new Size(470, 0),
        ForeColor = Color.FromArgb(164, 166, 178), Margin = new Padding(0, 7, 0, 8)
    };
}
