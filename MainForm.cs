using System.Drawing;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Browser;

public sealed class MainForm : Form
{
    private readonly TabControl _tabs = new()
    {
        Dock = DockStyle.Fill,
        HotTrack = true
    };

    private readonly ToolStrip _toolbar = new()
    {
        Dock = DockStyle.Top,
        GripStyle = ToolStripGripStyle.Hidden,
        Stretch = true,
        Padding = new Padding(6, 4, 6, 4)
    };

    private readonly ToolStripTextBox _address = new()
    {
        AutoSize = false,
        Width = 620,
        ToolTipText = "Введите адрес сайта или поисковый запрос"
    };

    private readonly ToolStripButton _backButton = new("←") { ToolTipText = "Назад" };
    private readonly ToolStripButton _forwardButton = new("→") { ToolTipText = "Вперёд" };
    private readonly ToolStripButton _reloadButton = new("↻") { ToolTipText = "Обновить" };
    private readonly ToolStripButton _newTabButton = new("+") { ToolTipText = "Новая вкладка" };
    private readonly ToolStripButton _closeTabButton = new("×") { ToolTipText = "Закрыть вкладку" };

    private readonly Dictionary<TabPage, WebView2> _views = new();
    private static Task<CoreWebView2Environment>? _environmentTask;
    private bool _changingAddress;

    public MainForm()
    {
        Text = "Browser";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(800, 520);
        Size = new Size(1280, 800);
        KeyPreview = true;

        BuildToolbar();

        Controls.Add(_tabs);
        Controls.Add(_toolbar);

        _tabs.SelectedIndexChanged += async (_, _) => await OnSelectedTabChangedAsync();
        _newTabButton.Click += async (_, _) => await CreateTabAsync();
        _closeTabButton.Click += (_, _) => CloseCurrentTab();
        _backButton.Click += (_, _) => NavigateHistory(-1);
        _forwardButton.Click += (_, _) => NavigateHistory(1);
        _reloadButton.Click += (_, _) => ActiveView?.CoreWebView2?.Reload();
        _address.KeyDown += AddressKeyDown;
        KeyDown += MainFormKeyDown;

        Shown += async (_, _) => await CreateTabAsync("https://www.google.com");
        FormClosed += (_, _) =>
        {
            foreach (var view in _views.Values)
                view.Dispose();

            _views.Clear();
        };
    }

    private WebView2? ActiveView =>
        _tabs.SelectedTab is { } page && _views.TryGetValue(page, out var view)
            ? view
            : null;

    private void BuildToolbar()
    {
        _toolbar.Items.Add(_backButton);
        _toolbar.Items.Add(_forwardButton);
        _toolbar.Items.Add(_reloadButton);
        _toolbar.Items.Add(new ToolStripSeparator());
        _toolbar.Items.Add(_address);
        _toolbar.Items.Add(new ToolStripSeparator());
        _toolbar.Items.Add(_newTabButton);
        _toolbar.Items.Add(_closeTabButton);
    }

    private async Task CreateTabAsync(string? initialAddress = null)
    {
        var page = new TabPage("Новая вкладка");
        var webView = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Color.White
        };

        page.Controls.Add(webView);
        _views.Add(page, webView);
        _tabs.TabPages.Add(page);
        _tabs.SelectedTab = page;

        try
        {
            var environment = await GetEnvironmentAsync();
            await webView.EnsureCoreWebView2Async(environment);

            var core = webView.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = true;

            core.NavigationStarting += (_, args) =>
            {
                if (_tabs.SelectedTab == page)
                    SetAddress(args.Uri);
            };

            core.SourceChanged += (_, _) =>
            {
                if (_tabs.SelectedTab == page)
                    SetAddress(core.Source);
            };

            core.DocumentTitleChanged += (_, _) =>
            {
                var title = string.IsNullOrWhiteSpace(core.DocumentTitle)
                    ? "Новая вкладка"
                    : core.DocumentTitle;

                page.Text = title.Length > 28 ? title[..25] + "..." : title;
                page.ToolTipText = title;
            };

            core.NavigationCompleted += (_, _) =>
            {
                if (_tabs.SelectedTab == page)
                    UpdateNavigationButtons();
            };

            if (!string.IsNullOrWhiteSpace(initialAddress))
                core.Navigate(ResolveAddress(initialAddress));
            else
                SetAddress(string.Empty);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                "Не удалось запустить Chromium WebView2. Установите Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "Ошибка запуска браузера",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static Task<CoreWebView2Environment> GetEnvironmentAsync()
    {
        if (_environmentTask is not null)
            return _environmentTask;

        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Browser",
            "WebView2");

        Directory.CreateDirectory(userDataFolder);

        var options = new CoreWebView2EnvironmentOptions();
        _environmentTask = CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: userDataFolder,
            options: options);

        return _environmentTask;
    }

    private async Task OnSelectedTabChangedAsync()
    {
        UpdateNavigationButtons();

        if (ActiveView?.CoreWebView2 is { } activeCore)
        {
            try
            {
                if (activeCore.IsSuspended)
                    activeCore.Resume();
            }
            catch (Exception)
            {
                // Resume is best-effort; do not break tab switching.
            }
            SetAddress(activeCore.Source);
        }
        else
            SetAddress(string.Empty);

        // Give WinForms/WebView2 a moment to update controller visibility.
        await Task.Yield();

        foreach (var entry in _views)
        {
            if (_tabs.SelectedTab == entry.Key || entry.Value.CoreWebView2 is not { } core)
                continue;

            try
            {
                if (!core.IsSuspended)
                    await core.TrySuspendAsync();
            }
            catch (InvalidOperationException)
            {
                // The controller may still be changing visibility during a tab switch.
            }
            catch (Exception)
            {
                // Suspension is best-effort; browsing must continue if it fails.
            }
        }
    }

    private void AddressKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter)
            return;

        e.SuppressKeyPress = true;
        NavigateAddress(_address.Text);
    }

    private void MainFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.L)
        {
            _address.Focus();
            _address.SelectAll();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.T)
        {
            _ = CreateTabAsync();
            e.SuppressKeyPress = true;
        }
        else if (e.Control && e.KeyCode == Keys.W)
        {
            CloseCurrentTab();
            e.SuppressKeyPress = true;
        }
    }

    private void NavigateAddress(string input)
    {
        var target = ResolveAddress(input);
        if (ActiveView?.CoreWebView2 is { } core)
            core.Navigate(target);
    }

    private static string ResolveAddress(string input)
    {
        var value = input.Trim();
        if (string.IsNullOrWhiteSpace(value))
            return "https://www.google.com";

        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute) &&
            (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
            return absolute.ToString();

        var looksLikeHost = value.Contains('.') ||
                            value.StartsWith("localhost", StringComparison.OrdinalIgnoreCase);

        if (!looksLikeHost || value.Contains(' '))
            return "https://www.google.com/search?q=" + Uri.EscapeDataString(value);

        var candidate = "https://" + value;
        return Uri.TryCreate(candidate, UriKind.Absolute, out var parsed)
            ? parsed.ToString()
            : "https://www.google.com/search?q=" + Uri.EscapeDataString(value);
    }

    private void NavigateHistory(int direction)
    {
        var core = ActiveView?.CoreWebView2;
        if (core is null)
            return;

        if (direction < 0 && core.CanGoBack)
            core.GoBack();
        else if (direction > 0 && core.CanGoForward)
            core.GoForward();
    }

    private void CloseCurrentTab()
    {
        if (_tabs.SelectedTab is not { } page)
            return;

        _tabs.TabPages.Remove(page);

        if (_views.Remove(page, out var view))
            view.Dispose();

        page.Dispose();

        if (_tabs.TabPages.Count == 0)
            _ = CreateTabAsync("https://www.google.com");
    }

    private void SetAddress(string value)
    {
        if (_changingAddress || IsDisposed)
            return;

        _changingAddress = true;
        _address.Text = value;
        _changingAddress = false;
    }

    private void UpdateNavigationButtons()
    {
        var core = ActiveView?.CoreWebView2;
        _backButton.Enabled = core?.CanGoBack ?? false;
        _forwardButton.Enabled = core?.CanGoForward ?? false;
        _reloadButton.Enabled = core is not null;
        _closeTabButton.Enabled = _tabs.TabPages.Count > 0;
    }
}
