using System.Drawing;

namespace Browser;

internal sealed class SettingsForm : Form
{
    private readonly BrowserSettings _settings;
    private readonly string _originalTheme;
    private readonly bool _originalDoh;
    private readonly string _originalProvider;

    private readonly Color _window = Color.FromArgb(248, 249, 251);
    private readonly Color _sidebar = Color.FromArgb(242, 243, 246);
    private readonly Color _border = Color.FromArgb(222, 225, 231);
    private readonly Color _text = Color.FromArgb(32, 35, 42);
    private readonly Color _muted = Color.FromArgb(103, 109, 120);
    private readonly Color _accent = Color.FromArgb(91, 76, 190);

    private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Button _appearanceNav;
    private readonly Button _privacyNav;
    private readonly Button _aboutNav;
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly CheckBox _doh = new() { Text = "Использовать DNS over HTTPS", AutoSize = true };
    private readonly ComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly Label _dohState = new() { AutoSize = true };

    public SettingsForm(BrowserSettings settings)
    {
        _settings = settings;
        _originalTheme = settings.Theme;
        _originalDoh = settings.DohEnabled;
        _originalProvider = settings.DohProvider;

        Text = "Настройки";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(760, 540);
        ClientSize = new Size(860, 620);
        BackColor = _window;
        ForeColor = _text;
        Font = new Font("Segoe UI", 9.5f);
        ShowInTaskbar = false;

        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 205,
            BackColor = _sidebar,
            Padding = new Padding(12, 16, 12, 12)
        };

        var brand = new Label
        {
            Text = "BROWSER",
            Dock = DockStyle.Top,
            Height = 48,
            Font = new Font("Segoe UI Semibold", 13),
            ForeColor = _accent,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0)
        };

        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 170,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = _sidebar,
            Padding = new Padding(0, 10, 0, 0)
        };

        _appearanceNav = MakeNavButton("Внешний вид");
        _privacyNav = MakeNavButton("Конфиденциальность");
        _aboutNav = MakeNavButton("О браузере");
        nav.Controls.AddRange(new Control[] { _appearanceNav, _privacyNav, _aboutNav });
        sidebar.Controls.Add(nav);
        sidebar.Controls.Add(brand);

        var main = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _window,
            Padding = new Padding(30, 25, 30, 18)
        };
        main.Controls.Add(_pageHost);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 66,
            BackColor = Color.White,
            Padding = new Padding(20, 12, 24, 10)
        };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _border });

        var save = MakeActionButton("Сохранить", true);
        var cancel = MakeActionButton("Отмена", false);
        save.SetBounds(footer.Width - 250, 17, 112, 34);
        cancel.SetBounds(footer.Width - 128, 17, 104, 34);
        footer.Resize += (_, _) =>
        {
            save.Left = footer.ClientSize.Width - 250;
            cancel.Left = footer.ClientSize.Width - 128;
        };
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);

        Controls.Add(main);
        Controls.Add(footer);
        Controls.Add(sidebar);

        _theme.Items.AddRange(new object[] { "Тёмная", "Светлая", "Системная", "Фиолетовая" });
        _theme.SelectedItem = settings.Theme;
        if (_theme.SelectedIndex < 0) _theme.SelectedItem = "Тёмная";

        _provider.Items.AddRange(new object[] { "Cloudflare", "Google", "Quad9" });
        _provider.SelectedItem = settings.DohProvider;
        if (_provider.SelectedIndex < 0) _provider.SelectedItem = "Cloudflare";

        _doh.Checked = settings.DohEnabled;
        _provider.Enabled = _doh.Checked;
        _doh.CheckedChanged += (_, _) =>
        {
            _provider.Enabled = _doh.Checked;
            UpdateDohState();
        };

        _appearanceNav.Click += (_, _) => ShowPage("appearance");
        _privacyNav.Click += (_, _) => ShowPage("privacy");
        _aboutNav.Click += (_, _) => ShowPage("about");

        save.Click += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Тёмная";
            _settings.DohEnabled = _doh.Checked;
            _settings.DohProvider = _provider.SelectedItem?.ToString() ?? "Cloudflare";
            try
            {
                _settings.Save();
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Не удалось сохранить настройки.\n\n" + ex.Message,
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        ShowPage("appearance");
        UpdateDohState();
    }

    private void ShowPage(string page)
    {
        _pageHost.Controls.Clear();
        SetNavState(_appearanceNav, page == "appearance");
        SetNavState(_privacyNav, page == "privacy");
        SetNavState(_aboutNav, page == "about");

        var content = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            BackColor = _window,
            Padding = new Padding(0, 0, 8, 12)
        };
        _pageHost.Controls.Add(content);

        if (page == "appearance")
        {
            AddHeader(content, "Внешний вид", "Настройте внешний вид браузера.");
            var group = MakeGroup("Тема");
            AddSettingRow(group, "Цветовая схема", "Изменяет оформление браузера и стартовой страницы.", _theme);
            content.Controls.Add(group);
        }
        else if (page == "privacy")
        {
            AddHeader(content, "Конфиденциальность", "Управляйте сетевыми настройками и защитой DNS.");
            var group = MakeGroup("Безопасный DNS");
            _doh.ForeColor = _text;
            _doh.Font = new Font("Segoe UI", 9.5f);
            _doh.Margin = new Padding(0, 5, 0, 8);
            group.Controls.Add(_doh);
            AddSettingRow(group, "Поставщик DNS", "Выберите службу, которая будет обрабатывать DNS-запросы.", _provider);
            _dohState.ForeColor = _muted;
            _dohState.MaximumSize = new Size(510, 0);
            _dohState.Margin = new Padding(0, 12, 0, 0);
            group.Controls.Add(_dohState);
            content.Controls.Add(group);

            var note = new Label
            {
                Text = "DNS over HTTPS шифрует DNS-запросы. Эта функция не скрывает IP-адрес и не заменяет VPN.",
                AutoSize = true,
                MaximumSize = new Size(570, 0),
                ForeColor = _muted,
                Font = new Font("Segoe UI", 9),
                Margin = new Padding(2, 2, 2, 0)
            };
            content.Controls.Add(note);
        }
        else
        {
            AddHeader(content, "О браузере", "Сведения о приложении.");
            var group = MakeGroup("Browser");
            group.Controls.Add(new Label
            {
                Text = "Экспериментальный браузер на базе Microsoft Edge WebView2.\nНекоторые функции находятся в разработке.",
                AutoSize = true,
                MaximumSize = new Size(550, 0),
                ForeColor = _muted,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 4, 0, 4)
            });
            content.Controls.Add(group);
        }
    }

    private void AddHeader(Control parent, string title, string subtitle)
    {
        parent.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = _text,
            Font = new Font("Segoe UI Semibold", 21),
            Margin = new Padding(0, 0, 0, 3)
        });
        parent.Controls.Add(new Label
        {
            Text = subtitle,
            AutoSize = true,
            ForeColor = _muted,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 0, 0, 22)
        });
    }

    private GroupBox MakeGroup(string title) => new()
    {
        Text = title,
        ForeColor = _text,
        Font = new Font("Segoe UI Semibold", 10),
        BackColor = Color.White,
        Width = 590,
        Height = 205,
        Padding = new Padding(16, 18, 16, 12),
        Margin = new Padding(0, 0, 0, 18),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
    };

    private void AddSettingRow(Control parent, string title, string description, Control input)
    {
        var row = new Panel
        {
            Width = 540,
            Height = 76,
            BackColor = Color.White,
            Margin = new Padding(0, 8, 0, 8)
        };
        var name = new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = _text,
            Font = new Font("Segoe UI Semibold", 9.5f),
            Location = new Point(0, 5)
        };
        var hint = new Label
        {
            Text = description,
            AutoSize = true,
            MaximumSize = new Size(275, 0),
            ForeColor = _muted,
            Font = new Font("Segoe UI", 8.5f),
            Location = new Point(0, 29)
        };
        input.Location = new Point(300, 15);
        input.Width = 230;
        StyleCombo(input as ComboBox);
        row.Controls.Add(name);
        row.Controls.Add(hint);
        row.Controls.Add(input);
        parent.Controls.Add(row);
    }

    private void UpdateDohState()
    {
        _dohState.Text = _doh.Checked
            ? "DNS over HTTPS включён. После сохранения полностью перезапустите браузер."
            : "DNS over HTTPS выключен. Используется системный DNS.";
    }

    private Button MakeNavButton(string text) => new()
    {
        Text = text,
        Width = 178,
        Height = 40,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(12, 0, 0, 0),
        FlatStyle = FlatStyle.Flat,
        BackColor = _sidebar,
        ForeColor = _muted,
        Font = new Font("Segoe UI", 9.5f),
        Cursor = Cursors.Hand,
        Margin = new Padding(0, 3, 0, 3)
    };

    private void SetNavState(Button button, bool selected)
    {
        button.BackColor = selected ? Color.FromArgb(230, 227, 250) : _sidebar;
        button.ForeColor = selected ? _accent : _text;
        button.FlatAppearance.BorderSize = 0;
    }

    private Button MakeActionButton(string text, bool primary)
    {
        var button = new Button
        {
            Text = text,
            Width = 110,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? _accent : Color.White,
            ForeColor = primary ? Color.White : _text,
            Font = new Font("Segoe UI Semibold", 9),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = _border;
        button.FlatAppearance.BorderSize = primary ? 0 : 1;
        return button;
    }

    private void StyleCombo(ComboBox? combo)
    {
        if (combo is null) return;
        combo.BackColor = Color.White;
        combo.ForeColor = _text;
        combo.Font = new Font("Segoe UI", 9.5f);
        combo.FlatStyle = FlatStyle.Standard;
    }
}
