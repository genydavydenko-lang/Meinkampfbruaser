using System.Drawing;
using System.Runtime.InteropServices;
using Browser.Net;
using Browser.Settings;
using Browser.Theming;

namespace Browser;

/// <summary>Settings window: theme choice with live preview and DNS over HTTPS.</summary>
public sealed class SettingsForm : Form
{
    private readonly AppSettings _draft;
    private readonly AppSettings _original;
    private readonly ThemePreviewControl _dark;
    private readonly ThemePreviewControl _light;
    private readonly CheckBox _dohEnabled;
    private readonly ComboBox _provider;
    private readonly TextBox _endpoint;
    private readonly Button _test;
    private readonly Label _status;
    private readonly Label _note;
    private readonly Button _save;
    private readonly Button _cancel;
    private CancellationTokenSource? _testCts;
    private ThemePalette _palette;

    public AppSettings Result { get; private set; }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public SettingsForm(AppSettings current)
    {
        _original = current;
        _draft = current.Copy();
        Result = current;
        _palette = ThemePalette.For(_draft.Theme);

        Text = "Настройки";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(780, 604);
        Font = new Font("Segoe UI", 9.5f);
        BackColor = _palette.WindowBack;
        ForeColor = _palette.Text;

        var title = new Label
        {
            Text = "Настройки",
            Font = new Font("Segoe UI", 16, FontStyle.Bold),
            Location = new Point(24, 18),
            Size = new Size(732, 36),
        };

        var appearance = new Label
        {
            Text = "Оформление",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Location = new Point(24, 70),
            Size = new Size(732, 24),
        };

        _dark = new ThemePreviewControl
        {
            Kind = ThemeKind.Dark,
            Location = new Point(24, 100),
            Size = new Size(340, 176),
            AccessibleName = "Тёмная тема",
        };
        _light = new ThemePreviewControl
        {
            Kind = ThemeKind.Light,
            Location = new Point(392, 100),
            Size = new Size(340, 176),
            AccessibleName = "Светлая тема",
        };
        _dark.Selected = _draft.Theme == ThemeKind.Dark;
        _light.Selected = _draft.Theme == ThemeKind.Light;
        _dark.Click += (_, _) => ChooseTheme(ThemeKind.Dark);
        _light.Click += (_, _) => ChooseTheme(ThemeKind.Light);

        var dnsTitle = new Label
        {
            Text = "DNS over HTTPS",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Location = new Point(24, 296),
            Size = new Size(732, 24),
        };

        _dohEnabled = new CheckBox
        {
            Text = "Использовать DNS over HTTPS вместо системного DNS",
            Location = new Point(24, 326),
            Size = new Size(600, 26),
            Checked = _draft.DohEnabled,
            FlatStyle = FlatStyle.Flat,
            AccessibleName = "Включить DNS over HTTPS",
        };
        _dohEnabled.CheckedChanged += (_, _) =>
        {
            if (_dohEnabled.Checked && _draft.DohProvider == DohMode.System && _provider is { Items.Count: > 1 } provider)
                provider.SelectedIndex = 1;
            UpdateDnsControls();
        };

        var providerLabel = new Label { Text = "Провайдер", Location = new Point(24, 364), Size = new Size(160, 26), TextAlign = ContentAlignment.MiddleLeft };
        _provider = new ComboBox
        {
            Location = new Point(190, 361),
            Size = new Size(330, 28),
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            AccessibleName = "Провайдер DNS over HTTPS",
        };
        foreach (var provider in Doh.Providers) _provider.Items.Add(provider);
        _provider.SelectedIndex = Math.Max(0, Doh.Providers.ToList().FindIndex(p => p.Mode == _draft.DohProvider));

        var endpointLabel = new Label { Text = "Endpoint", Location = new Point(24, 400), Size = new Size(160, 26), TextAlign = ContentAlignment.MiddleLeft };
        _endpoint = new TextBox
        {
            Location = new Point(190, 397),
            Size = new Size(556, 28),
            BorderStyle = BorderStyle.FixedSingle,
            Text = _draft.CustomDohTemplate,
            PlaceholderText = "https://dns.example.net/dns-query{?dns}",
            AccessibleName = "Свой DoH endpoint",
        };
        _endpoint.TextChanged += (_, _) =>
        {
            if (_draft.DohProvider == DohMode.Custom) _draft.CustomDohTemplate = _endpoint.Text;
            UpdateDnsControls();
        };
        _provider.SelectedIndexChanged += (_, _) => { UpdateEndpointFromProvider(); UpdateDnsControls(); };

        _test = new Button
        {
            Text = "Проверить доступность",
            Location = new Point(190, 437),
            Size = new Size(190, 32),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        _test.FlatAppearance.BorderSize = 1;
        _test.Click += async (_, _) => await TestDohAsync();

        _status = new Label
        {
            Location = new Point(394, 432),
            Size = new Size(352, 42),
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = _palette.Muted,
        };

        _note = new Label
        {
            Location = new Point(24, 480),
            Size = new Size(732, 52),
            ForeColor = _palette.Muted,
            Text = "DoH применяется движком Chromium (WebView2) при запуске браузера. После сохранения нового DNS перезапустите браузер. Режим secure отправляет только DoH-запросы: если сервер недоступен, сайты не откроются — вернитесь к системному DNS.",
        };

        _save = new Button
        {
            Text = "Сохранить",
            Location = new Point(514, 552),
            Size = new Size(112, 34),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        _cancel = new Button
        {
            Text = "Отмена",
            Location = new Point(636, 552),
            Size = new Size(112, 34),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        _save.FlatAppearance.BorderSize = 1;
        _cancel.FlatAppearance.BorderSize = 1;
        _save.Click += (_, _) => SaveAndClose();
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        AcceptButton = _save;
        CancelButton = _cancel;

        Controls.AddRange(new Control[]
        {
            title, appearance, _dark, _light, dnsTitle, _dohEnabled, providerLabel, _provider,
            endpointLabel, _endpoint, _test, _status, _note, _save, _cancel,
        });

        UpdateEndpointFromProvider();
        UpdateDnsControls();
        ApplyPalette();
        FormClosed += (_, _) => _testCts?.Cancel();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTitleBarTheme();
    }

    private void ApplyTitleBarTheme()
    {
        try
        {
            var dark = _draft.Theme == ThemeKind.Dark ? 1 : 0;
            DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        }
        catch
        {
            // Older Windows versions do not support the dark title bar. The window still works.
        }
    }

    private void ChooseTheme(ThemeKind kind)
    {
        _draft.Theme = kind;
        _dark.Selected = kind == ThemeKind.Dark;
        _light.Selected = kind == ThemeKind.Light;
        _palette = ThemePalette.For(kind);
        ApplyPalette();
        ApplyTitleBarTheme();
    }

    private void UpdateEndpointFromProvider()
    {
        if (_provider.SelectedItem is not DohProviderInfo provider) return;
        _draft.DohProvider = provider.Mode;
        if (provider.Mode == DohMode.Custom)
        {
            _endpoint.ReadOnly = false;
            if (string.IsNullOrWhiteSpace(_draft.CustomDohTemplate))
                _draft.CustomDohTemplate = "https://dns.example.net/dns-query";
            _endpoint.Text = _draft.CustomDohTemplate;
        }
        else
        {
            _endpoint.ReadOnly = true;
            _endpoint.Text = provider.Endpoint;
            if (provider.Mode == DohMode.System && _dohEnabled.Checked) _dohEnabled.Checked = false;
        }
    }

    private void UpdateDnsControls()
    {
        var enabled = _dohEnabled.Checked;
        _provider.Enabled = enabled;
        _endpoint.Enabled = enabled;
        _test.Enabled = enabled && AppSettings.IsValidTemplate(_draft.DohTemplate);
        _status.ForeColor = _palette.Muted;

        if (!enabled)
        {
            _status.Text = "DoH выключен. Браузер использует системный DNS Windows.";
            return;
        }
        if (_draft.DohProvider == DohMode.Custom && !AppSettings.IsValidTemplate(_draft.CustomDohTemplate))
        {
            _status.Text = "Нужен адрес https://…";
            return;
        }
        _status.Text = "Сейчас в браузере: " + _original.DohStatusText;
    }

    private async Task TestDohAsync()
    {
        _testCts?.Cancel();
        _testCts = new CancellationTokenSource();
        var template = _draft.DohTemplate;
        _test.Enabled = false;
        _status.ForeColor = _palette.Muted;
        _status.Text = "Проверяем сервер…";
        DohTestResult result;
        try
        {
            result = await Doh.TestAsync(template, _testCts.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        if (IsDisposed) return;
        UpdateDnsControls();
        _status.ForeColor = result.Ok ? Color.FromArgb(94, 190, 130) : Color.FromArgb(230, 120, 120);
        _status.Text = result.Message;
    }

    private void SaveAndClose()
    {
        if (_draft.DohEnabled && _draft.DohProvider == DohMode.Custom && !AppSettings.IsValidTemplate(_draft.CustomDohTemplate))
        {
            MessageBox.Show(this, "Укажите корректный DoH endpoint вида https://dns.example.net/dns-query",
                "Настройки DNS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _endpoint.Focus();
            return;
        }
        if (_draft.DohEnabled && (_draft.DohProvider == DohMode.System || _draft.DohTemplate is null))
        {
            MessageBox.Show(this, "Выберите DoH-провайдера или вернитесь к системному DNS.",
                "Настройки DNS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _provider.Focus();
            return;
        }

        if (_draft.DohProvider == DohMode.Custom) _draft.CustomDohTemplate = _endpoint.Text.Trim();
        _draft.Save();
        Result = _draft.Copy();
        DialogResult = DialogResult.OK;
        Close();
    }

    private void ApplyPalette()
    {
        _palette = ThemePalette.For(_draft.Theme);
        BackColor = _palette.WindowBack;
        ForeColor = _palette.Text;
        foreach (Control control in Controls)
        {
            control.BackColor = _palette.WindowBack;
            control.ForeColor = _palette.Text;
        }
        _dark.BackColor = _palette.WindowBack;
        _light.BackColor = _palette.WindowBack;

        _endpoint.BackColor = _palette.Surface;
        _endpoint.ForeColor = _palette.Text;
        _provider.BackColor = _palette.Surface;
        _provider.ForeColor = _palette.Text;
        _status.ForeColor = _palette.Muted;
        _note.ForeColor = _palette.Muted;

        foreach (var button in new[] { _test, _save, _cancel })
        {
            button.BackColor = _palette.Surface;
            button.ForeColor = _palette.Text;
            button.FlatAppearance.BorderColor = _palette.Border;
            button.FlatAppearance.MouseOverBackColor = _palette.Hover;
        }
        _save.BackColor = _palette.SurfaceAlt;
        _dohEnabled.BackColor = _palette.WindowBack;
        _dohEnabled.ForeColor = _palette.Text;
        Invalidate(true);
    }
}
