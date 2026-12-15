using System.Text.Json;

namespace Browser;

internal sealed record QuickLinkEntry(string Title, string Url, string Initial, string? Image = null);

internal sealed class QuickLinksEditorForm : Form
{
    private static readonly string FilePath = Path.Combine(BrowserSettings.Folder, "quicklinks.json");
    private readonly ListBox _items = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly TextBox _title = new() { PlaceholderText = "Название плитки", Width = 330 };
    private readonly TextBox _url = new() { PlaceholderText = "https://example.com", Width = 330 };
    private readonly TextBox _image = new() { PlaceholderText = "URL картинки (необязательно)", Width = 330 };
    private readonly List<QuickLinkEntry> _links;
    private readonly string _theme;

    private static readonly QuickLinkEntry[] Defaults =
    {
        new("Яндекс", "https://yandex.ru", "Я"),
        new("YouTube", "https://www.youtube.com", "Y"),
        new("GitHub", "https://github.com", "G"),
        new("Википедия", "https://ru.wikipedia.org", "В"),
        new("Почта", "https://mail.yandex.ru", "П"),
        new("Карты", "https://yandex.ru/maps", "К")
    };

    public QuickLinksEditorForm(string theme)
    {
        _theme = theme;
        _links = LoadLinks();
        Text = "Быстрый доступ";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(820, 560);
        MinimumSize = new Size(700, 480);
        Font = new Font("Segoe UI", 9.5f);
        BackColor = theme == "Светлая" ? Color.FromArgb(245, 247, 252) : Color.FromArgb(25, 28, 39);
        ForeColor = theme == "Светлая" ? Color.FromArgb(35, 40, 55) : Color.FromArgb(235, 237, 245);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        Controls.Add(root);

        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0) };
        _items.DrawMode = DrawMode.OwnerDrawFixed;
        _items.ItemHeight = 34;
        _items.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= _links.Count) return;
            e.DrawBackground();
            using var brush = new SolidBrush(ForeColor);
            e.Graphics.DrawString(_links[e.Index].Title, Font, brush, e.Bounds.Left + 8, e.Bounds.Top + 8);
            e.DrawFocusRectangle();
        };
        _items.SelectedIndexChanged += (_, _) => LoadSelected();
        left.Controls.Add(_items);
        root.Controls.Add(left, 0, 0);

        var editor = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 4, 0, 0) };
        var heading = new Label { Text = "Плитка быстрого доступа", AutoSize = true, Font = new Font("Segoe UI Semibold", 15), Location = new Point(10, 8) };
        editor.Controls.Add(heading);
        AddField(editor, "Название", _title, 58);
        AddField(editor, "Адрес сайта", _url, 142);
        AddField(editor, "Картинка (URL)", _image, 226);
        var hint = new Label
        {
            Text = "Если картинка не указана, браузер попробует загрузить favicon сайта автоматически.",
            AutoSize = false, Size = new Size(350, 42), Location = new Point(10, 300),
            ForeColor = theme == "Светлая" ? Color.DimGray : Color.Silver
        };
        editor.Controls.Add(hint);

        var actions = new FlowLayoutPanel { Location = new Point(8, 356), Size = new Size(360, 92), WrapContents = true };
        actions.Controls.Add(MakeButton("Добавить", (_, _) => AddEntry()));
        actions.Controls.Add(MakeButton("Применить изменения", (_, _) => UpdateEntry()));
        actions.Controls.Add(MakeButton("Удалить", (_, _) => DeleteEntry()));
        actions.Controls.Add(MakeButton("↑", (_, _) => MoveEntry(-1)));
        actions.Controls.Add(MakeButton("↓", (_, _) => MoveEntry(1)));
        editor.Controls.Add(actions);
        root.Controls.Add(editor, 1, 0);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var save = MakeButton("Сохранить", (_, _) => SaveAndClose());
        var cancel = MakeButton("Отмена", (_, _) => { DialogResult = DialogResult.Cancel; Close(); });
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);
        root.Controls.Add(footer, 0, 1);
        root.SetColumnSpan(footer, 2);

        RefreshItems();
        if (_links.Count > 0) _items.SelectedIndex = 0;
    }

    private void AddField(Control parent, string caption, TextBox input, int y)
    {
        parent.Controls.Add(new Label { Text = caption, AutoSize = true, Location = new Point(10, y) });
        input.Location = new Point(10, y + 24);
        input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        input.Width = 350;
        parent.Controls.Add(input);
    }

    private Button MakeButton(string text, EventHandler click)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = _theme == "Светлая" ? Color.White : Color.FromArgb(44, 48, 64), ForeColor = ForeColor, Margin = new Padding(3), Padding = new Padding(8, 2, 8, 2) };
        button.FlatAppearance.BorderColor = _theme == "Светлая" ? Color.LightGray : Color.FromArgb(70, 76, 96);
        button.Click += click;
        return button;
    }

    private List<QuickLinkEntry> LoadLinks()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                try
                {
                    var items = JsonSerializer.Deserialize<List<QuickLinkEntry>>(json);
                    if (items is not null) return items;
                }
                catch
                {
                    var urls = JsonSerializer.Deserialize<List<string>>(json);
                    if (urls is not null) return urls.Select(MakeEntry).ToList();
                }
            }
        }
        catch { }
        return Defaults.ToList();
    }

    private static QuickLinkEntry MakeEntry(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return new QuickLinkEntry(url, url, "?");
        var host = uri.Host.Replace("www.", "", StringComparison.OrdinalIgnoreCase);
        var initial = host.Length == 0 ? "?" : host[..1].ToUpperInvariant();
        return new QuickLinkEntry(host, url, initial);
    }

    private void RefreshItems(int selected = -1)
    {
        _items.BeginUpdate();
        _items.Items.Clear();
        foreach (var item in _links) _items.Items.Add(item.Title);
        _items.EndUpdate();
        if (_links.Count > 0) _items.SelectedIndex = Math.Clamp(selected < 0 ? 0 : selected, 0, _links.Count - 1);
    }

    private void LoadSelected()
    {
        var index = _items.SelectedIndex;
        if (index < 0 || index >= _links.Count) return;
        var item = _links[index];
        _title.Text = item.Title;
        _url.Text = item.Url;
        _image.Text = item.Image ?? string.Empty;
    }

    private bool TryRead(out QuickLinkEntry item)
    {
        var title = _title.Text.Trim();
        var url = _url.Text.Trim();
        var image = _image.Text.Trim();
        if (title.Length == 0 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            MessageBox.Show(this, "Укажите название и корректный адрес сайта с http:// или https://.", "Быстрый доступ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            item = new QuickLinkEntry("", "", "");
            return false;
        }
        if (image.Length > 0 && (!Uri.TryCreate(image, UriKind.Absolute, out var imageUri) || imageUri.Scheme is not ("http" or "https")))
        {
            MessageBox.Show(this, "Адрес картинки должен начинаться с http:// или https://.", "Быстрый доступ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            item = new QuickLinkEntry("", "", "");
            return false;
        }
        item = new QuickLinkEntry(title, uri.AbsoluteUri, title[..1].ToUpperInvariant(), image.Length == 0 ? null : image);
        return true;
    }

    private void AddEntry()
    {
        if (!TryRead(out var item)) return;
        _links.Add(item);
        RefreshItems(_links.Count - 1);
    }

    private void UpdateEntry()
    {
        var index = _items.SelectedIndex;
        if (index < 0 || !TryRead(out var item)) return;
        _links[index] = item;
        RefreshItems(index);
    }

    private void DeleteEntry()
    {
        var index = _items.SelectedIndex;
        if (index < 0) return;
        _links.RemoveAt(index);
        RefreshItems(Math.Min(index, _links.Count - 1));
    }

    private void MoveEntry(int direction)
    {
        var index = _items.SelectedIndex;
        var target = index + direction;
        if (index < 0 || target < 0 || target >= _links.Count) return;
        (_links[index], _links[target]) = (_links[target], _links[index]);
        RefreshItems(target);
    }

    private void SaveAndClose()
    {
        try
        {
            Directory.CreateDirectory(BrowserSettings.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_links, new JsonSerializerOptions { WriteIndented = true }));
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось сохранить плитки: " + ex.Message, "Быстрый доступ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
