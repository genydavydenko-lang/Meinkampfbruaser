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

    public PasswordManagerForm(string theme)
    {
        _theme = theme;
        Text = "Пароли — PacketStauzer";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(820, 560);
        Font = new Font("Segoe UI", 9.5f);
        BuildUi();
        RefreshRows();
    }

    private void BuildUi()
    {
        var palette = GlassTheme.Get(_theme);
        BackColor = palette.Window;
        ForeColor = palette.Text;
        var title = new Label { Text = "Хранилище паролей", Font = new Font("Segoe UI Semibold", 20), ForeColor = palette.Text, Location = new Point(24, 20), AutoSize = true };
        var subtitle = new Label { Text = "Пароли зашифрованы средствами Windows (DPAPI) и доступны только вашей учётной записи.", ForeColor = palette.Muted, Location = new Point(26, 58), AutoSize = true };
        Controls.Add(title); Controls.Add(subtitle);

        _source.DropDownStyle = ComboBoxStyle.DropDownList;
        _source.Items.AddRange(new object[] { "Google Chrome", "Microsoft Edge", "Mozilla Firefox", "Другой браузер / CSV" });
        _source.SelectedIndex = 0;
        _source.SetBounds(26, 104, 220, 36);
        _source.BackColor = palette.Input; _source.ForeColor = palette.Text;
        Controls.Add(_source);

        var import = MakeButton("Импортировать CSV", palette.Accent, Color.White);
        import.SetBounds(258, 104, 174, 36);
        import.Click += (_, _) => ImportPasswords();
        Controls.Add(import);

        var delete = MakeButton("Удалить выбранное", palette.Surface, palette.Text);
        delete.SetBounds(442, 104, 170, 36);
        delete.Click += (_, _) => DeleteSelected();
        Controls.Add(delete);

        var copy = MakeButton("Копировать пароль", palette.Surface, palette.Text);
        copy.SetBounds(622, 104, 170, 36);
        copy.Click += (_, _) => CopySelected();
        Controls.Add(copy);

        _grid.SetBounds(24, 158, 772, 310);
        _grid.AllowUserToAddRows = false; _grid.AllowUserToDeleteRows = false;
        _grid.ReadOnly = true; _grid.MultiSelect = false; _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.RowHeadersVisible = false; _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BackgroundColor = palette.Surface; _grid.BorderStyle = BorderStyle.None;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = palette.Chrome;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = palette.Text;
        _grid.DefaultCellStyle.BackColor = palette.Surface;
        _grid.DefaultCellStyle.ForeColor = palette.Text;
        _grid.DefaultCellStyle.SelectionBackColor = palette.Hover;
        _grid.DefaultCellStyle.SelectionForeColor = palette.Text;
        _grid.Columns.Add("Site", "Сайт");
        _grid.Columns.Add("Username", "Имя пользователя");
        _grid.Columns.Add("Source", "Источник");
        _grid.Columns.Add("Id", "ID");
        _grid.Columns["Id"]!.Visible = false;
        Controls.Add(_grid);

        var help = new Label
        {
            Text = "Сначала экспортируйте пароли в CSV в менеджере паролей выбранного браузера. CSV содержит открытые пароли: удалите его после переноса.",
            ForeColor = palette.Muted, Location = new Point(26, 477), Size = new Size(760, 36)
        };
        Controls.Add(help);
        _status.SetBounds(26, 520, 760, 24);
        _status.ForeColor = palette.Muted;
        Controls.Add(_status);
    }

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
        _grid.Rows.Clear();
        foreach (var item in _vault.Snapshot())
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