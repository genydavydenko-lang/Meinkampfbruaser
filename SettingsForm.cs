using System.Drawing;
using System.Drawing.Drawing2D;
using System.Net;
using System.Net.Http;
using System.ComponentModel;
using Browser.Theming;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Browser.Security;
using Browser.Updates;
using Browser.History;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Diagnostics;

namespace Browser;

internal sealed class SettingsForm : Form
{
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    private const string AppearancePage = "appearance";
    private const string HomePage = "home";
    private const string MemoryPage = "memory";
    private const string PrivacyPage = "privacy";
    private const string SecurityPage = "security";
    private const string UpdatesPage = "updates";

    private readonly BrowserSettings _settings;
    private readonly HistoryStore? _historyStore;
    private readonly string _originalTheme;
    private readonly Action? _themePreview;
    private readonly Panel _sidebar = new() { Dock = DockStyle.Left, Width = 222, Padding = new Padding(18, 22, 14, 18) };
    private readonly Panel _main = new() { Dock = DockStyle.Fill, Padding = new Padding(28, 54, 28, 18) };
    private readonly Panel _footer = new() { Dock = DockStyle.Bottom, Height = 78, Padding = new Padding(24, 10, 30, 10) };
    private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Label _brand = new() { Text = "PACKETSTAUZER", Dock = DockStyle.Top, Height = 58, Font = new Font("Segoe UI Semibold", 11.5f), TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _version = new() { Dock = DockStyle.Bottom, Height = 44, TextAlign = ContentAlignment.BottomLeft, Font = new Font("Segoe UI", 8.5f) };
    private readonly Button _appearanceNav;
    private readonly Button _homeNav;
    private readonly Button _memoryNav;
    private readonly Button _privacyNav;
    private readonly Button _securityNav;
    private readonly Button _updatesNav;
    private readonly TextBox _updateToken = new() { Width = 520, Height = 32, UseSystemPasswordChar = true, PlaceholderText = "github_pat_…" };
    private readonly CheckBox _clearUpdateToken = new() { AutoSize = true, Text = "Удалить сохранённый токен GitHub" };
    private readonly ThemedComboBox _theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly ThemedComboBox _searchEngine = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 320 };
    private readonly ToggleSwitch _dohToggle = new() { Size = new Size(48, 26) };
    private readonly ThemedComboBox _provider = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly TextBox _customDohUrl = new() { Width = 520, Height = 30, PlaceholderText = "https://dns.google/dns-query{?dns}" };
    private readonly ThemedComboBox _protocol = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
    private readonly ThemedComboBox _dohProtection = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 520 };
    private readonly Label _dohState = new() { AutoSize = true };
    private readonly Label _checkResult = new() { AutoSize = true };
    private readonly Label _diagOutput = new() { AutoSize = true, Font = new Font("Segoe UI", 9f) };
    private readonly LinkLabel _diagLink = new() { AutoSize = true, Text = "Открыть внешний тестерIP/DNS (ipleak.net)", LinkBehavior = LinkBehavior.HoverUnderline };
    private readonly FlowLayoutPanel _nav = new()
    {
        Dock = DockStyle.Top,
        Height = 360,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(0, 12, 0, 0)
    };
    private readonly Button _check;
    private readonly Button _save;
    private readonly Button _cancel;
    private ThemePreview? _preview;
    private string _page = AppearancePage;
    private bool _saved;
    private readonly Panel _titleBar = new() { Dock = DockStyle.Top, Height = 42 };
    private readonly Label _titleLabel = new() { TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill, Padding = new Padding(14, 0, 0, 0), Font = new Font("Segoe UI", 9.5f), BackColor = Color.Transparent };
    private readonly GlassButton _titleClose = new() { Text = "×", Dock = DockStyle.Right, Width = 46, CornerRadius = 12, Font = new Font("Segoe UI", 14f), Margin = new Padding(3), TabStop = false, BorderColor = Color.Transparent };

    public SettingsForm(BrowserSettings settings, Action? themePreview = null, HistoryStore? historyStore = null)
    {
        _settings = settings;
        _historyStore = historyStore;
        _originalTheme = settings.Theme;
        _themePreview = themePreview;

        Text = $"Настройки — PacketStauzer {AppInfo.Version}";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.None;
        MinimumSize = new Size(1060, 680);
        ClientSize = new Size(1180, 760);
        ShowInTaskbar = false;
        Font = new Font("Segoe UI", 9.5f);
        DoubleBuffered = true;

        _appearanceNav = MakeNavButton("Внешний вид", "◐");
        _homeNav = MakeNavButton("Главная страница", "⌂");
        _memoryNav = MakeNavButton("Память", "◷");
        _privacyNav = MakeNavButton("Конфиденциальность", "◇");
        _securityNav = MakeNavButton("Пароли и ключи", "⌘");
        _updatesNav = MakeNavButton("Обновления", "↻");
        _nav.Controls.AddRange(new Control[] { _appearanceNav, _homeNav, _memoryNav, _privacyNav, _securityNav, _updatesNav });
        _sidebar.Controls.Add(_nav);
        _pageHost.Resize += (_, _) => ResizeCurrentPage();
        _sidebar.Controls.Add(_version);
        _sidebar.Controls.Add(_brand);

        _main.Controls.Add(_pageHost);
        _save = MakeActionButton("Сохранить", true);
        _cancel = MakeActionButton("Отмена", false);
        _save.SetBounds(0, 14, 132, 40);
        _cancel.SetBounds(0, 14, 112, 40);
        _footer.Resize += (_, _) => LayoutFooter();
        _footer.Controls.Add(_save);
        _footer.Controls.Add(_cancel);

        Controls.Add(_main);
        Controls.Add(_footer);
        Controls.Add(_sidebar);

        _theme.Items.AddRange(new object[] { "Светлая", "Тёмная", "Системная", "По цвету страницы" });
        _theme.SelectedItem = settings.Theme;
        if (_theme.SelectedIndex < 0) _theme.SelectedItem = "Тёмная";
        _searchEngine.Items.AddRange(new object[] { "Яндекс (ya.ru)", "Локальный индекс (экспериментальный)" });
        _searchEngine.SelectedIndex = settings.SearchEngine == "LocalIndex" ? 1 : 0;
        _provider.Items.AddRange(new object[] { "Cloudflare", "Google", "Quad9", "Свой сервер" });
        _provider.SelectedItem = settings.DohProvider == "Custom" ? "Свой сервер" : settings.DohProvider;
        if (_provider.SelectedIndex < 0) _provider.SelectedItem = "Cloudflare";
        _dohProtection.Items.AddRange(new object[]
        {
            "Автоматический (DoH с системным резервом)",
            "Строгий (только DoH, без резерва)"
        });
        _dohProtection.SelectedIndex = settings.DohMode == "secure" ? 1 : 0;
        _protocol.Items.AddRange(new object[] { "HTTPS", "HTTP" });
        _protocol.SelectedItem = settings.DefaultProtocol == "http" ? "HTTP" : "HTTPS";
        _customDohUrl.Text = settings.CustomDohUrl;
        _customDohUrl.Width = 640;
        _check = MakeActionButton("Проверить соединение и DNS", false);
        _check.Size = new Size(230, 36);

        _theme.SelectedIndexChanged += (_, _) =>
        {
            _settings.Theme = _theme.SelectedItem?.ToString() ?? "Тёмная";
            ApplyPalette();
            _themePreview?.Invoke();
        };
        _dohToggle.Checked = settings.DohEnabled;
        _dohToggle.CheckedChanged += (_, _) => UpdateDohState();
        _provider.SelectedIndexChanged += (_, _) => UpdateDohState();
        _dohProtection.SelectedIndexChanged += (_, _) => UpdateDohState();
        UpdateDohState();
        _check.Click += async (_, _) => { await CheckConnectionAsync(); await FillIpDiagnosticsAsync(); };
        _diagLink.LinkClicked += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo { FileName = "https://ipleak.net/", UseShellExecute = true }); }
            catch { /* the link is optional */ }
        };

        _appearanceNav.Click += (_, _) => ShowPage(AppearancePage);
        _homeNav.Click += (_, _) => ShowPage(HomePage);
        _memoryNav.Click += (_, _) => ShowPage(MemoryPage);
        _privacyNav.Click += (_, _) => ShowPage(PrivacyPage);
        _securityNav.Click += (_, _) => ShowPage(SecurityPage);
        _updatesNav.Click += (_, _) => ShowPage(UpdatesPage);
        _save.Click += (_, _) => SaveSettings();
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        ShowPage(AppearancePage);
        ApplyPalette();
        UpdateDohState();
        FormClosing += (_, _) =>
        {
            if (_saved) return;
            _settings.Theme = _originalTheme;
            _themePreview?.Invoke();
        };

        // Borderless settings window: Windows no longer paints the bright native title strip.
        _titleLabel.Text = Text;
        _titleClose.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _titleBar.Controls.Add(_titleLabel);
        _titleBar.Controls.Add(_titleClose);
        _titleBar.MouseDown += DragWindow;
        _titleLabel.MouseDown += DragWindow;
        Controls.Add(_titleBar);
        _titleBar.BringToFront();

        Shown += (_, _) =>
        {
            LayoutFooter();
            GlassTheme.ApplyBackdrop(this);
            GlassTheme.SetRoundedCorners(this, true);
        };
    }

    private void DragWindow(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN / HTCAPTION
    }

    private void LayoutFooter()
    {
        _cancel.Left = _footer.ClientSize.Width - _cancel.Width - 24;
        _save.Left = _cancel.Left - _save.Width - 10;
    }

    private void ShowPage(string page)
    {
        _page = page;
        _pageHost.SuspendLayout();
        _pageHost.Controls.Clear();
        _diagOutput.Text = string.Empty;

        SetNavState(_appearanceNav, page == AppearancePage);
        SetNavState(_homeNav, page == HomePage);
        SetNavState(_memoryNav, page == MemoryPage);
        SetNavState(_privacyNav, page == PrivacyPage);
        SetNavState(_securityNav, page == SecurityPage);
        SetNavState(_updatesNav, page == UpdatesPage);

        var root = new Panel
        {
            Dock = DockStyle.Top,
            Width = Math.Max(600, _pageHost.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4),
            Height = Math.Max(640, _pageHost.ClientSize.Height),
            BackColor = _pageHost.BackColor,
            Tag = "settings-page-root"
        };
        _pageHost.Controls.Add(root);

        switch (page)
        {
            case HomePage:
                BuildHomePage(root);
                break;
            case MemoryPage:
                BuildMemoryPage(root);
                break;
            case PrivacyPage:
                BuildPrivacyPage(root);
                break;
            case SecurityPage:
                BuildSecurityPage(root);
                break;
            case UpdatesPage:
                BuildUpdatesPage(root);
                break;
            default:
                BuildAppearancePage(root);
                break;
        }

        var contentBottom = root.Controls.Cast<Control>().Where(control => control.Visible)
            .Select(control => control.Bottom).DefaultIfEmpty(0).Max();
        root.Height = Math.Max(_pageHost.ClientSize.Height, contentBottom + 28);
        _pageHost.AutoScrollMinSize = new Size(0, root.Height);
        _pageHost.ResumeLayout(true);
        ResizeCurrentPage();
        ApplyPalette();
    }

    /// <summary>Keeps cards inside the visible page width, including a vertical scrollbar.</summary>
    private void ResizeCurrentPage()
    {
        if (_pageHost.IsDisposed) return;
        var width = Math.Max(520, _pageHost.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
        foreach (Control root in _pageHost.Controls)
        {
            if (root.Width == width) continue;
            root.Width = width;
            foreach (Control card in root.Controls)
                if (card is GlassCard) card.Width = Math.Max(480, width);
        }
    }

    private void BuildAppearancePage(Control root)
    {
        AddHeader(root, "Внешний вид", "Светлая, тёмная, системная темы и тема по цвету открытой страницы.");
        var card = MakeCard(Math.Max(700, root.ClientSize.Width), 226);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);

        // The description stops before the preview column, so text never runs under the model.
        AddCaption(card, "Цветовая схема", "Изменяет оформление браузера и стартовой страницы.", 24, 25, 320);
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
        var previewTitle = new Label
        {
            Text = "ПРЕДПРОСМОТР",
            AutoSize = true,
            Location = new Point(384, 26),
            Font = new Font("Segoe UI Semibold", 8.5f),
            ForeColor = palette.Muted,
            BackColor = Color.Transparent
        };
        card.Controls.Add(previewTitle);
        _preview = new ThemePreview
        {
            Theme = _settings.Theme,
            Location = new Point(384, 46),
            Size = new Size(292, 152)
        };
        card.Controls.Add(_preview);
    }

    private void BuildHomePage(Control root)
    {
        AddHeader(root, "Главная страница", "Управление плитками быстрого доступа на странице новой вкладки.");
        var card = MakeCard(Math.Max(620, root.ClientSize.Width), 300);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);
        AddCaption(card, "Быстрый доступ", "Добавляйте сайты, меняйте названия, адреса и изображения плиток.", 24, 24);
        var edit = MakeActionButton("Редактировать плитки", true);
        edit.SetBounds(24, 112, 220, 42);
        edit.Click += (_, _) =>
        {
            using var editor = new QuickLinksEditorForm(_settings.Theme);
            if (editor.ShowDialog(this) == DialogResult.OK)
                MessageBox.Show(this, "Плитки сохранены. Изменения появятся в новых вкладках.",
                    "Главная страница", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        card.Controls.Add(edit);
        var note = new Label
        {
            Text = "Для сайтов без собственной картинки браузер автоматически подставляет favicon. Можно указать собственный HTTPS-адрес изображения.",
            Location = new Point(24, 174), Size = new Size(590, 52), BackColor = Color.Transparent,
            ForeColor = GlassTheme.Get(_settings.Theme).Muted
        };
        card.Controls.Add(note);
    }

    private void BuildMemoryPage(Control root)
    {
        AddHeader(root, "Память", "История посещений и поисковые запросы. Каждый переход по HTTP/HTTPS попадает в журнал.");
        var card = MakeCard(Math.Max(620, root.ClientSize.Width), 500);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);
        AddCaption(card, "История браузера", "Посещённые сайты и поисковые запросы хранятся отдельно.", 24, 20);

        var palette = GlassTheme.Get(_settings.Theme);
        DataGridView MakeGrid(string thirdColumn)
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = palette.Surface,
                BorderStyle = BorderStyle.None,
                GridColor = palette.Border,
                EnableHeadersVisualStyles = false,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                RowTemplate = { Height = 34 },
                ColumnHeadersHeight = 38,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = palette.Surface, ForeColor = palette.Text,
                    SelectionBackColor = palette.Hover, SelectionForeColor = palette.Text,
                    Padding = new Padding(10, 0, 8, 0), Font = new Font("Segoe UI", 9.2f)
                },
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = palette.Glass, ForeColor = palette.Text,
                    SelectionBackColor = palette.Hover, SelectionForeColor = palette.Text
                },
                ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = palette.Chrome, ForeColor = palette.Muted,
                    Font = new Font("Segoe UI Semibold", 8.5f),
                    Padding = new Padding(10, 0, 8, 0)
                }
            };
            grid.Columns.Add("Date", "Дата");
            grid.Columns.Add("Time", "Время");
            grid.Columns.Add("Value", thirdColumn);
            grid.Columns["Date"]!.FillWeight = 22;
            grid.Columns["Time"]!.FillWeight = 17;
            grid.Columns["Value"]!.FillWeight = 61;
            grid.Columns["Date"]!.MinimumWidth = 92;
            grid.Columns["Time"]!.MinimumWidth = 84;
            grid.Columns["Value"]!.MinimumWidth = 120;
            grid.ScrollBars = ScrollBars.Vertical;
            return grid;
        }

        var visits = MakeGrid("Сайт / адрес");
        var queries = MakeGrid("Поисковый запрос");
        var tabs = new TabControl
        {
            Location = new Point(24, 86),
            Size = new Size(Math.Max(560, card.Width - 48), 302),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        var visitsPage = new TabPage("Посещения") { BackColor = palette.Surface, Padding = new Padding(2) };
        var queriesPage = new TabPage("Поиски") { BackColor = palette.Surface, Padding = new Padding(2) };
        visitsPage.Controls.Add(visits);
        queriesPage.Controls.Add(queries);
        tabs.TabPages.Add(visitsPage);
        tabs.TabPages.Add(queriesPage);
        card.Controls.Add(tabs);

        void RefreshRows()
        {
            visits.Rows.Clear();
            foreach (var entry in _historyStore?.Snapshot() ?? Array.Empty<HistoryEntry>())
            {
                var local = entry.VisitedAtUtc.ToLocalTime();
                visits.Rows.Add(local.ToString("dd.MM.yyyy"), local.ToString("HH:mm:ss"), entry.Title + "  ·  " + entry.Url);
            }
            queries.Rows.Clear();
            foreach (var entry in SearchQueryStore.Snapshot())
            {
                var local = entry.SearchedAtUtc.ToLocalTime();
                queries.Rows.Add(local.ToString("dd.MM.yyyy"), local.ToString("HH:mm:ss"), entry.Query);
            }
        }
        RefreshRows();

        var clearCurrent = MakeActionButton("Очистить список", false);
        clearCurrent.SetBounds(24, 412, 138, 38);
        clearCurrent.Click += (_, _) =>
        {
            if (tabs.SelectedIndex == 0)
            {
                if (MessageBox.Show(this, "Удалить всю историю посещений?", "Очистка истории",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                _historyStore?.Clear();
            }
            else
            {
                if (MessageBox.Show(this, "Удалить все поисковые запросы?", "Очистка запросов",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                SearchQueryStore.Clear();
                _historyStore?.ClearSearchEntries();
            }
            RefreshRows();
        };
        card.Controls.Add(clearCurrent);

        var period = new ThemedComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(172, 412),
            Size = new Size(112, 38),
            Font = new Font("Segoe UI", 9.2f)
        };
        period.Items.AddRange(new object[] { "7 дней", "30 дней", "90 дней", "Всё" });
        period.SelectedIndex = 1;
        StyleInput(period);
        card.Controls.Add(period);

        var clearPeriod = MakeActionButton("Очистить период", false);
        clearPeriod.SetBounds(290, 412, 146, 38);
        clearPeriod.Click += (_, _) =>
        {
            var selected = period.SelectedItem?.ToString() ?? "30 дней";
            if (MessageBox.Show(this, $"Удалить записи за период: {selected}?",
                "Очистка периода", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            if (selected == "Всё")
            {
                if (tabs.SelectedIndex == 0) _historyStore?.Clear();
                else
                {
                    SearchQueryStore.Clear();
                    _historyStore?.ClearSearchEntries();
                }
            }
            else
            {
                var days = selected == "7 дней" ? 7 : selected == "90 дней" ? 90 : 30;
                if (tabs.SelectedIndex == 0) _historyStore?.ClearLastDays(days);
                else
                {
                    SearchQueryStore.ClearLastDays(days);
                    _historyStore?.ClearSearchEntries(days);
                }
            }
            RefreshRows();
        };
        card.Controls.Add(clearPeriod);

        var clearAll = MakeActionButton("Очистить всё", true);
        clearAll.SetBounds(444, 412, 142, 38);
        clearAll.Click += (_, _) =>
        {
            var answer = MessageBox.Show(this,
                "Будут удалены история сайтов, поисковые запросы, сохранённые пароли и GitHub-токен обновлений. Это действие нельзя отменить.",
                "Полная очистка данных", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            SearchQueryStore.Clear();
            _historyStore?.Clear();
            new PasswordVault().ClearAll();
            UpdateService.SaveToken(_settings, string.Empty);
            _settings.Save();
            RefreshRows();
            MessageBox.Show(this, "История, запросы, пароли и сохранённый токен очищены.",
                "Очистка завершена", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        card.Controls.Add(clearAll);
    }

    private void BuildPrivacyPage(Control root)
    {
        AddHeader(root, "Конфиденциальность", "DNS-запросы через HTTPS и поведение при сбое защищённого резолвера.");
        var card = MakeCard(Math.Max(700, root.ClientSize.Width), 875);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);

        var toggleTitle = new Label
        {
            Text = "DNS over HTTPS",
            AutoSize = true,
            Location = new Point(24, 30),
            Font = new Font("Segoe UI Semibold", 10.5f),
            BackColor = Color.Transparent
        };
        var toggleHint = new Label
        {
            Text = "DNS-запросы направляются выбранному HTTPS-резолверу. Выберите, что делать, если он недоступен.",
            AutoSize = true,
            Location = new Point(24, 56),
            Font = new Font("Segoe UI", 8.8f),
            BackColor = Color.Transparent
        };
        _dohToggle.Location = new Point(28, 86);
        card.Controls.Add(toggleTitle);
        card.Controls.Add(toggleHint);
        card.Controls.Add(_dohToggle);

        AddField(card, "Поставщик DNS", "Cloudflare, Google, Quad9 или собственный HTTPS-резолвер.", _provider, 128, 280);
        AddField(card, "Свой HTTPS-адрес DNS", "Нужен адрес DoH endpoint, а не адрес обычного сайта.", _customDohUrl, 216, 520);
        AddField(card, "Защита при сбое", "Автоматический режим допускает обычный DNS как резерв; строгий режим не допускает отката.", _dohProtection, 304, 520);
        AddField(card, "Протокол по умолчанию", "Для адресов, введённых без http:// или https://.", _protocol, 392, 280);

        _check.Location = new Point(24, 484);
        _checkResult.Location = new Point(270, 494);
        _checkResult.MaximumSize = new Size(540, 0);
        card.Controls.Add(_check);
        card.Controls.Add(_checkResult);

        _diagLink.Location = new Point(24, 540);
        _diagLink.LinkColor = GlassTheme.Get(_settings.Theme).Accent;
        card.Controls.Add(_diagLink);

        _diagOutput.Location = new Point(24, 576);
        _diagOutput.MaximumSize = new Size(760, 0);
        _diagOutput.ForeColor = GlassTheme.Get(_settings.Theme).Text;
        _diagOutput.BackColor = Color.Transparent;
        card.Controls.Add(_diagOutput);

        _dohState.Location = new Point(24, 738);
        _dohState.MaximumSize = new Size(Math.Max(500, card.Width - 48), 0);
        card.Controls.Add(_dohState);

        var note = new Label
        {
            Text = "Изменение DNS-провайдера или режима применится после перезапуска браузера. Автоматический режим повышает доступность, но при сбое резолвера может отправить запрос обычному DNS; строгий режим не делает такой откат. DNS over HTTPS не меняет внешний IP, ASN и маршрут трафика.",
            AutoSize = false,
            Size = new Size(Math.Max(500, card.Width - 48), 64),
            Location = new Point(24, 782),
            BackColor = Color.Transparent,
            Tag = "muted"
        };
        card.Controls.Add(note);
    }

    private void BuildSecurityPage(Control root)
    {
        AddHeader(root, "Пароли и ключи", "Импортируйте сохранённые логины из других браузеров в защищённое хранилище.");
        var card = MakeCard(Math.Max(620, root.ClientSize.Width), 236);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);
        AddCaption(card, "Зашифрованное хранилище", "Данные защищаются DPAPI Windows и привязаны к текущей учётной записи.", 24, 24);
        var open = MakeActionButton("Открыть хранилище паролей", true);
        open.SetBounds(24, 112, 250, 42);
        open.Click += (_, _) => { using var manager = new PasswordManagerForm(_settings.Theme); manager.ShowDialog(this); };
        card.Controls.Add(open);
        var note = new Label
        {
            Text = "Перенос выполняется через CSV-экспорт выбранного браузера. Пароли не сохраняются в открытом виде на диске.",
            Location = new Point(24, 170), Size = new Size(560, 42), BackColor = Color.Transparent,
            ForeColor = GlassTheme.Get(_settings.Theme).Muted
        };
        card.Controls.Add(note);
    }

    private void BuildUpdatesPage(Control root)
    {
        AddHeader(root, "Обновления", "Автоматическая проверка публичных релизов PacketStauzer на GitHub.");
        var card = MakeCard(Math.Max(620, root.ClientSize.Width), 430);
        card.Location = new Point(0, 100);
        root.Controls.Add(card);
        AddCaption(card, "Состояние браузера", "Версия, канал сборки и расписание автоматической проверки обновлений.", 24, 22);
        var installed = new Label
        {
            Text = $"Установлена версия {AppInfo.Version}",
            Location = new Point(24, 90),
            Size = new Size(520, 24),
            Font = new Font("Segoe UI Semibold", 10f),
            ForeColor = GlassTheme.Get(_settings.Theme).Text,
            BackColor = Color.Transparent
        };
        var schedule = new Label
        {
            Text = "Проверка релизов выполняется при запуске браузера и затем каждый час. Установка начинается только после вашего подтверждения.",
            Location = new Point(24, 118),
            Size = new Size(Math.Max(420, card.Width - 48), 30),
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = GlassTheme.Get(_settings.Theme).Muted,
            BackColor = Color.Transparent,
            AutoEllipsis = true
        };
        card.Controls.Add(installed);
        card.Controls.Add(schedule);
        AddCaption(card, "Доступ к GitHub", "Токен необязателен для публичных релизов. Он лишь повышает лимит запросов к API.", 24, 150);
        _updateToken.SetBounds(24, 232, Math.Min(650, card.Width - 48), 40);
        StyleInput(_updateToken);
        card.Controls.Add(_updateToken);
        _clearUpdateToken.Location = new Point(24, 280);
        _clearUpdateToken.ForeColor = GlassTheme.Get(_settings.Theme).Text;
        _clearUpdateToken.BackColor = Color.Transparent;
        card.Controls.Add(_clearUpdateToken);
        var check = MakeActionButton("Проверить обновления", false);
        check.SetBounds(24, 326, 210, 40);
        check.Click += async (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_updateToken.Text))
            {
                UpdateService.SaveToken(_settings, _updateToken.Text.Trim());
                _settings.Save();
                _updateToken.Clear();
            }
            if (_clearUpdateToken.Checked)
            {
                UpdateService.SaveToken(_settings, string.Empty);
                _settings.Save();
                _clearUpdateToken.Checked = false;
            }
            try
            {
                check.Enabled = false;
                var result = await UpdateService.CheckAsync(_settings);
                MessageBox.Show(this, result.Update is null ? result.Message ?? "Обновлений нет." : $"Доступна версия {result.Update.Version}. Установка появится в панели браузера.",
                    "PacketStauzer Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, "Не удалось проверить обновления: " + ex.Message, "PacketStauzer Update", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { check.Enabled = true; }
        };
        card.Controls.Add(check);
        var info = new Label
        {
            Text = "При желании можно указать Fine-grained token с Contents: Read, чтобы повысить лимит запросов. Поле можно оставить пустым. Токен сохраняется с защитой Windows DPAPI и не нужен для скачивания публичных релизов.",
            Location = new Point(250, 320), Size = new Size(Math.Max(240, card.Width - 274), 72), BackColor = Color.Transparent,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = GlassTheme.Get(_settings.Theme).Muted
        };
        card.Controls.Add(info);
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
            AutoSize = false,
            Location = new Point(2, 52),
            Size = new Size(Math.Max(320, parent.ClientSize.Width - 16), 38),
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = GlassTheme.Get(_settings.Theme).Muted,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            Tag = "muted"
        };
        parent.Controls.Add(heading);
        parent.Controls.Add(sub);
    }

    private void AddCaption(Control parent, string title, string description, int x, int y, int maxWidth = 0)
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
            AutoSize = false,
            Location = new Point(x, y + 28),
            Size = new Size(maxWidth > 0 ? maxWidth : Math.Max(220, parent.ClientSize.Width - x - 24), 38),
            Font = new Font("Segoe UI", 8.8f),
            ForeColor = GlassTheme.Get(_settings.Theme).Muted,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            Tag = "muted"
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
            AutoSize = false,
            Location = new Point(24, y + 25),
            Size = new Size(Math.Max(220, parent.ClientSize.Width - 48), 20),
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = palette.Muted,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            Tag = "muted"
        };
        input.SetBounds(24, y + 47, Math.Min(width, Math.Max(180, parent.ClientSize.Width - 48)), 36);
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
            BackColor = palette.Surface,
            OutsideColor = palette.Window,
            FillTop = palette.Surface,
            FillBottom = palette.Surface,
            BorderColor = palette.Border,
            Radius = UiRadius.Card,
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
        if (input is ThemedComboBox combo)
        {
            combo.FlatStyle = FlatStyle.Flat;
            combo.DrawMode = DrawMode.OwnerDrawFixed;
            combo.ItemHeight = 27;
            combo.IntegralHeight = false;
            combo.DropDownHeight = 220;
            combo.FieldColor = palette.Input;
            combo.TextColor = palette.Text;
            combo.BorderColor = palette.Border;
            combo.HoverColor = palette.Hover;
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
        var textBounds = Rectangle.Inflate(e.Bounds, -9, 0);
        textBounds.Width = Math.Max(0, textBounds.Width - 26);
        if (!string.IsNullOrEmpty(itemText))
            TextRenderer.DrawText(e.Graphics, itemText, combo.Font, textBounds, palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private Button MakeNavButton(string text, string glyph)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        var button = new GlassButton
        {
            Text = glyph + "   " + text,
            BackColor = palette.Chrome,
            Size = new Size(190, 44),
            IsFlat = true,
            FillTop = palette.Chrome,
            FillBottom = palette.Chrome,
            BorderColor = Color.Transparent,
            HoverTint = palette.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 4, 0, 4),
            CornerRadius = 12
        };
        GlassTheme.ApplyRoundedRegion(button, 12);
        return button;
    }

    /// <summary>Settings navigation is transparent: no gradient, one quiet tint for the selected page.</summary>
    private void SetNavState(Button button, bool selected)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        if (button is GlassButton glass)
        {
            // Unselected items are transparent; only the selected page gets one quiet solid tint.
            glass.IsFlat = !selected;
            // The clear colour must always be the fresh sidebar colour, never a stale theme value.
            glass.BackColor = palette.Chrome;
            glass.FillTop = selected ? palette.Hover : palette.Chrome;
            glass.FillBottom = selected ? palette.Hover : palette.Chrome;
            glass.BorderColor = selected ? GlassButton.Blend(palette.Border, palette.Accent, .25f) : Color.Transparent;
            glass.HoverTint = selected ? palette.Accent : palette.Text;
            glass.Invalidate();
        }
        button.ForeColor = selected ? palette.Accent : palette.Text;
    }

    private Button MakeActionButton(string text, bool primary)
    {
        var palette = GlassTheme.Get(_settings.Theme);
        return new GlassButton
        {
            Text = text,
            Size = new Size(primary ? 132 : 112, 40),
            Font = new Font("Segoe UI Semibold", 9.5f),
            Cursor = Cursors.Hand,
            CornerRadius = 11,
            TabStop = false,
            // Primary action is one solid accent plate; every other action stays transparent with an outline.
            IsFlat = !primary,
            Tag = primary ? "primary" : "secondary",
            ForeColor = primary ? Color.White : palette.Text,
            FillTop = primary ? palette.Accent : palette.Surface,
            FillBottom = primary ? palette.Accent : palette.Surface,
            BorderColor = primary ? Color.Transparent : palette.Border,
            HoverTint = primary ? Color.White : palette.Accent,
            BackColor = primary ? palette.Window : palette.Chrome
        };
    }

    private void ApplyPalette()
    {
        var palette = GlassTheme.Get(_settings.Theme);
        BackColor = palette.Window;
        ForeColor = palette.Text;
        _sidebar.BackColor = palette.Chrome;
        _nav.BackColor = palette.Chrome;
        _pageHost.BackColor = palette.Window;
        _titleBar.BackColor = palette.Chrome;
        _titleLabel.ForeColor = palette.Text;
        _titleClose.BackColor = palette.Chrome;
        _titleClose.IsFlat = false;
        _titleClose.FillTop = palette.Chrome;
        _titleClose.FillBottom = palette.Chrome;
        _titleClose.ForeColor = palette.Text;
        _titleClose.HoverTint = Color.FromArgb(220, 80, 80);
        _titleClose.BorderColor = Color.Transparent;
        _titleClose.Invalidate();
        GlassTheme.ApplyRoundedRegion(_titleClose, _titleClose.CornerRadius);
        _main.BackColor = palette.Window;
        _footer.BackColor = palette.Chrome;
        _pageHost.BackColor = palette.Surface;
        _version.Text = $"Версия {AppInfo.Version}\r\nСборка {AppInfo.BuildDate}";
        _version.ForeColor = palette.Muted;
        _version.BackColor = Color.Transparent;
        StyleActionButton(_save, true, palette);
        StyleActionButton(_cancel, false, palette);
        StyleActionButton(_check, false, palette);
        if (_preview is not null)
        {
            _preview.Theme = _settings.Theme;
            _preview.Invalidate();
        }
        _brand.ForeColor = palette.Accent;
        _brand.BackColor = Color.Transparent;

        foreach (var button in new[] { _appearanceNav, _homeNav, _memoryNav, _privacyNav, _securityNav, _updatesNav })
            SetNavState(button, button == (_page == AppearancePage ? _appearanceNav :
                _page == HomePage ? _homeNav : _page == MemoryPage ? _memoryNav :
                _page == PrivacyPage ? _privacyNav : _page == SecurityPage ? _securityNav : _updatesNav));

        foreach (Control control in _pageHost.Controls)
            ApplyControlPalette(control, palette);

        foreach (var combo in new[] { _theme, _searchEngine, _provider, _protocol })
        {
            combo.BackColor = palette.Input;
            combo.ForeColor = palette.Text;
            combo.FieldColor = palette.Input;
            combo.TextColor = palette.Text;
            combo.BorderColor = palette.Border;
            combo.HoverColor = palette.Hover;
            combo.Invalidate();
        }
        _customDohUrl.BackColor = palette.Input;
        _customDohUrl.ForeColor = palette.Text;
        _dohToggle.TrackOn = palette.Accent;
        _dohToggle.TrackOff = palette.Border;
        _dohToggle.BackColor = palette.Surface;
        _dohState.ForeColor = palette.Muted;
        _dohState.BackColor = Color.Transparent;
        _diagLink.LinkColor = palette.Accent;
        _diagLink.ActiveLinkColor = palette.Accent;
        _diagLink.BackColor = Color.Transparent;
        _diagOutput.ForeColor = palette.Text;
        _diagOutput.BackColor = Color.Transparent;
        _clearUpdateToken.ForeColor = palette.Text;
        _clearUpdateToken.BackColor = Color.Transparent;
        if (_pageHost.Controls.Count > 0) ResizeCurrentPage();
        Invalidate(true);
        _pageHost.Invalidate(true);
        _sidebar.Invalidate(true);
    }

    private void StyleActionButton(Button button, bool primary, GlassPalette palette)
    {
        if (button is not GlassButton glass) return;
        glass.BackColor = primary ? palette.Window : palette.Chrome;
        glass.ForeColor = primary ? Color.White : palette.Text;
        // Solid fill for the primary action; the rest stay transparent with a quiet outline.
        glass.IsFlat = !primary;
        glass.Tag = primary ? "primary" : "secondary";
        glass.FillTop = primary ? palette.Accent : palette.Surface;
        glass.FillBottom = primary ? palette.Accent : palette.Surface;
        glass.BorderColor = primary ? Color.Transparent : palette.Border;
        glass.HoverTint = primary ? Color.White : palette.Accent;
        glass.Invalidate();
    }

    private static void ApplyControlPalette(Control control, GlassPalette palette)
    {
        if (control is GlassCard card)
        {
            card.BackColor = palette.Surface;
            card.OutsideColor = palette.Window;
            card.FillTop = palette.Surface;
            card.FillBottom = palette.Surface;
            card.BorderColor = palette.Border;
            card.Invalidate();
        }
        else if (control is Label label)
        {
            label.ForeColor = Equals(label.Tag, "muted") || label.Text == "ПОЗЖЕ" || label.Text == "ПРЕДПРОСМОТР"
                ? palette.Muted
                : palette.Text;
            if (label.Text == "ПОЗЖЕ")
            {
                label.BackColor = palette.Glass;
                label.ForeColor = palette.Accent;
            }
        }
        else if (control is GlassButton button)
        {
            var primary = Equals(button.Tag, "primary");
            button.BackColor = button.Parent?.BackColor ?? palette.Surface;
            button.ForeColor = primary ? Color.White : palette.Text;
            button.IsFlat = !primary;
            button.FillTop = primary ? palette.Accent : palette.Surface;
            button.FillBottom = primary ? palette.Accent : palette.Surface;
            button.BorderColor = primary ? Color.Transparent : palette.Border;
            button.HoverTint = primary ? Color.White : palette.Accent;
            button.FlatAppearance.BorderColor = button.BackColor;
            button.FlatAppearance.MouseOverBackColor = button.BackColor;
            button.FlatAppearance.MouseDownBackColor = button.BackColor;
            button.Invalidate();
        }
        else if (control is ThemedComboBox combo)
        {
            combo.BackColor = palette.Input;
            combo.ForeColor = palette.Text;
            combo.FieldColor = palette.Input;
            combo.TextColor = palette.Text;
            combo.BorderColor = palette.Border;
            combo.HoverColor = palette.Hover;
            combo.Invalidate();
        }
        else if (control is TextBox textBox)
        {
            textBox.BackColor = palette.Input;
            textBox.ForeColor = palette.Text;
        }
        else if (control is CheckBox checkBox)
        {
            checkBox.ForeColor = palette.Text;
            checkBox.BackColor = Color.Transparent;
        }
        else if (control is LinkLabel link)
        {
            link.LinkColor = palette.Accent;
            link.ActiveLinkColor = palette.Accent;
            link.BackColor = Color.Transparent;
        }
        else if (control is ToggleSwitch toggle)
        {
            toggle.TrackOn = palette.Accent;
            toggle.TrackOff = palette.Border;
            toggle.Knob = Color.White;
            toggle.BackColor = palette.Surface;
            toggle.Invalidate();
        }
        else if (control is Panel panel && panel.Tag?.ToString() == "settings-page-root")
        {
            panel.BackColor = palette.Window;
        }

        foreach (Control child in control.Controls)
            ApplyControlPalette(child, palette);
    }

    /// <summary>Shows real public address data. Anything that can not be read is labelled as unknown.</summary>
    private async Task FillIpDiagnosticsAsync()
    {
        if (_diagOutput.IsDisposed) return;
        _check.Enabled = false;
        var palette = GlassTheme.Get(_settings.Theme);
        _diagOutput.ForeColor = palette.Text;
        _diagOutput.Text = "Определяю IPv4, IPv6 и сведения о провайдере…";
        const string unknown = "Не удалось определить";
        var ipv4 = unknown;
        var ipv6 = unknown;
        var isp = unknown;
        var region = unknown;
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PacketStauzer-Diagnostics/1.0");
            async Task<string?> TryGetAsync(string url)
            {
                try
                {
                    using var response = await client.GetAsync(url);
                    return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : null;
                }
                catch { return null; }
            }

            var v4Task = TryGetAsync("https://api.ipify.org?format=json");
            var v6Task = TryGetAsync("https://api6.ipify.org?format=json");
            var infoTask = TryGetAsync("https://ipwho.is/");
            await Task.WhenAll(v4Task, v6Task, infoTask);

            string? pending = null;
            if (!string.IsNullOrWhiteSpace(pending = await v4Task))
            {
                try { using var doc = JsonDocument.Parse(pending); if (doc.RootElement.TryGetProperty("ip", out var ip)) ipv4 = ip.GetString() ?? unknown; }
                catch { }
            }
            if (!string.IsNullOrWhiteSpace(pending = await v6Task))
            {
                try { using var doc = JsonDocument.Parse(pending); if (doc.RootElement.TryGetProperty("ip", out var ip)) ipv6 = ip.GetString() ?? unknown; }
                catch { }
            }
            else ipv6 = "Недоступен (нет IPv6-подключения или сервис не ответил)";
            if (!string.IsNullOrWhiteSpace(pending = await infoTask))
            {
                try
                {
                    using var doc = JsonDocument.Parse(pending);
                    var root = doc.RootElement;
                    if (!root.TryGetProperty("success", out var ok) || ok.GetBoolean())
                    {
                        if (root.TryGetProperty("country", out var c) && c.GetString() is { Length: > 0 } country)
                            region = country;
                        if (root.TryGetProperty("region", out var r) && r.GetString() is { Length: > 0 } reg)
                            region += ", " + reg;
                        if (root.TryGetProperty("connection", out var conn))
                        {
                            var ispParts = new List<string>();
                            if (conn.TryGetProperty("isp", out var i) && i.GetString() is { Length: > 0 } ispText) ispParts.Add(ispText);
                            if (conn.TryGetProperty("asn", out var a) && a.ValueKind == JsonValueKind.Number) ispParts.Add("AS" + a.GetRawText());
                            if (ispParts.Count > 0) isp = string.Join(" · ", ispParts);
                        }
                    }
                }
                catch { }
            }
        }
        catch { }
        if (isp == unknown && publicIpEmpty(ipv4, ipv6)) isp = unknown;
        var publicIp = ipv4 != unknown ? ipv4 : ipv6 != unknown && !ipv6.StartsWith("Недоступен") ? ipv6 : unknown;
        var providerName = _provider.SelectedItem?.ToString() ?? "Cloudflare";
        var dohLine = "не используется";
        if (_dohToggle.Checked)
        {
            try { dohLine = providerName + " — " + BuildDohTemplate(); }
            catch { dohLine = "некорректный адрес"; }
        }
        var lines = new List<string>
        {
            "IPv4: " + ipv4,
            "IPv6: " + ipv6,
            "Публичный IP: " + publicIp,
            "Провайдер / ASN: " + isp,
            "Страна / регион: " + region,
            "HTTPS и DNS: " + (string.IsNullOrWhiteSpace(_checkResult.Text) ? unknown : _checkResult.Text),
            "DNS: " + (_dohToggle.Checked ? "выбранный DoH-резолвер проверен отдельным DNS-запросом" : "системный DNS"),
            "DoH-провайдер: " + dohLine,
            "Режим DoH: " + (_dohToggle.Checked ? "strict (secure)" : "выключен"),
            "DNS-утечки: достоверно проверить из браузера нельзя — откройте внешний тестер по ссылке выше.",
            "Примечание: DoH не меняет публичный IP, ASN, провайдера и маршрут трафика.",
            "После сохранения выбранного DNS браузер автоматически перезапустится, чтобы применить новый DoH-провайдер."
        };
        if (_diagOutput.IsDisposed) return;
        _diagOutput.Text = string.Join(Environment.NewLine, lines);
        _check.Enabled = _dohToggle.Checked;
    }

    private static bool publicIpEmpty(string ipv4, string ipv6) => ipv4 == "Не удалось определить" && ipv6 == "Не удалось определить";

    private void UpdateDohState()
    {
        var enabled = _dohToggle.Checked;
        _provider.Enabled = enabled;
        _dohProtection.Enabled = enabled;
        _protocol.Enabled = true;
        var custom = _provider.SelectedItem?.ToString() == "Свой сервер";
        _customDohUrl.Enabled = enabled && custom;
        _check.Enabled = enabled;
        _checkResult.Text = string.Empty;
        var provider = _provider.SelectedItem?.ToString() ?? "Cloudflare";
        var strict = _dohProtection.SelectedIndex == 1;
        _dohState.Text = enabled
            ? strict
                ? $"Строгий DNS over HTTPS включён через {provider}. Если DoH недоступен, сайты не смогут разрешить домены."
                : $"Автоматический DNS over HTTPS включён через {provider}. При сбое DoH Chromium может перейти на системный DNS."
            : "DNS over HTTPS выключен. Используется системный DNS.";
    }

    /// <summary>Tests HTTPS navigation in a fresh WebView2 profile with the selected resolver settings.</summary>
    private async Task CheckConnectionAsync()
    {
        _check.Enabled = false;
        _checkResult.ForeColor = GlassTheme.Get(_settings.Theme).Muted;
        _checkResult.Text = "Проверяю DNS-резолвер и открытие ChatGPT в отдельном WebView2…";
        WebView2? probe = null;
        string? profileFolder = null;
        string? resolverWarning = null;
        try
        {
            var options = new CoreWebView2EnvironmentOptions();
            var mode = _dohProtection.SelectedIndex == 1 ? "secure" : "automatic";
            if (_dohToggle.Checked)
            {
                var template = BuildDohTemplate();
                try { await VerifyDohEndpointAsync(template); }
                catch (Exception ex)
                {
                    resolverWarning = ex.Message;
                    if (mode == "secure") throw;
                }
                options.AdditionalBrowserArguments =
                    $"--dns-over-https-mode={mode} --dns-over-https-templates=\"{BuildDohTemplate()}\"";
            }
            else
            {
                options.AdditionalBrowserArguments = "--dns-over-https-mode=off";
            }

            profileFolder = Path.Combine(Path.GetTempPath(), "PacketStauzer-DoHProbe-" + Guid.NewGuid().ToString("N"));
            var environment = await CoreWebView2Environment.CreateAsync(null, profileFolder, options);
            probe = new WebView2
            {
                Size = new Size(2, 2),
                Location = new Point(-8, -8),
                Visible = true,
                DefaultBackgroundColor = GlassTheme.Get(_settings.Theme).Page
            };
            Controls.Add(probe);
            await probe.EnsureCoreWebView2Async(environment);

            var completed = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var certificateError = false;
            var core = probe.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.ServerCertificateErrorDetected += (_, e) =>
            {
                certificateError = true;
                e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
            };
            core.NavigationCompleted += (_, e) => completed.TrySetResult(e);
            core.Navigate("https://chatgpt.com/");

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            CoreWebView2NavigationCompletedEventArgs navigation;
            try { navigation = await completed.Task.WaitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                throw new TimeoutException("ChatGPT не завершил загрузку в WebView2 за 30 секунд.");
            }

            if (!navigation.IsSuccess)
            {
                var reason = certificateError
                    ? "WebView2 отклонил сертификат HTTPS."
                    : "WebView2 вернул ошибку: " + navigation.WebErrorStatus + ".";
                throw new InvalidOperationException(reason);
            }

            _checkResult.ForeColor = ThemePalette.For(GlassTheme.IsDark(_settings.Theme) ? ThemeKind.Dark : ThemeKind.Light).Success;
            if (!_dohToggle.Checked)
                _checkResult.Text = "ChatGPT открылся в тестовом WebView2 через системные DNS-настройки.";
            else if (resolverWarning is not null)
                _checkResult.Text = "ChatGPT открылся в автоматическом режиме, но прямой тест выбранного DoH-сервера не прошёл. Браузер мог использовать системный DNS как резерв: " + resolverWarning;
            else
                _checkResult.Text = $"DoH endpoint {(_provider.SelectedItem?.ToString() ?? "Cloudflare")} вернул корректный DNS-ответ; отдельный WebView2 в режиме «{(mode == "secure" ? "строгий" : "автоматический")}» успешно открыл chatgpt.com. Это проверка подключения, а не packet-capture.";
        }
        catch (Exception ex)
        {
            _checkResult.ForeColor = Color.FromArgb(232, 118, 118);
            _checkResult.Text = "Проверка DNS/ChatGPT не пройдена: " + ex.Message;
        }
        finally
        {
            if (probe is not null)
            {
                Controls.Remove(probe);
                probe.Dispose();
            }
            if (!string.IsNullOrWhiteSpace(profileFolder))
            {
                try { Directory.Delete(profileFolder, true); } catch { }
            }
            _check.Enabled = _dohToggle.Checked;
        }
    }

    private async Task VerifyDohEndpointAsync(string template)
    {
        var query = new List<byte>
        {
            0x50, 0x53, // Query ID
            0x01, 0x00, // Recursion desired
            0x00, 0x01, // One question
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        };
        foreach (var label in "chatgpt.com".Split('.'))
        {
            query.Add((byte)label.Length);
            query.AddRange(System.Text.Encoding.ASCII.GetBytes(label));
        }
        query.AddRange(new byte[] { 0x00, 0x00, 0x01, 0x00, 0x01 });
        var packet = query.ToArray();
        var dnsValue = Convert.ToBase64String(packet).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var usesGet = template.Contains("{?dns}", StringComparison.Ordinal);
        var requestUri = usesGet ? template.Replace("{?dns}", "?dns=" + dnsValue, StringComparison.Ordinal) : template;

        using var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        using var request = new HttpRequestMessage(usesGet ? HttpMethod.Get : HttpMethod.Post, requestUri);
        request.Headers.Accept.ParseAdd("application/dns-message");
        if (!usesGet)
        {
            request.Content = new ByteArrayContent(packet);
            request.Content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse("application/dns-message");
        }

        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var answer = await response.Content.ReadAsByteArrayAsync();
        if (answer.Length < 12 || answer[0] != 0x50 || answer[1] != 0x53 || (answer[2] & 0x80) == 0)
            throw new InvalidOperationException("Сервер не вернул корректный DNS wire-ответ.");
        var responseCode = answer[3] & 0x0F;
        var answerCount = (answer[6] << 8) | answer[7];
        if (responseCode != 0 || answerCount == 0)
            throw new InvalidOperationException($"DNS-ответ для chatgpt.com не содержит успешной записи A (RCODE={responseCode}, ответов={answerCount}).");
    }

    private string BuildDohTemplate()
    {
        var provider = _provider.SelectedItem?.ToString() ?? "Cloudflare";
        var value = provider switch
        {
            "Google" => "https://dns.google/dns-query{?dns}",
            "Quad9" => "https://dns.quad9.net/dns-query{?dns}",
            "Свой сервер" => _customDohUrl.Text.Trim(),
            _ => "https://cloudflare-dns.com/dns-query{?dns}",
        };
        if (!IsValidCustomDohUrl(value))
            throw new InvalidOperationException("Укажите корректный HTTPS DoH endpoint.");
        return value;
    }

    private void SaveSettings()
    {
        _settings.Theme = _theme.SelectedItem?.ToString() ?? _settings.Theme;
        _settings.DohEnabled = _dohToggle.Checked;
        _settings.DohMode = _dohProtection.SelectedIndex == 1 ? "secure" : "automatic";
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

        if (_clearUpdateToken.Checked) UpdateService.SaveToken(_settings, string.Empty);
        else if (!string.IsNullOrWhiteSpace(_updateToken.Text)) UpdateService.SaveToken(_settings, _updateToken.Text.Trim());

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
        return uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(uri.Host) &&
               !value.Contains('"') && !value.Contains(' ') && !value.Contains('\r') && !value.Contains('\n');
    }
}

internal sealed class GlassCard : Panel
{
    private bool _clipRounded;

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = UiRadius.Card;
    /// <summary>Clipping is only needed for cards that float over another HWND (side panel, popup).
    /// Regular cards sit on a matching parent colour, so their anti-aliased edge stays clean.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ClipRounded
    {
        get => _clipRounded;
        set { _clipRounded = value; if (_clipRounded) UiGeometry.ApplyRoundedRegion(this, Radius); }
    }
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillTop { get; set; } = Color.FromArgb(45, 48, 65);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillBottom { get; set; } = Color.FromArgb(31, 33, 46);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(85, 87, 109);
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OutsideColor { get; set; } = Color.FromArgb(22, 24, 33);

    public GlassCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = SystemColors.Control;
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        if (_clipRounded) UiGeometry.ApplyRoundedRegion(this, Radius);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        // A clipped card fills its whole region with its own colour; no outside plate can leak
        // around the rounded edge as a dark or white corner.
        e.Graphics.Clear(_clipRounded ? FillBottom : OutsideColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var bounds = new RectangleF(.5f, .5f, Width - 1f, Height - 1f);
        using var path = CreatePath(bounds, Radius);
        if (FillTop == FillBottom)
        {
            using var brush = new SolidBrush(FillTop);
            e.Graphics.FillPath(brush, path);
        }
        else
        {
            using var brush = new LinearGradientBrush(bounds, FillTop, FillBottom, LinearGradientMode.Vertical);
            e.Graphics.FillPath(brush, path);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 2 || Height < 2) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using var path = CreatePath(new RectangleF(.5f, .5f, Width - 1f, Height - 1f), Radius);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
    }

    private static GraphicsPath CreatePath(RectangleF bounds, int radius) =>
        UiGeometry.Rounded(bounds, radius);
}
