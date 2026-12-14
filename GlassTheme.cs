using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Browser;

internal sealed record GlassPalette(
    Color Window,
    Color Page,
    Color Chrome,
    Color TopStart,
    Color TopEnd,
    Color ToolbarStart,
    Color ToolbarEnd,
    Color Glass,
    Color Input,
    Color Surface,
    Color ActiveTab,
    Color Hover,
    Color Border,
    Color Text,
    Color Muted,
    Color Accent);

internal static class GlassTheme
{
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaSystemBackdropType = 38;
    private const int DwmCornerRound = 2;
    private const int DwmSystemBackdropTransient = 3;

    [DllImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    public static GlassPalette Get(string? theme)
    {
        var dark = IsDark(theme);
        if (dark)
        {
            return new GlassPalette(
                Color.FromArgb(22, 24, 33),
                Color.FromArgb(17, 19, 27),
                Color.FromArgb(27, 29, 40),
                Color.FromArgb(42, 39, 57),
                Color.FromArgb(25, 27, 37),
                Color.FromArgb(35, 36, 50),
                Color.FromArgb(24, 26, 36),
                Color.FromArgb(49, 47, 65),
                Color.FromArgb(37, 39, 53),
                Color.FromArgb(43, 42, 59),
                Color.FromArgb(57, 53, 76),
                Color.FromArgb(66, 62, 88),
                Color.FromArgb(78, 77, 101),
                Color.FromArgb(242, 242, 249),
                Color.FromArgb(164, 167, 184),
                Color.FromArgb(179, 157, 255));
        }

        return new GlassPalette(
            Color.FromArgb(242, 245, 250),
            Color.FromArgb(249, 250, 253),
            Color.FromArgb(235, 239, 247),
            Color.FromArgb(252, 253, 255),
            Color.FromArgb(229, 234, 244),
            Color.FromArgb(246, 248, 252),
            Color.FromArgb(230, 235, 244),
            Color.FromArgb(250, 251, 255),
            Color.FromArgb(255, 255, 255),
            Color.FromArgb(247, 249, 253),
            Color.FromArgb(255, 255, 255),
            Color.FromArgb(232, 237, 247),
            Color.FromArgb(211, 218, 230),
            Color.FromArgb(37, 43, 57),
            Color.FromArgb(111, 121, 139),
            Color.FromArgb(94, 105, 190));
    }

    public static bool IsDark(string? theme)
    {
        if (string.Equals(theme, "Светлая", StringComparison.OrdinalIgnoreCase))
            return false;
        if (string.Equals(theme, "Тёмная", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(theme, "Фиолетовая", StringComparison.OrdinalIgnoreCase))
            return true;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return Convert.ToInt32(key?.GetValue("AppsUseLightTheme", 1)) == 0;
        }
        catch
        {
            return true;
        }
    }

    public static void ApplyBackdrop(Form form)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || !form.IsHandleCreated)
            return;

        try
        {
            var corners = DwmCornerRound;
            DwmSetWindowAttribute(form.Handle, DwmwaWindowCornerPreference, ref corners, sizeof(int));
            var backdrop = DwmSystemBackdropTransient;
            DwmSetWindowAttribute(form.Handle, DwmwaSystemBackdropType, ref backdrop, sizeof(int));
        }
        catch
        {
            // The browser remains fully usable when DWM backdrop effects are unavailable.
        }
    }

    /// <summary>A maximized window shows square corners, so the desktop edge is fully covered.</summary>
    public static void SetRoundedCorners(Form form, bool rounded)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || !form.IsHandleCreated) return;
        try
        {
            var preference = rounded ? DwmCornerRound : 1; // 1 = do not round
            DwmSetWindowAttribute(form.Handle, DwmwaWindowCornerPreference, ref preference, sizeof(int));
        }
        catch
        {
            // Corners are cosmetic; the window keeps working without DWM.
        }
    }

    public static void ApplyRoundedRegion(Control control, int radius)
    {
        // Avoid aliased native clipping; custom controls render rounded paths with anti-aliasing.
        if (control.Region is not null) control.Region.Dispose();
        control.Region = null;
    }
}
