using System.Drawing;
using System.Windows.Forms;

namespace Browser;

internal sealed record QuickLinkItem(string Title, string Url, string Initial, string? ImageData = null);

internal sealed class QuickLinksEditorForm : Form
{
    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = Color.FromArgb(24, 27, 37),
        BorderStyle = BorderStyle.None,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
    };

    public List<QuickLinkItem> Result { get; private set; } = new();

    public QuickLinksEditorForm(IReadOnlyList<QuickLinkItem> items)
    {
        Text = "Редактор главной страницы";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(720, 440);
        Size = new Size(900, 560);
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(24, 27, 37);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(39, 43, 58);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        _grid.DefaultCellStyle.BackColor = Color.FromArgb(29, 32, 44);
        _grid.DefaultCellStyle.ForeColor = Color.White;
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(80, 72, 125);
        _grid.DefaultCellStyle.SelectionForeColor = Color.White;
        _grid.RowTemplate.Height = 36;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "title", HeaderText = "Название", FillWeight = 30 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "url", HeaderText = "Адрес сайта", FillWeight = 52 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "image", HeaderText = "Изображение", FillWeight = 18, ReadOnly = true });

        foreach (var item in items)
        {
            var index = _grid.Rows.Add(item.Title, item.Url, string.IsNullOrWhiteSpace(item.ImageData) ? "Авто" : "Своё");
            _grid.Rows[index].Tag = item.ImageData;
        }

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 62, Padding = new Padding(12, 10, 12, 10), BackColor = Color.FromArgb(29, 32, 44) };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 430, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var add = MakeButton("＋ Добавить", 112);
        var remove = MakeButton("Удалить", 96);
        var image = MakeButton("Изображение…", 132);
        add.Click += (_, _) => AddRow();
        remove.Click += (_, _) => RemoveSelected();
        image.Click += (_, _) => ChooseImage();
        actions.Controls.AddRange(new Control[] { add, remove, image });

        var save = MakeButton("Сохранить", 116);
        save.Dock = DockStyle.Right;
        save.BackColor = Color.FromArgb(111, 92, 190);
        save.Click += (_, _) => SaveAndClose();
        var cancel = MakeButton("Отмена", 96);
        cancel.Dock = DockStyle.Right;
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        footer.Controls.Add(actions);
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);
        Controls.Add(_grid);
        Controls.Add(footer);
    }

    private static Button MakeButton(string text, int width) => new()
    {
        Text = text,
        Width = width,
        Height = 38,
        Margin = new Padding(3, 0, 5, 0),
        FlatStyle = FlatStyle.Flat,
        BackColor = Color.FromArgb(48, 52, 68),
        ForeColor = Color.White,
        Cursor = Cursors.Hand
    };

    private void AddRow()
    {
        var index = _grid.Rows.Add("Новый сайт", "https://example.com", "Авто");
        _grid.Rows[index].Tag = null;
        _grid.ClearSelection();
        _grid.Rows[index].Selected = true;
        _grid.CurrentCell = _grid.Rows[index].Cells[0];
    }

    private void RemoveSelected()
    {
        if (_grid.SelectedRows.Count > 0)
            _grid.Rows.Remove(_grid.SelectedRows[0]);
    }

    private void ChooseImage()
    {
        if (_grid.SelectedRows.Count == 0)
        {
            MessageBox.Show(this, "Сначала выберите плитку.", "Изображение", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var picker = new OpenFileDialog
        {
            Title = "Выберите изображение для плитки",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif|Все файлы|*.*",
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) != DialogResult.OK) return;

        var bytes = File.ReadAllBytes(picker.FileName);
        if (bytes.Length > 2 * 1024 * 1024)
        {
            MessageBox.Show(this, "Изображение должно быть меньше 2 МБ.", "Изображение", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var extension = Path.GetExtension(picker.FileName).ToLowerInvariant();
        var mime = extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "image/bmp"
        };
        var row = _grid.SelectedRows[0];
        row.Tag = $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
        row.Cells["image"].Value = "Своё";
    }

    private void SaveAndClose()
    {
        _grid.EndEdit();
        var items = new List<QuickLinkItem>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            var title = Convert.ToString(row.Cells["title"].Value)?.Trim() ?? string.Empty;
            var url = Convert.ToString(row.Cells["url"].Value)?.Trim() ?? string.Empty;
            if (title.Length == 0 || url.Length == 0)
            {
                MessageBox.Show(this, "У каждой плитки должны быть название и адрес.", "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                url = "https://" + url;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                MessageBox.Show(this, $"Некорректный адрес: {url}", "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (uri.Scheme is not ("http" or "https"))
            {
                MessageBox.Show(this, "Для плиток разрешены только адреса http:// и https://.", "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            items.Add(new QuickLinkItem(title, uri.AbsoluteUri, title[..1].ToUpperInvariant(), row.Tag as string));
        }

        Result = items;
        DialogResult = DialogResult.OK;
        Close();
    }
}
