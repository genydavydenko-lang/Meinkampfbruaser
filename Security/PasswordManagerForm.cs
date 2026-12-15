using Browser;
using System.Drawing;
using Browser.Theming;

namespace Browser.Security;

internal sealed class PasswordManagerForm : Form
{
    private readonly PasswordVault _vault = new();
    private readonly DataGridView _grid = new();
    private readonly ComboBox _source = new();
    private readonly Label _status = new();
    private readonly string _theme;
    private readonly bool _embedded;
    private readonly FlowLayoutPanel _embeddedList = new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        AutoScroll = true,
        Padding = new Padding(0, 4, 4, 4),
        BackColor = Color.Transparent
    };

    public PasswordManagerForm(string theme, bool embedded = false)
    {
        _theme = theme;
        _embedded = embedded;
        Text = "Пароли — PacketStauzer";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = embedded ? FormBorderStyle.None : FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = embedded ? new Size(340, 540) : new Size(820, 560);
        Font = new Font("Segoe UI", 9.5f);
        if (_embedded) BuildEmbeddedUi();
        else BuildUi();
        RefreshRows();
    }

    private void BuildEmbeddedUi()
    {
        var palette = GlassTheme.Get(_theme);
        BackColor = palette.Surface;
        ForeColor = palette.Text;
        Padding = new Padding(14, 12, 14, 14);

        var header = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Color.Transparent };
        header.Controls.Add(new Label
        {
            Text = "Сохранённые аккаунты",
            AutoSize = true,
            Location = new Point(2, 0),
            Font = new Font("Segoe UI Semibold", 13f),
            ForeColor = palette.Text,
            BackColor = Color.Transparent
        });

        var columns = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 30,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent,
            Padding = new Padding(8, 0, 8, 0)
        };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
        foreach (var caption in new[] { "САЙТ", "ЛОГИН", "ИСТОЧНИК" })
            columns.Controls.Add(new Label
            {
                Text = caption,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = palette.Muted,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI Semibold", 7.5f)
            });

        var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = Padding.Empty };
        host.Controls.Add(_embeddedList);
        Controls.Add(host);
        Controls.Add(columns);
        Controls.Add(header);
    }

    private void BuildUi()
    {
        var palette = GlassTheme.Get(_theme);
        BackColor = palette.Window;
        ForeColor = palette.Text;
        Padding = new Padding(12);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = palette.Window,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));

        var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
        var title = new Label
        {
            Text = "Хранилище паролей",
            Font = new Font("Segoe UI Semibold", 18),
            ForeColor = palette.Text,
            Location = new Point(2, 0),
            AutoSize = true
        };
        var subtitle = new Label
        {
            Text = "Шифрование DPAPI · доступно только вашей учётной записи Windows",
            ForeColor = palette.Muted,
            Font = new Font("Segoe UI", 8.5f),
            Location = new Point(4, 36),
            Size = new Size(700, 28),
            AutoEllipsis = true
        };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        layout.Controls.Add(header, 0, 0);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoScroll = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 4, 0, 4),
            Margin = Padding.Empty
        };
        _source.DropDownStyle = ComboBoxStyle.DropDownList;
        _source.Items.AddRange(new object[] { "Google Chrome", "Microsoft Edge", "Mozilla Firefox", "Другой браузер / CSV" });
        _source.SelectedIndex = 0;
        _source.Width = 150;
        _source.Height = 34;
        _source.BackColor = palette.Input;
        _source.ForeColor = palette.Text;
        _source.Font = new Font("Segoe UI", 8.5f);
        toolbar.Controls.Add(_source);

        var import = MakeButton("Импорт CSV", palette.Accent, Color.White);
        import.Size = new Size(110, 34);
        import.Click += (_, _) => ImportPasswords();
        toolbar.Controls.Add(import);

        var delete = MakeButton("Удалить", palette.Surface, palette.Text);
        delete.Size = new Size(86, 34);
        delete.Click += (_, _) => DeleteSelected();
        toolbar.Controls.Add(delete);

        var copy = MakeButton("Копировать", palette.Surface, palette.Text);
        copy.Size = new Size(104, 34);
        copy.Click += (_, _) => CopySelected();
        toolbar.Controls.Add(copy);
        layout.Controls.Add(toolbar, 0, 1);

        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.ReadOnly = true;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BackgroundColor = palette.Surface;
        _grid.BorderStyle = BorderStyle.None;
        _grid.GridColor = palette.Border;
        _grid.EnableHeadersVisualStyles = false;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _grid.ColumnHeadersHeight = 34;
        _grid.RowTemplate.Height = 32;
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = palette.Surface,
            ForeColor = palette.Text,
            SelectionBackColor = palette.Hover,
            SelectionForeColor = palette.Text,
            Padding = new Padding(7, 0, 5, 0),
            Font = new Font("Segoe UI", 8.5f)
        };
        _grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = palette.Glass,
            ForeColor = palette.Text,
            SelectionBackColor = palette.Hover,
            SelectionForeColor = palette.Text
        };
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = palette.Chrome,
            ForeColor = palette.Muted,
            Font = new Font("Segoe UI Semibold", 8f),
            Padding = new Padding(7, 0, 5, 0)
        };
        _grid.Columns.Add("Site", "Сайт");
        _grid.Columns.Add("Username", "Логин");
        _grid.Columns.Add("Source", "Источник");
        _grid.Columns.Add("Id", "ID");
        _grid.Columns["Site"]!.FillWeight = 35;
        _grid.Columns["Username"]!.FillWeight = 38;
        _grid.Columns["Source"]!.FillWeight = 27;
        _grid.Columns["Id"]!.Visible = false;
        layout.Controls.Add(_grid, 0, 2);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(2, 6, 2, 0) };
        var help = new Label
        {
            Text = "CSV содержит пароли в открытом виде. После импорта удалите исходный файл.",
            ForeColor = palette.Muted,
            Font = new Font("Segoe UI", 8f),
            Dock = DockStyle.Top,
            Height = 32,
            AutoEllipsis = true
        };
        _status.Dock = DockStyle.Fill;
        _status.ForeColor = palette.Muted;
        _status.Font = new Font("Segoe UI", 8.5f);
        footer.Controls.Add(_status);
        footer.Controls.Add(help);
        layout.Controls.Add(footer, 0, 3);

        Controls.Add(layout);
    }

    public void RefreshEmbedded() => RefreshRows();

    private static Button MakeButton(string text, Color fill, Color fore) => new()
    {
        Text = text, FlatStyle = FlatStyle.Flat, BackColor = fill, ForeColor = fore,
        Font = new Font("Segoe UI Semibold", 9), Cursor = Cursors.Hand
    };

    private void ImportPasswords()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Выберите CSV-файл экспорта паролей",
            Filter = "CSV-файлы (*.csv)|*.csv|Все файлы (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var count = _vault.ImportCsv(dialog.FileName, _source.SelectedItem?.ToString() ?? "CSV");
            RefreshRows();
            _status.Text = $"Импортировано или обновлено записей: {count}. Исходный CSV удалите вручную.";
        }
        catch (Exception ex) { _status.Text = "Импорт не выполнен: " + ex.Message; }
    }

    private void RefreshRows()
    {
        var saved = _vault.Snapshot();
        if (_embedded)
        {
            var palette = GlassTheme.Get(_theme);
            _embeddedList.SuspendLayout();
            _embeddedList.Controls.Clear();
            if (saved.Count == 0)
            {
                _embeddedList.Controls.Add(new Label
                {
                    Text = "Сохранённых паролей пока нет",
                    Width = Math.Max(240, _embeddedList.ClientSize.Width - 12),
                    Height = 72,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = palette.Muted,
                    BackColor = Color.Transparent,
                    Font = new Font("Segoe UI", 9f)
                });
            }
            else
            {
                foreach (var item in saved)
                {
                    var card = new Panel
                    {
                        Width = Math.Max(250, _embeddedList.ClientSize.Width - 12),
                        Height = 58,
                        BackColor = Color.FromArgb(188, palette.Glass),
                        Margin = new Padding(0, 0, 0, 7),
                        Padding = new Padding(8, 4, 8, 4)
                    };
                    var row = new TableLayoutPanel
                    {
                        Dock = DockStyle.Fill,
                        ColumnCount = 3,
                        RowCount = 1,
                        BackColor = Color.Transparent,
                        Margin = Padding.Empty,
                        Padding = Padding.Empty
                    };
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27));
                    row.Controls.Add(new Label
                    {
                        Text = item.Site,
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleLeft,
                        AutoEllipsis = true,
                        ForeColor = palette.Text,
                        BackColor = Color.Transparent,
                        Font = new Font("Segoe UI Semibold", 8.5f)
                    }, 0, 0);
                    row.Controls.Add(new Label
                    {
                        Text = item.Username,
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleLeft,
                        AutoEllipsis = true,
                        ForeColor = palette.Text,
                        BackColor = Color.Transparent,
                        Font = new Font("Segoe UI", 8.2f)
                    }, 1, 0);
                    row.Controls.Add(new Label
                    {
                        Text = item.SourceBrowser,
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleLeft,
                        AutoEllipsis = true,
                        ForeColor = palette.Muted,
                        BackColor = Color.Transparent,
                        Font = new Font("Segoe UI", 7.5f)
                    }, 2, 0);
                    card.Controls.Add(row);
                    _embeddedList.Controls.Add(card);
                }
            }
            _embeddedList.ResumeLayout(true);
            _status.Text = string.Empty;
            return;
        }

        _grid.Rows.Clear();
        foreach (var item in saved)
            _grid.Rows.Add(item.Site, item.Username, item.SourceBrowser, item.Id);
        _status.Text = $"Сохранено записей: {_grid.Rows.Count}";
    }

    private string? SelectedId() => _grid.SelectedRows.Count == 0 ? null : _grid.SelectedRows[0].Cells["Id"].Value?.ToString();

    private void DeleteSelected()
    {
        var id = SelectedId();
        if (id is null) return;
        if (MessageBox.Show(this, "Удалить выбранный пароль из хранилища?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        _vault.Delete(id);
        RefreshRows();
    }

    private void CopySelected()
    {
        var id = SelectedId();
        if (id is null) return;
        var password = _vault.GetPassword(id);
        if (password is null) return;
        try { Clipboard.SetText(password); _status.Text = "Пароль скопирован. Очистите буфер обмена после использования."; }
        catch (Exception ex) { _status.Text = "Не удалось скопировать пароль: " + ex.Message; }
    }
}