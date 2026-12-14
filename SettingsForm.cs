using System.Drawing;
using System.Drawing.Drawing2D;

namespace Browser;

internal sealed class SettingsForm : Form
{
    private readonly BrowserSettings _settings;
    private readonly string _originalTheme;
    private readonly Action? _themePreview;
    private bool _saved;
    private string _page = "appearance";
    private readonly bool _originalDoh;
    private readonly string _originalProvider;

    private Color _window = Color.FromArgb(248, 249, 251);
    private Color _sidebar = Color.FromArgb(242, 243, 246);
    private Color _border = Color.FromArgb(222, 225, 231);
    private Color _text = Color.FromArgb(32, 35, 42);
    private Color _muted = Color.FromArgb(103, 109, 120);
    private Color _accent = Color.FromArgb(91, 76, 190);

    private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Button _appearanceNav;
    private readonly Button _privacyNav;
    private readonly Button _aboutNav;
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly CheckBox _doh = new() { Text = "Использовать DNS over HTTPS", AutoSize = true };
    private readonly ComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly TextBox _customDohUrl = new() { Width = 250, Height = 28, PlaceholderText = "https://dns.google/dns-query{?dns}" };
    private readonly ComboBox _protocol = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250 };
    private readonly Label _dohState = new() { AutoSize = true };

    public SettingsForm(BrowserSettings settings, Action? themePreview = null)
    {
        _settings = settings;
        _originalTheme = settings.Theme;
        _themePreview = themePreview;
        _originalDoh = settings.DohEnabled;
        _originalProvider = settings.DohProvider;

        Text = "Настройки";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(900, 650);
        ClientSize = new Size(980, 720);
        BackColor = _window;
        ForeColor = _text;
        Font = new Font("Segoe UI", 9.5f);
        ShowInTaskbar = false;

        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 205,
            BackColor = _sidebar,
            Tag = "sidebar",
            Padding = new Padding(12, 16, 12, 12)
        };

        var brand = new Label
        {
            Text = "BROWSER",
            Tag = "accent",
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
            Tag = "sidebar",
            Padding = new Padding(0, 10, 0, 0)
        };

        _appearanceNav = MakeNavButton("Внешний вид");
        _privacyNav = MakeNavButton("Конфиденциальность");
        _aboutNav = MakeNavButton("О браузере");
        nav.Controls.AddRange(new Control[] { _appearanceNav, _privacyNav, _aboutNav });
        sidebar.Controls.Add(nav);
        sidebar.Controls.Add(brand);
        sidebar.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(sidebar.ClientRectangle,
                Color.FromArgb(48, 34, 72), Color.FromArgb(29, 27, 43), 35f);
            e.Graphics.FillRectangle(brush, sidebar.ClientRectangle);
        };

        var main = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = _window,
            Tag = "main",
            Padding = new Padding(30, 25, 30, 18)
        };
        main.Controls.Add(_pageHost);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 66,
            BackColor = _sidebar,
            Tag = "footer",
            Padding = new Padding(20, 12, 24, 10)
        };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _border });
        footer.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(footer.ClientRectangle,
                Color.FromArgb(37, 31, 52), Color.FromArgb(27, 27, 39), 0f);
            e.Graphics.FillRectangle(brush, footer.ClientRectangle);
        };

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

        _provider.Items.AddRange(new object[] { "Cloudflare", "Google", "Quad9", "Свой сервер" });
        _provider.SelectedItem = settings.DohProvider == "Custom" ? "Свой сервер" : settings.DohProvider;
        _customDohUrl.Text = settings.CustomDohUrl;
        _protocol.Items.AddRange(new object[] { "HTTPS", "HTTP" });
        _protocol.SelectedItem = settings.DefaultProtocol == "http" ? "HTTP" : "HTTPS";
        if (_provider.SelectedIndex < 0) _provider.SelectedItem = "Cloudflare";

        _doh.Checked = settings.DohEnabled;
        _provider.Enabled = _doh.Checked;
        _customDohUrl.Enabled = _doh.Checked && _provider.SelectedItem?.ToString() == "Свой сервер";
        _theme.SelectedIndexChanged += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Тёмная";
            ApplyDialogTheme();
            _themePreview?.Invoke();
        };
        _doh.CheckedChanged += (_, _) =>
        {
            _provider.Enabled = _doh.Checked;
            _customDohUrl.Enabled = _doh.Checked && _provider.SelectedItem?.ToString() == "Свой сервер";
            UpdateDohState();
        };
        _provider.SelectedIndexChanged += (_, _) =>
        {
            _customDohUrl.Enabled = _doh.Checked && _provider.SelectedItem?.ToString() == "Свой сервер";
        };

        _appearanceNav.Click += (_, _) => ShowPage("appearance");
        _privacyNav.Click += (_, _) => ShowPage("privacy");
        _aboutNav.Click += (_, _) => ShowPage("about");

        save.Click += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Тёмная";
            _settings.DohEnabled = _doh.Checked;
            _settings.DohProvider = _provider.SelectedItem?.ToString() == "Свой сервер" ? "Custom" : _provider.SelectedItem?.ToString() ?? "Cloudflare";
            _settings.CustomDohUrl = _customDohUrl.Text.Trim();
            if (_settings.DohEnabled && _settings.DohProvider == "Custom" && !IsValidCustomDohUrl(_settings.CustomDohUrl))
            {
                MessageBox.Show(this, "Укажи адрес DoH-резолвера по HTTPS. Например: https://dns.google/dns-query{?dns}. Адрес обычного сайта здесь не подойдёт.",
                    "Некорректный адрес DNS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _settings.DefaultProtocol = _protocol.SelectedItem?.ToString() == "HTTP" ? "http" : "https";
            try
            {
                _settings.Save();
                _saved = true;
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
        FormClosing += (_, _) =>
        {
            if (!_saved)
            {
                _settings.Theme = _originalTheme;
                _themePreview?.Invoke();
            }
        };
        ApplyDialogTheme();
        StyleTree(this);
    }

    private void ShowPage(string page)
    {
        _page = page;
        _pageHost.Controls.Clear();
        SetNavState(_appearanceNav, page == "appearance");
        SetNavState(_privacyNav, page == "privacy");
        SetNavState(_aboutNav, page == "about");

        var content = new Panel
        {
            Dock = DockStyle.Top,
            Height = 620,
            BackColor = _window,
            Padding = new Padding(0, 0, 8, 12)
        };
        _pageHost.Controls.Add(content);

        if (page == "appearance")
        {
            AddHeader(content, "Внешний вид", "Настройте внешний вид браузера.");
            var group = MakeGroup("Тема");
            group.Height = 150;
            AddSettingRow(group, "Цветовая схема", "Изменяет оформление браузера и стартовой страницы.", _theme, 42);
            group.Location = new Point(0, 94);
            content.Controls.Add(group);
        }
        else if (page == "privacy")
        {
            AddHeader(content, "Конфиденциальность", "Управляйте сетевыми настройками и защитой DNS.");
            var group = MakeGroup("Безопасный DNS");
            _doh.ForeColor = _text;
            _doh.Font = new Font("Segoe UI", 9.5f);
            _doh.Margin = new Padding(0, 5, 0, 8);
            _doh.Location = new Point(18, 34);
            group.Controls.Add(_doh);
            AddSettingRow(group, "Поставщик DNS", "Выберите готовую службу или свой сервер.", _provider, 78);
            AddSettingRow(group, "Протокол по умолчанию", "Для адресов без http:// или https://.", _protocol, 164);
            AddSettingRow(group, "Свой HTTPS-адрес DNS", "Нужен адрес DNS over HTTPS, а не адрес сайта. Пример: https://dns.google/dns-query{?dns}", _customDohUrl, 250);
            _dohState.ForeColor = _muted;
            _dohState.MaximumSize = new Size(630, 0);
            _dohState.Margin = new Padding(0, 12, 0, 0);
            _dohState.Location = new Point(18, 365);
            group.Controls.Add(_dohState);
            group.Height = 420;
            group.Location = new Point(0, 94);
            content.Controls.Add(group);

            var note = new Label
            {
                Tag = "muted",
                Text = "DNS over HTTPS шифрует DNS-запросы. Эта функция не скрывает IP-адрес и не заменяет VPN.",
                AutoSize = true,
                MaximumSize = new Size(570, 0),
                ForeColor = _muted,
                Font = new Font("Segoe UI", 9),
                Margin = new Padding(2, 2, 2, 0)
            };
            note.Location = new Point(2, 530);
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
            group.Location = new Point(0, 94);
            content.Controls.Add(group);
        }

        StyleTree(content);
    }

    private void StyleTree(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            if (control is RoundedCard card)
            {
                card.FillColor = Color.FromArgb(
                    Math.Min(255, _window.R + (_window.R > 100 ? 8 : 13)),
                    Math.Min(255, _window.G + (_window.R > 100 ? 8 : 13)),
                    Math.Min(255, _window.B + (_window.R > 100 ? 8 : 13)));
                card.BorderColor = _border;
                card.Invalidate();
            }
            if (control is ModernButton button)
            {
                button.SurfaceColor = button == _appearanceNav || button == _privacyNav || button == _aboutNav
                    ? _sidebar : button.BackColor;
                button.BorderColor = _border;
                button.Invalidate();
            }
            StyleTree(control);
        }
    }

    private void AddHeader(Control parent, string title, string subtitle)
    {
        var heading = new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = _text,
            Font = new Font("Segoe UI Semibold", 21),
            Margin = new Padding(0, 0, 0, 3)
        };
        heading.Location = new Point(0, 0);
        parent.Controls.Add(heading);
        var subheading = new Label
        {
            Tag = "muted",
            Text = subtitle,
            AutoSize = true,
            ForeColor = _muted,
            Font = new Font("Segoe UI", 9.5f),
            Margin = new Padding(0, 0, 0, 22)
        };
        subheading.Location = new Point(2, 46);
        subheading.ForeColor = _muted;
        parent.Controls.Add(subheading);
    }

    private RoundedCard MakeGroup(string title)
    {
        var card = new RoundedCard
        {
            Width = 690,
            Height = 260,
            Padding = new Padding(18, 42, 18, 16),
            FillColor = Color.FromArgb(Math.Min(255, _window.R + (_window.R > 100 ? 8 : 13)),
                Math.Min(255, _window.G + (_window.R > 100 ? 8 : 13)),
                Math.Min(255, _window.B + (_window.R > 100 ? 8 : 13))),
            BorderColor = _border,
            Radius = 18,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        var caption = new Label
        {
            Text = title,
            AutoSize = true,
            Location = new Point(18, 14),
            ForeColor = _text,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI Semibold", 10.5f)
        };
        card.Controls.Add(caption);
        return card;
    }

    private void AddSettingRow(Control parent, string title, string description, Control input, int top)
    {
        var isCustomUrl = input == _customDohUrl;
        var row = new Panel
        {
            Location = new Point(18, top),
            Width = parent.Width - 36,
            Height = isCustomUrl ? 112 : 76,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        var name = new Label
        {
            Text = title,
            AutoSize = true,
            ForeColor = _text,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI Semibold", 9.5f),
            Location = new Point(0, 4)
        };
        var hint = new Label
        {
            Tag = "muted",
            Text = description,
            AutoSize = true,
            MaximumSize = new Size(isCustomUrl ? row.Width - 8 : Math.Max(180, row.Width - 285), 0),
            ForeColor = _muted,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 8.5f),
            Location = new Point(0, 29)
        };
        var field = new RoundedCard
        {
            Radius = 10,
            BorderColor = _border,
            FillColor = _window.R > 100 ? Color.White : Color.FromArgb(43, 40, 54),
            Height = 38,
            Width = isCustomUrl ? row.Width : 244,
            Location = isCustomUrl ? new Point(0, 66) : new Point(row.Width - 244, 17),
            Padding = new Padding(9, 3, 9, 3),
            Anchor = isCustomUrl ? AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right : AnchorStyles.Top | AnchorStyles.Right
        };
        input.Location = new Point(8, 4);
        input.Width = field.Width - 16;
        input.Height = 28;
        input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        if (input is ComboBox combo)
        {
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = field.FillColor;
            combo.ForeColor = _text;
            combo.Font = new Font("Segoe UI", 9.5f);
        }
        else if (input is TextBox textBox)
        {
            textBox.BorderStyle = BorderStyle.None;
            textBox.BackColor = field.FillColor;
            textBox.ForeColor = _text;
            textBox.Font = new Font("Segoe UI", 9.5f);
        }
        field.Controls.Add(input);
        row.Controls.Add(name);
        row.Controls.Add(hint);
        row.Controls.Add(field);
        parent.Controls.Add(row);
    }

    private static bool IsValidCustomDohUrl(string value)
    {
        if (!Uri.TryCreate(value.Replace("{?dns}", ""), UriKind.Absolute, out var uri)) return false;
        return uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(uri.Host);
    }

    private void UpdateDohState()
    {
        _dohState.Text = _doh.Checked
            ? "DNS over HTTPS включён. После сохранения полностью перезапустите браузер."
            : "DNS over HTTPS выключен. Используется системный DNS.";
    }

    private Button MakeNavButton(string text) => new ModernButton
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
        button.BackColor = selected ? (_window.R > 100 ? Color.FromArgb(225, 220, 245) : Color.FromArgb(57, 48, 78)) : _sidebar;
        button.ForeColor = selected ? _accent : _text;
        button.FlatAppearance.BorderSize = 0;
        if (button is ModernButton modern) { modern.SurfaceColor = button.BackColor; modern.Invalidate(); }
    }

    private Button MakeActionButton(string text, bool primary)
    {
        var button = new ModernButton
        {
            Text = text,
            Width = 110,
            Height = 36,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? _accent : Color.White,
            ForeColor = primary ? Color.White : _text,
            Font = new Font("Segoe UI Semibold", 9),
            Cursor = Cursors.Hand
        };
        button.SurfaceColor = button.BackColor;
        button.BorderColor = primary ? _accent : _border;
        button.CornerRadius = 11;
        return button;
    }

    private void ApplyDialogTheme()
    {
        var theme = _settings.Theme;
        if (theme == "Системная")
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                theme = Convert.ToInt32(key?.GetValue("AppsUseLightTheme", 1)) == 0 ? "Тёмная" : "Светлая";
            }
            catch { theme = "Светлая"; }
        }
        (_window, _sidebar, _border, _text, _muted, _accent) = theme switch
        {
            "Светлая" => (Color.FromArgb(245,247,251), Color.FromArgb(235,238,244), Color.FromArgb(220,224,232), Color.FromArgb(32,35,43), Color.FromArgb(105,111,123), Color.FromArgb(91,76,190)),
            "Фиолетовая" => (Color.FromArgb(27,21,41), Color.FromArgb(35,27,52), Color.FromArgb(77,61,105), Color.FromArgb(244,239,255), Color.FromArgb(179,166,202), Color.FromArgb(177,139,255)),
            _ => (Color.FromArgb(24,26,33), Color.FromArgb(30,32,41), Color.FromArgb(62,65,78), Color.FromArgb(231,232,240), Color.FromArgb(157,160,174), Color.FromArgb(166,139,250))
        };
        BackColor = _window;
        ForeColor = _text;
        _pageHost.BackColor = _window;
        foreach (Control control in Controls) ApplyControlColors(control);
        foreach (var button in new[] { _appearanceNav, _privacyNav, _aboutNav })
        {
            var selected = button == (_page == "appearance" ? _appearanceNav : _page == "privacy" ? _privacyNav : _aboutNav);
            button.BackColor = selected ? (_window.R > 100 ? Color.FromArgb(225, 220, 245) : Color.FromArgb(57, 48, 78)) : _sidebar;
            button.ForeColor = selected ? _accent : _text;
        }
        StyleTree(this);\n        foreach (var combo in new[] { _theme, _provider, _protocol })
        {
            combo.BackColor = theme == "Светлая" ? Color.White : Color.FromArgb(48, 43, 61);
            combo.ForeColor = _text;
        }
    }

    private void ApplyControlColors(Control control)
    {
        if (control is RoundedCard card)
        {
            card.BorderColor = _border;
            card.FillColor = Color.FromArgb(
                Math.Min(255, _window.R + (_window.R > 100 ? 8 : 13)),
                Math.Min(255, _window.G + (_window.R > 100 ? 8 : 13)),
                Math.Min(255, _window.B + (_window.R > 100 ? 8 : 13)));
            card.BackColor = Color.Transparent;
            card.Invalidate();
        }
        else if (control is Panel panel)
        {
            if (panel == _pageHost || Equals(panel.Tag, "main")) panel.BackColor = _window;
            else if (Equals(panel.Tag, "sidebar") || Equals(panel.Tag, "footer")) panel.BackColor = _sidebar;
            else if (panel.BackColor != Color.Transparent) panel.BackColor = _window;
        }
        else if (control is GroupBox group)
        {
            group.BackColor = _window;
            group.ForeColor = _text;
        }
        else if (control is Label label)
        {
            label.ForeColor = label == _dohState || Equals(label.Tag, "muted") ? _muted : Equals(label.Tag, "accent") ? _accent : _text;
        }
        else if (control is TextBox textBox)
        {
            textBox.BackColor = _window.R > 100 ? Color.White : Color.FromArgb(48, 43, 61);
            textBox.ForeColor = _text;
            textBox.BorderStyle = BorderStyle.None;
        }
        else if (control is CheckBox check)
        {
            check.ForeColor = _text;
            check.BackColor = Color.Transparent;
        }
        else if (control is Button button)
        {
            if (button == _appearanceNav || button == _privacyNav || button == _aboutNav) { }
            else if (button.Text == "Сохранить") { button.BackColor = _accent; button.ForeColor = Color.White; }
            else { button.BackColor = _sidebar; button.ForeColor = _text; }
        }
        foreach (Control child in control.Controls) ApplyControlColors(child);
    }

    private void StyleCombo(ComboBox? combo)
    {
        if (combo is null) return;
        combo.BackColor = _window.R > 100 ? Color.White : Color.FromArgb(48, 43, 61);
        combo.ForeColor = _text;
        combo.Font = new Font("Segoe UI", 9.5f);
        combo.FlatStyle = FlatStyle.Flat;
    }
}


internal sealed class RoundedCard : Panel
{
    public int Radius { get; set; } = 16;
    public Color FillColor { get; set; } = Color.FromArgb(38, 35, 50);
    public Color BorderColor { get; set; } = Color.FromArgb(70, 65, 86);

    public RoundedCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Shape(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        using var brush = new LinearGradientBrush(ClientRectangle,
            ControlPaint.Light(FillColor, 0.035f), FillColor, LinearGradientMode.Vertical);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
    }

    private static GraphicsPath Shape(Rectangle r, int radius)
    {
        var d = Math.Max(4, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

internal sealed class ModernButton : Button
{
    public Color SurfaceColor { get; set; } = Color.FromArgb(45, 39, 62);
    public Color BorderColor { get; set; } = Color.FromArgb(80, 72, 101);
    public int CornerRadius { get; set; } = 11;
    private bool _hover;

    public ModernButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        var d = Math.Max(4, Math.Min(CornerRadius * 2, Math.Min(r.Width, r.Height)));
        using var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        var fill = _hover ? ControlPaint.Light(SurfaceColor, 0.13f) : SurfaceColor;
        using var brush = new LinearGradientBrush(r, ControlPaint.Light(fill, 0.05f), fill, LinearGradientMode.Vertical);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
        TextRenderer.DrawText(e.Graphics, Text, Font, r, Enabled ? ForeColor : SystemColors.GrayText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }
}
