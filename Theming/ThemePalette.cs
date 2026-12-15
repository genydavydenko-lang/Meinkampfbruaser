using System.Drawing;

namespace Browser.Theming;

public enum ThemeKind
{
    Dark,
    Light,
}

/// <summary>
/// All colors of the browser chrome and of the internal pages.
/// The palette is built from the same GlassPalette that paints the window, so a page can not drift from the app.
/// </summary>
public sealed class ThemePalette
{
    public required Color WindowBack { get; init; }
    public required Color Chrome { get; init; }
    public required Color GlassTop { get; init; }
    public required Color Surface { get; init; }
    public required Color SurfaceAlt { get; init; }
    public required Color AddressFrame { get; init; }
    public required Color ContentBack { get; init; }
    public required Color Text { get; init; }
    public required Color Muted { get; init; }
    public required Color Border { get; init; }
    public required Color Accent { get; init; }
    public required Color Hover { get; init; }
    public required Color ActiveTab { get; init; }
    public required Color Button { get; init; }
    public required Color ErrorBg { get; init; }
    public required Color ErrorText { get; init; }
    public required Color Success { get; init; }

    /// <summary>Miniature UI colors. Light and dark stay readable; any other theme string falls back to the system choice.</summary>
    public static ThemePalette For(ThemeKind kind) => kind == ThemeKind.Light
        ? new ThemePalette
        {
            WindowBack = Color.FromArgb(244, 245, 250),
            Chrome = Color.FromArgb(248, 249, 253),
            GlassTop = Color.FromArgb(255, 255, 255),
            Surface = Color.FromArgb(255, 255, 255),
            SurfaceAlt = Color.FromArgb(237, 240, 247),
            AddressFrame = Color.FromArgb(255, 255, 255),
            ContentBack = Color.FromArgb(249, 250, 253),
            Text = Color.FromArgb(35, 40, 54),
            Muted = Color.FromArgb(111, 121, 139),
            Border = Color.FromArgb(214, 220, 231),
            Accent = Color.FromArgb(94, 105, 190),
            Hover = Color.FromArgb(232, 237, 247),
            ActiveTab = Color.FromArgb(255, 255, 255),
            Button = Color.FromArgb(250, 251, 255),
            ErrorBg = Color.FromArgb(253, 236, 238),
            ErrorText = Color.FromArgb(163, 52, 52),
            Success = Color.FromArgb(31, 122, 77),
        }
        : new ThemePalette
        {
            WindowBack = Color.FromArgb(22, 24, 33),
            Chrome = Color.FromArgb(27, 29, 40),
            GlassTop = Color.FromArgb(42, 39, 57),
            Surface = Color.FromArgb(43, 42, 59),
            SurfaceAlt = Color.FromArgb(49, 47, 65),
            AddressFrame = Color.FromArgb(37, 39, 53),
            ContentBack = Color.FromArgb(17, 19, 27),
            Text = Color.FromArgb(242, 242, 249),
            Muted = Color.FromArgb(164, 167, 184),
            Border = Color.FromArgb(78, 77, 101),
            Accent = Color.FromArgb(179, 157, 255),
            Hover = Color.FromArgb(66, 62, 88),
            ActiveTab = Color.FromArgb(57, 53, 76),
            Button = Color.FromArgb(43, 42, 59),
            ErrorBg = Color.FromArgb(58, 31, 36),
            ErrorText = Color.FromArgb(240, 165, 165),
            Success = Color.FromArgb(127, 208, 160),
        };

    /// <summary>One source of truth: the internal pages reuse the exact colors that paint the window chrome.</summary>
    internal static ThemePalette FromPalette(GlassPalette palette, ThemeKind kind) => new()
    {
        WindowBack = palette.Window,
        Chrome = palette.Chrome,
        GlassTop = palette.TopStart,
        Surface = palette.Surface,
        SurfaceAlt = palette.Glass,
        AddressFrame = palette.Input,
        ContentBack = palette.Page,
        Text = palette.Text,
        Muted = palette.Muted,
        Border = palette.Border,
        Accent = palette.Accent,
        Hover = palette.Hover,
        ActiveTab = palette.ActiveTab,
        Button = palette.Surface,
        ErrorBg = For(kind).ErrorBg,
        ErrorText = For(kind).ErrorText,
        Success = For(kind).Success,
    };

    public string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
