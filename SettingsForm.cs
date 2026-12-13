using System.Drawing;

namespace Browser;

internal sealed class SettingsForm : Form
{
    private readonly BrowserSettings _settings;
    private readonly string _originalTheme;
    private readonly bool _originalDoh;
    private readonly string _originalProvider;

    private readonly Color _bg = Color.FromArgb(19, 20, 27);
    private readonly Color _sidebar = Color.FromArgb(24, 25, 34);
    private readonly Color _card = Color.FromArgb(31, 32, 43);
    private readonly Color _cardAlt = Color.FromArgb(38, 39, 52);
    private readonly Color _text = Color.FromArgb(239, 237, 247);
    private readonly Color _muted = Color.FromArgb(157, 157, 177);
    private readonly Color _accent = Color.FromArgb(164, 128, 255);

    private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Button _appearanceNav;
    private readonly Button _privacyNav;
    private readonly Button _aboutNav;
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckBox _doh = new() { Text = "Включить DNS over HTTPS", AutoSize = true };
    private readonly ComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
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
        MinimumSize = new Size(760, 560);
        ClientSize = new Size(900, 650);
        BackColor = _bg;
        ForeColor = _text;
        Font = new Font("Segoe UI", 9.5f);
        ShowInTaskbar = false;

        var sidebar = new Panel { Dock = DockStyle.Left, Width = 210, BackColor = _sidebar, Padding = new Padding(14, 18, 14, 14) };
        var brand = new Label
        {
            Text = "◈  BROWSER",
            Dock = DockStyle.Top,
            Height = 48,
            Font = new Font("Segoe UI Semibold", 14),
            ForeColor = _accent,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 190,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = _sidebar,
            Padding = new Padding(0, 12, 0, 0)
        };

        _appearanceNav = MakeNavButton("Внешний вид");
        _privacyNav = MakeNavButton("Приватность и DNS");
        _aboutNav = MakeNavButton("О браузере");
        nav.Controls.AddRange(new Control[] { _appearanceNav, _privacyNav, _aboutNav });
        sidebar.Controls.Add(nav);
        sidebar.Controls.Add(brand);

        var main = new Panel { Dock = DockStyle.Fill, BackColor = _bg, Padding = new Padding(30, 24, 30, 18) };
        main.Controls.Add(_pageHost);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 72, BackColor = _bg, Padding = new Padding(30, 12, 30, 14) };
        var separator = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Color.FromArgb(48, 48, 62) };
        footer.Controls.Add(separator);
        var save = MakeActionButton("Сохранить", true);
        var cancel = MakeActionButton("Отмена", false);
        save.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        cancel.Anchor = AnchorStyles.Right | AnchorStyles.Top;
        save.SetBounds(footer.Width - 260, 18, 118, 38);
        cancel.SetBounds(footer.Width - 132, 18, 102, 38);
        footer.Resize += (_, _) =>
        {
            save.Left = footer.ClientSize.Width - 260;
            cancel.Left = footer.ClientSize.Width - 132;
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
        _appearanceNav.BackColor = page == "appearance" ? _cardAlt : _sidebar;
        _privacyNav.BackColor = page == "privacy" ? _cardAlt : _sidebar;
        _aboutNav.BackColor = page == "about" ? _cardAlt : _sidebar;
        _appearanceNav.ForeColor = page == "appearance" ? _accent : _muted;
        _privacyNav.ForeColor = page == "privacy" ? _accent : _muted;
        _aboutNav.ForeColor = page == "about" ? _accent : _muted;

        var content = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = _bg,
            Padding = new Padding(0, 0, 12, 16)
        };
        _pageHost.Controls.Add(content);

        if (page == "appearance")
        {
            AddHeader(content, "Внешний вид", "Настройте оформление браузера под себя.");
            var themeCard = MakeCard(480);
            AddCardTitle(themeCard, "Тема оформления", "Выберите цветовую схему интерфейса.");
            _theme.Margin = new Padding(0, 8, 0, 2);
            StyleCombo(_theme);
            themeCard.Controls.Add(_theme);
            content.Controls.Add(themeCard);
        }
        else if (page == "privacy")
        {
            AddHeader(content, "Приватность и DNS", "Управление защищёнными DNS-запросами.");
            var dnsCard = MakeCard(480);
            AddCardTitle(dnsCard, "DNS over HTTPS", "Шифрует DNS-запросы между браузером и выбранным DNS-провайдером.");
            _doh.ForeColor = _text;
            _doh.Font = new Font("Segoe UI Semibold", 10);
            _doh.Margin = new Padding(0, 12, 0, 4);
            dnsCard.Controls.Add(_doh);
            AddSmallText(dnsCard, "Провайдер DNS");
            StyleCombo(_provider);
            _provider.Margin = new Padding(0, 4, 0, 8);
            dnsCard.Controls.Add(_provider);
            _dohState.ForeColor = _muted;
            _dohState.MaximumSize = new Size(440, 0);
            _dohState.Margin = new Padding(0, 8, 0, 0);
            dnsCard.Controls.Add(_dohState);
            content.Controls.Add(dnsCard);

            var note = MakeCard(480);
            AddCardTitle(note, "Что важно знать", "DoH затрудняет перехват DNS-запросов в локальной сети и со стороны интернет-провайдера. Он не скрывает IP-адрес, содержимое всего трафика и не гарантирует обход блокировок.");
            content.Controls.Add(note);
        }
        else
        {
            AddHeader(content, "О браузере", "Информация о текущей версии.");
            var about = MakeCard(480);
            AddCardTitle(about, "Browser", "Экспериментальный браузер на базе Microsoft Edge WebView2.\n\nНекоторые функции ещё находятся в разработке.");
            content.Controls.Add(about);
        }
    }

    private void UpdateDohState()
    {
        _dohState.Text = _doh.Checked
            ? "DNS over HTTPS включён. Для применения изменений потребуется полностью перезапустить браузер."
            : "DNS over HTTPS выключен. Используется системный DNS.";
    }

    private Button MakeNavButton(string text) => new()
    {
        Text = text,
        Width = 180,
        Height = 42,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(12, 0, 0, 0),
        FlatStyle = FlatStyle.Flat,
        BackColor = _sidebar,
        ForeColor = _muted,
        Font = new Font("Segoe UI", 9.5f),
        Cursor = Cursors.Hand,
        Margin = new Padding(0, 3, 0, 3)
    };

    private Button MakeActionButton(string text, bool primary)
    {
        var button = new Button
        {
            Text = text,
            Width = 110,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? _accent : _cardAlt,
            ForeColor = primary ? Color.White : _text,
            Font = new Font("Segoe UI Semibold", 9),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private FlowLayoutPanel MakeCard(int width) => new()
    {
        Width = width,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.TopDown,
        BackColor = _card,
        Padding = new Padding(20),
        Margin = new Padding(0, 0, 0, 16)
    };

    private static void AddHeader(Control parent, string title, string subtitle)
    {
        parent.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = Color.FromArgb(239, 237, 247),
            Font = new Font("Segoe UI Semibold", 22),
            Margin = new Padding(0, 0, 0, 4)
        });
        parent.Controls.Add(new Label
        {
            Text = subtitle,
            AutoSize = true,
            ForeColor = Color.FromArgb(157, 157, 177),
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 0, 0, 22)
        });
    }

    private void AddCardTitle(Panel card, string title, string description)
    {
        card.Controls.Add(new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = _text,
            Font = new Font("Segoe UI Semibold", 11),
            Margin = new Padding(0, 0, 0, 5)
        });
        card.Controls.Add(new Label
        {
            Text = description,
            AutoSize = true,
            MaximumSize = new Size(440, 0),
            ForeColor = _muted,
            Font = new Font("Segoe UI", 9),
            Margin = new Padding(0, 0, 0, 10)
        });
    }

    private void AddSmallText(Control parent, string text)
    {
        parent.Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = _text,
            Font = new Font("Segoe UI Semibold", 9),
            Margin = new Padding(0, 12, 0, 2)
        });
    }

    private void StyleCombo(ComboBox combo)
    {
        combo.BackColor = _cardAlt;
        combo.ForeColor = _text;
        combo.Font = new Font("Segoe UI", 9.5f);
        combo.FlatStyle = FlatStyle.Flat;
    }
}
