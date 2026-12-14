using System.Drawing;

namespace Browser.Theming;

public enum ThemeKind
{
    Dark,
    Light,
}

/// <summary>All colors of the browser chrome. Both palettes keep the same keys, so every control can switch theme.</summary>
public sealed class ThemePalette
{
    public required Color WindowBack { get; init; }
    public required Color Chrome { get; init; }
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

    public static ThemePalette For(ThemeKind kind) => kind == ThemeKind.Light
        ? new ThemePalette
        {
            WindowBack = Color.FromArgb(244, 244, 248),
            Chrome = Color.FromArgb(248, 248, 252),
            Surface = Color.FromArgb(255, 255, 255),
            SurfaceAlt = Color.FromArgb(237, 237, 245),
            AddressFrame = Color.FromArgb(234, 234, 242),
            ContentBack = Color.FromArgb(250, 250, 253),
            Text = Color.FromArgb(33, 33, 42),
            Muted = Color.FromArgb(107, 107, 123),
            Border = Color.FromArgb(211, 211, 224),
            Accent = Color.FromArgb(107, 79, 216),
            Hover = Color.FromArgb(228, 228, 240),
            ActiveTab = Color.FromArgb(255, 255, 255),
            Button = Color.FromArgb(248, 248, 252),
        }
        : new ThemePalette
        {
            WindowBack = Color.FromArgb(19, 21, 27),
            Chrome = Color.FromArgb(25, 27, 33),
            Surface = Color.FromArgb(31, 34, 41),
            SurfaceAlt = Color.FromArgb(43, 47, 56),
            AddressFrame = Color.FromArgb(43, 47, 56),
            ContentBack = Color.FromArgb(18, 20, 25),
            Text = Color.FromArgb(222, 224, 232),
            Muted = Color.FromArgb(138, 135, 154),
            Border = Color.FromArgb(58, 63, 75),
            Accent = Color.FromArgb(169, 139, 255),
            Hover = Color.FromArgb(54, 58, 69),
            ActiveTab = Color.FromArgb(43, 40, 54),
            Button = Color.FromArgb(31, 34, 41),
        };

    public string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
