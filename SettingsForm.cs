using System.Drawing;
using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace Browser;

internal sealed class SettingsForm : Form
{
    private readonly BrowserSettings _settings;
    private readonly string _originalTheme;
    private readonly Action? _themePreview;
    private readonly Panel _sidebar = new() { Dock = DockStyle.Left, Width = 194, Padding = new Padding(16, 20, 12, 16) };
    private readonly Panel _main = new() { Dock = DockStyle.Fill, Padding = new Padding(28, 26, 28, 18) };
    private readonly Panel _footer = new() { Dock = DockStyle.Bottom, Height = 72, Padding = new Padding(20, 10, 24, 10) };
    private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, AutoScroll = false };
    private readonly Label _brand = new() { Text = "PACKETSTAUZER", Dock = DockStyle.Top, Height = 58, Font = new Font("Segoe UI Semibold", 11.5f), TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button _appearanceNav;
    private readonly Button _privacyNav;
    private readonly Button _aboutNav;
    private readonly ComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly ComboBox _searchEngine = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private readonly CheckBox _doh = new() { Text = "Использовать DNS over HTTPS", AutoSize = true };
    private readonly ComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly TextBox _customDohUrl = new() { Width = 520, Height = 30, PlaceholderText = "https://dns.google/dns-query{?dns}" };
    private readonly ComboBox _protocol = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly Label _dohState = new() { AutoSize = true };
    private readonly Button _save;
    private readonly Button _cancel;
    private GlassCard? _previewCard;
    private GlassCard? _previewBar;
    private GlassCard? _previewField;
    private string _page = "appearance";
    private bool _saved;

    public SettingsForm(BrowserSettings settings, Action? themePreview = null)
    {
        _settings = settings;
        _originalTheme = settings.Theme;
        _themePreview = themePreview;

        Text = "Настройки";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(960, 600);
        ClientSize = new Size(1000, 680);
        ShowInTaskbar = false;
        Font = new Font("Segoe UI", 9.5f);
        DoubleBuffered = true;

        _appearanceNav = MakeNavButton("Внешний вид", "◐");
        _privacyNav = MakeNavButton("Конфиденциальность", "◇");
        _aboutNav = MakeNavButton("О браузере", "ⓘ");
        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 164,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 12, 0, 0)
        };
        nav.Controls.AddRange(new Control[] { _appearanceNav, _privacyNav, _aboutNav });
        _sidebar.Controls.Add(nav);
        _sidebar.Controls.Add(_brand);

        _main.Controls.Add(_pageHost);
        _save = MakeActionButton("Сохранить", true);
        _cancel = MakeActionButton("Отмена", false);
        _save.SetBounds(0, 14, 124, 40);
        _cancel.SetBounds(132, 14, 108, 40);
        _footer.Resize += (_, _) =>
        {
            _save.Left = _footer.ClientSize.Width - 260;
            _cancel.Left = _footer.ClientSize.Width - 120;
        };
        _footer.Controls.Add(_save);
        _footer.Controls.Add(_cancel);

        Controls.Add(_main);
        Controls.Add(_footer);
        Controls.Add(_sidebar);

        _theme.Items.AddRange(new object[] { "Светлая", "Тёмная", "Системная" });
        _theme.SelectedItem = settings.Theme;
        if (_theme.SelectedIndex < 0) _theme.SelectedItem = "Тёмная";
        _searchEngine.Items.AddRange(new object[] { "Яндекс (yandex.ru)", "Локальный индекс (экспериментальный)" });
        _searchEngine.SelectedIndex = settings.SearchEngine == "LocalIndex" ? 1 : 0;
        _provider.Items.AddRange(new object[] { "Cloudflare", "Google", "Quad9", "Свой сервер" });
        _provider.SelectedItem = settings.DohProvider == "Custom" ? "Свой сервер" : settings.DohProvider;
        if (_provider.SelectedIndex < 0) _provider.SelectedItem = "Cloudflare";
        _protocol.Items.AddRange(new object[] { "HTTPS", "HTTP" });
        _protocol.SelectedItem = settings.DefaultProtocol == "http" ? "HTTP" : "HTTPS";
        _customDohUrl.Text = settings.CustomDohUrl;

        _theme.SelectedIndexChanged += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Тёмная";
            ApplyPalette();
            _themePreview?.Invoke();
        };
        _doh.Checked = settings.DohEnabled;
        _doh.CheckedChanged += (_, _) => UpdateDohState();
        _provider.SelectedIndexChanged += (_, _) => UpdateDohState();

        _appearanceNav.Click += (_, _) => ShowPage("appearance");
        _privacyNav.Click += (_, _) => ShowPage("privacy");
        _aboutNav.Click += (_, _) => ShowPage("about");
        _save.Click += (_, _) => SaveSettings();
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        ShowPage("appearance");
        ApplyPalette();
        UpdateDohState();
        FormClosing += (_, _) =>
        {
            if (_saved) return;
            _settings.Theme = _originalTheme;
            _themePreview?.Invoke();
        };
        Shown += (_, _) => GlassTheme.ApplyBackdrop(this);
    }

    private void ShowPage(string page)
    {
        _page = page;
        _pageHost.SuspendLayout();
        _pageHost.Controls.Clear();

        SetNavState(_appearanceNav, page == "appearance");
        SetNavState(_privacyNav, page == "privacy");
        SetNavState(_aboutNav, page == "about");

        var root = new Panel { Dock = DockStyle.Fill, BackColor = _pageHost.BackColor, Tag = "settings-page-root" };
        _pageHost.Controls.Add(root);

        if (page == "appearance")
            BuildAppearancePage(root);
        else if (page == "privacy")
            BuildPrivacyPage(root);
        else
            BuildAboutPage(root);

        _pageHost.ResumeLayout(true);
        ApplyPalette();
    }

    private void BuildAppearancePage(Control root)
    {
        AddHeader(root, "Внешний вид", "Две спокойные темы, единая геометрия и матовые поверхности.");
        var card = MakeCard(Math.Max(620, root.ClientSize.Width), 226);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);

        AddCaption(card, "Цветовая схема", "Изменяет оформление браузера и стартовой страницы.", 24, 25);
        StyleInput(_theme);
        _theme.SetBounds(24, 102, 280, 40);
        card.Controls.Add(_theme);

        var searchCard = MakeCard(Math.Max(620, root.ClientSize.Width), 168);
        searchCard.Location = new Point(0, 342);
        root.Controls.Add(searchCard);
        AddCaption(searchCard, "Поисковая система", "Яндекс открывает страницу в интернете. Локальный индекс ищет только по базе браузера и не заменяет Яндекс.", 24, 20);
        StyleInput(_searchEngine);
        _searchEngine.SetBounds(24, 96, 320, 40);
        searchCard.Controls.Add(_searchEngine);

        var palette = GlassTheme.Get(_settings.Theme);
        _previewCard = new GlassCard
        {
            Location = new Point(376, 45),
            Size = new Size(280, 146),
            Radius = 18,
            BackColor = palette.Window,
            FillTop = palette.Glass,
            FillBottom = palette.Surface,
            BorderColor = palette.Border
        };
        card.Controls.Add(_previewCard);
        var previewTitle = new Label
        {
            Text = "ПРЕДПРОСМОТР",
            AutoSize = true,
            Location = new Point(18, 14),
            Font = new Font("Segoe UI Semibold", 8.5f),
            ForeColor = palette.Muted,
            BackColor = Color.Transparent
        };
        _previewCard.Controls.Add(previewTitle);
        _previewBar = new GlassCard
        {
            Location = new Point(18, 44),
            Size = new Size(244, 30),
            Radius = 10,
            BackColor = palette.Window,
            FillTop = palette.Input,
            FillBottom = palette.Input,
            BorderColor = palette.Border
        };
        _previewCard.Controls.Add(_previewBar);
        _previewField = new GlassCard
        {
            Location = new Point(18, 84),
            Size = new Size(244, 38),
            Radius = 12,
            BackColor = palette.Window,
            FillTop = palette.Surface,
            FillBottom = palette.Surface,
            BorderColor = palette.Border
        };
        _previewCard.Controls.Add(_previewField);
    }

    private void BuildPrivacyPage(Control root)
    {
        AddHeader(root, "Конфиденциальность", "Сетевые параметры и защищённые DNS-запросы.");
        var card = MakeCard(Math.Max(620, root.ClientSize.Width), 430);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);

        _doh.ForeColor = GlassTheme.Get(_settings.Theme).Text;
        _doh.Location = new Point(24, 28);
        _doh.Font = new Font("Segoe UI Semibold", 9.5f);
        card.Controls.Add(_doh);

        AddField(card, "Поставщик DNS", "Готовый сервис или собственный HTTPS-резолвер.", _provider, 86, 280);
        AddField(card, "Протокол по умолчанию", "Для адресов, введённых без http:// или https://.", _protocol, 174, 280);
        AddField(card, "Свой HTTPS-адрес DNS", "Нужен адрес DNS over HTTPS, а не адрес обычного сайта.", _customDohUrl, 262, 520);

        _dohState.Location = new Point(24, 360);
        _dohState.MaximumSize = new Size(620, 0);
        _dohState.ForeColor = GlassTheme.Get(_settings.Theme).Muted;
        card.Controls.Add(_dohState);

        var note = new Label
        {
            Text = "DNS over HTTPS шифрует DNS-запросы, но не скрывает IP-адрес и не заменяет VPN.",
            AutoSize = true,
            MaximumSize = new Size(680, 0),
            ForeColor = GlassTheme.Get(_settings.Theme).Muted,
            Location = new Point(2, 442),
            BackColor = Color.Transparent
        };
        root.Controls.Add(note);
    }

    private void BuildAboutPage(Control root)
    {
        AddHeader(root, "О браузере", "Быстрый и аккуратный браузер на базе Microsoft Edge WebView2.");
        var card = MakeCard(Math.Max(620, root.ClientSize.Width), 190);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);

        var title = new Label
        {
            Text = "PacketStauzer",
            AutoSize = true,
            Location = new Point(24, 24),
            Font = new Font("Segoe UI Semibold", 17),
            ForeColor = GlassTheme.Get(_settings.Theme).Text,
            BackColor = Color.Transparent
        };
        var body = new Label
        {
            Text = "PacketStauzer — браузер с единой светлой и тёмной темой, аккуратной навигацией и настройками сети.",
            Location = new Point(24, 66),
            Size = new Size(640, 74),
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = GlassTheme.Get(_settings.Theme).Muted,
            BackColor = Color.Transparent
        };
        card.Controls.Add(title);
        card.Controls.Add(body);
    }

    private void AddHeader(Control parent, string title, string subtitle)
    {
        var heading = new Label
        {
            Text = title,
            AutoSize = true,
            Location = new Point(0, 0),
            Font = new Font("Segoe UI Semibold", 21),
            ForeColor = GlassTheme.Get(_settings.Theme).Text,
            BackColor = Color.Transparent
        };
        var sub = new Label
        {
            Text = subtitle,
            AutoSize = true,
            Location = new Point(2, 52),
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = GlassTheme.Get(_settings.Theme).Muted,
            BackColor = Color.Transparent
        };
        parent.Controls.Add(heading);
        parent.Controls.Add(sub);
    }

    private void AddCaption(Control parent, string title, string description, int x, int y)
    {
        var heading = new Label
        {
            Text = title,
            AutoSize = true,
            Location = new Point(x, y),
            Font = new Font("Segoe UI Semibold", 10.5f),
            ForeColor = GlassTheme.Get(_settings.Theme).Text,
            BackColor = Color.Transparent
        };
        var sub = new Label
        {
            Text = description,
            AutoSize = true,
            Location = new Point(x, y + 30),
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = GlassTheme.Get(_settings.Theme).Muted,
            BackColor = Color.Transparent
        };
        parent.Controls.Add(heading);
        parent.Controls.Add(sub);
    }

    private void AddField(Control parent, string title, string description, Control input, int y, int width)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        var heading = new Label
        {
            Text = title,
            AutoSize = true,
            Location = new Point(24, y),
            Font = new Font("Segoe UI Semibold", 9.5f),
            ForeColor = palette.Text,
            BackColor = Color.Transparent
        };
        var sub = new Label
        {
            Text = description,
            AutoSize = true,
            Location = new Point(24, y + 25),
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = palette.Muted,
            BackColor = Color.Transparent
        };
        input.SetBounds(24, y + 47, width, 36);
        StyleInput(input);
        parent.Controls.Add(heading);
        parent.Controls.Add(sub);
        parent.Controls.Add(input);
    }

    private GlassCard MakeCard(int width, int height)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        return new GlassCard
        {
            Size = new Size(width, height),
            BackColor = palette.Window,
            FillTop = palette.Surface,
            FillBottom = palette.Surface,
            BorderColor = palette.Border,
            Radius = 18,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0)
        };
    }

    private void StyleInput(Control input)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        input.BackColor = palette.Input;
        input.ForeColor = palette.Text;
        input.Font = new Font("Segoe UI", 9.5f);
        if (input is ComboBox combo)
        {
            combo.FlatStyle = FlatStyle.Flat;
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.ItemHeight = 27;
            combo.IntegralHeight = false;
            combo.DropDownHeight = 220;
            combo.DrawItem -= DrawComboItem;
            combo.DrawItem += DrawComboItem;
        }
        if (input is TextBox textBox)
        {
            textBox.BorderStyle = BorderStyle.FixedSingle;
        }
    }

    private void DrawComboItem(object? sender, DrawItemEventArgs e)
    {
        if (sender is not ComboBox combo) return;
        var palette = GlassTheme.Get(_settings.Theme);
        var fill = (e.State & DrawItemState.Selected) != 0 ? palette.Hover : palette.Input;
        using (var brush = new SolidBrush(fill))
            e.Graphics.FillRectangle(brush, e.Bounds);
        var itemText = e.Index >= 0
            ? combo.Items[e.Index]?.ToString() ?? string.Empty
            : combo.SelectedItem?.ToString() ?? string.Empty;
        if (!string.IsNullOrEmpty(itemText))
            TextRenderer.DrawText(e.Graphics, itemText, combo.Font, e.Bounds, palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
    }

    private Button MakeNavButton(string text, string glyph)
    {
        var button = new GlassButton
        {
            Text = glyph + "   " + text,
            BackColor = GlassTheme.Get(_settings.Theme).Chrome,
            Size = new Size(166, 44),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 3, 0, 3),
            CornerRadius = 12
        };
        GlassTheme.ApplyRoundedRegion(button, 12);
        return button;
    }

    private void SetNavState(Button button, bool selected)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        if (button is GlassButton glass)
        {
            glass.FillTop = selected ? palette.Hover : palette.Chrome;
            glass.FillBottom = selected ? palette.Hover : palette.Chrome;
            glass.BorderColor = selected ? palette.Hover : palette.Chrome;
            glass.Invalidate();
        }
        button.ForeColor = selected ? palette.Accent : palette.Text;
    }

    private Button MakeActionButton(string text, bool primary)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        var button = new Button
        {
            Text = text,
            Size = new Size(primary ? 132 : 112, 40),
            Font = new Font("Segoe UI Semibold", 9.5f),
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            ForeColor = primary ? Color.White : palette.Text,
            BackColor = primary ? palette.Accent : palette.Surface,
            TextAlign = ContentAlignment.MiddleCenter,
            TabStop = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = primary ? ControlPaint.Light(palette.Accent, .10f) : palette.Hover;
        button.FlatAppearance.MouseDownBackColor = primary ? ControlPaint.Dark(palette.Accent, .08f) : palette.Border;
        return button;
    }

    private void ApplyPalette()
    {
        var palette = GlassTheme.Get(_settings.Theme);
        BackColor = palette.Window;
        ForeColor = palette.Text;
        _sidebar.BackColor = palette.Chrome;
        _main.BackColor = palette.Window;
        _footer.BackColor = palette.Chrome;
        _pageHost.BackColor = palette.Window;
        _save.BackColor = palette.Accent;
        _save.ForeColor = Color.White;
        _save.FlatAppearance.MouseOverBackColor = ControlPaint.Light(palette.Accent, .10f);
        _save.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(palette.Accent, .10f);
        _cancel.BackColor = palette.Surface;
        _cancel.ForeColor = palette.Text;
        _cancel.FlatAppearance.MouseOverBackColor = palette.Hover;
        _cancel.FlatAppearance.MouseDownBackColor = palette.Border;
        if (_previewCard is not null)
        {
            _previewCard.BackColor = palette.Window;
            _previewCard.FillTop = palette.Glass;
            _previewCard.FillBottom = palette.Surface;
            _previewCard.BorderColor = palette.Border;
            _previewCard.Invalidate();
        }
        if (_previewBar is not null)
        {
            _previewBar.BackColor = palette.Window;
            _previewBar.FillTop = palette.Input;
            _previewBar.FillBottom = palette.Input;
            _previewBar.BorderColor = palette.Border;
            _previewBar.Invalidate();
        }
        if (_previewField is not null)
        {
            _previewField.BackColor = palette.Window;
            _previewField.FillTop = palette.Surface;
            _previewField.FillBottom = palette.Surface;
            _previewField.BorderColor = palette.Border;
            _previewField.Invalidate();
        }
        _brand.ForeColor = palette.Accent;
        _brand.BackColor = Color.Transparent;

        foreach (var button in new[] { _appearanceNav, _privacyNav, _aboutNav })
            SetNavState(button, button == (_page == "appearance" ? _appearanceNav : _page == "privacy" ? _privacyNav : _aboutNav));

        foreach (Control control in _pageHost.Controls)
            ApplyControlPalette(control, palette);

        _theme.BackColor = palette.Input;
        _theme.ForeColor = palette.Text;
        _searchEngine.BackColor = palette.Input;
        _searchEngine.ForeColor = palette.Text;
        _theme.ForeColor = palette.Text;
        _provider.BackColor = palette.Input;
        _provider.ForeColor = palette.Text;
        _protocol.BackColor = palette.Input;
        _protocol.ForeColor = palette.Text;
        _customDohUrl.BackColor = palette.Input;
        _customDohUrl.ForeColor = palette.Text;
        _doh.ForeColor = palette.Text;
        _doh.BackColor = palette.Window;
        _dohState.ForeColor = palette.Muted;
        _dohState.BackColor = Color.Transparent;
        Invalidate(true);
    }

    private static void ApplyControlPalette(Control control, GlassPalette palette)
    {
        if (control is GlassCard card)
        {
            card.BackColor = palette.Window;
            card.FillTop = palette.Surface;
            card.FillBottom = palette.Surface;
            card.BorderColor = palette.Border;
            card.Invalidate();
        }
        else if (control is Label label)
        {
            label.ForeColor = label.Text.Contains("ПРЕДПРОСМОТР") ? palette.Muted :
                (label.Text.Contains("шифрует") ? palette.Muted : palette.Text);
        }
        else if (control is Panel panel && panel.Tag?.ToString() == "settings-page-root")
        {
            panel.BackColor = palette.Window;
        }
        else if (control is Panel surfacePanel && surfacePanel.BackColor != Color.Transparent && surfacePanel.Tag?.ToString() != "preserve-palette")
        {
            surfacePanel.BackColor = palette.Window;
        }

        foreach (Control child in control.Controls)
            ApplyControlPalette(child, palette);
    }

    private void UpdateDohState()
    {
        var enabled = _doh.Checked;
        _provider.Enabled = enabled;
        _protocol.Enabled = true;
        _customDohUrl.Enabled = enabled && _provider.SelectedItem?.ToString() == "Свой сервер";
        _dohState.Text = enabled
            ? "DNS over HTTPS включён. Для применения настроек полностью перезапустите браузер."
            : "DNS over HTTPS выключен. Используется системный DNS.";
    }

    private void SaveSettings()
    {
        _settings.Theme = _theme.SelectedItem?.ToString() ?? _settings.Theme;
        _settings.DohEnabled = _doh.Checked;
        _settings.DohProvider = _provider.SelectedItem?.ToString() == "Свой сервер"
            ? "Custom"
            : _provider.SelectedItem?.ToString() ?? "Cloudflare";
        _settings.CustomDohUrl = _customDohUrl.Text.Trim();
        _settings.DefaultProtocol = _protocol.SelectedItem?.ToString() == "HTTP" ? "http" : "https";
        _settings.SearchEngine = _searchEngine.SelectedIndex == 1 ? "LocalIndex" : "Yandex";

        if (_settings.DohEnabled && _settings.DohProvider == "Custom" && !IsValidCustomDohUrl(_settings.CustomDohUrl))
        {
            MessageBox.Show(this,
                "Укажи адрес DNS over HTTPS по HTTPS. Например: https://dns.google/dns-query{?dns}. Адрес обычного сайта не подойдёт.",
                "Некорректный адрес DNS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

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
    }

    private static bool IsValidCustomDohUrl(string value)
    {
        if (!Uri.TryCreate(value.Replace("{?dns}", ""), UriKind.Absolute, out var uri))
            return false;
        return uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(uri.Host);
    }
}

internal sealed class GlassCard : Panel
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 20;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillTop { get; set; } = Color.FromArgb(45, 48, 65);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillBottom { get; set; } = Color.FromArgb(31, 33, 46);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(85, 87, 109);

    public GlassCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = SystemColors.Control;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = CreatePath(bounds, Radius);
        using var brush = new LinearGradientBrush(bounds, FillTop, FillBottom, LinearGradientMode.Vertical);
        e.Graphics.FillPath(brush, path);
        using var gloss = new Pen(Color.FromArgb(34, 255, 255, 255));
        e.Graphics.DrawLine(gloss, 22, 1, Math.Max(22, Width - 22), 1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var path = CreatePath(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
    }

    private static GraphicsPath CreatePath(Rectangle bounds, int radius)
    {
        var d = Math.Max(4, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class GlassButton : Button
{
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 12;
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillTop { get; set; } = Color.FromArgb(48, 49, 67);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillBottom { get; set; } = Color.FromArgb(38, 40, 56);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(91, 91, 117);
    private bool _hover;

    public GlassButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = SystemColors.Control;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        var clearColor = Parent is not null && Parent.BackColor.A > 0 ? Parent.BackColor : BackColor;
        e.Graphics.Clear(clearColor);
        e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var d = Math.Max(4, Math.Min(CornerRadius * 2, Math.Min(bounds.Width, bounds.Height)));
        using var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        var top = _hover ? ControlPaint.Light(FillTop, .08f) : FillTop;
        using var brush = new LinearGradientBrush(bounds, top, FillBottom, LinearGradientMode.Vertical);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
        if (Image is not null)
        {
            var imageSize = new Size(Math.Min(20, Image.Width), Math.Min(20, Image.Height));
            var imageBounds = new Rectangle((ClientSize.Width - imageSize.Width) / 2,
                (ClientSize.Height - imageSize.Height) / 2, imageSize.Width, imageSize.Height);
            e.Graphics.DrawImage(Image, imageBounds);
        }
        else
        {
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, Enabled ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
                (TextAlign == ContentAlignment.MiddleLeft ? TextFormatFlags.LeftAndRightPadding : TextFormatFlags.HorizontalCenter));
        }
    }
}
