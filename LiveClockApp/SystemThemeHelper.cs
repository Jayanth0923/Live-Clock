using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace LiveClockApp;

internal static class SystemThemeHelper
{
    private const string PersonalizeKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string DwmKeyPath = @"SOFTWARE\Microsoft\Windows\DWM";
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static bool IsSystemDarkMode()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, writable: false);
            if (key?.GetValue("AppsUseLightTheme") is int val)
            {
                return val == 0;
            }
        }
        catch { }
        return true;
    }

    public static System.Windows.Media.Color GetSystemAccentColor(bool isDark)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(DwmKeyPath, writable: false);
            if (key?.GetValue("AccentColor") is int abgr)
            {
                byte r = (byte)(abgr & 0xFF);
                byte g = (byte)((abgr >> 8) & 0xFF);
                byte b = (byte)((abgr >> 16) & 0xFF);
                return System.Windows.Media.Color.FromRgb(r, g, b);
            }
        }
        catch { }

        return isDark
            ? System.Windows.Media.Color.FromRgb(0x4C, 0xC2, 0xFF)
            : System.Windows.Media.Color.FromRgb(0x00, 0x67, 0xC0);
    }

    public static void ApplyToWindow(Window window)
    {
        bool isDark = IsSystemDarkMode();
        ResourceDictionary res = window.Resources;

        if (isDark)
        {
            res["WinBg"] = Brush(0x1C, 0x1C, 0x1C);
            res["SurfaceBg"] = Brush(0x24, 0x24, 0x24);
            res["ControlBg"] = Brush(0x2D, 0x2D, 0x2D);
            res["ControlHoverBg"] = Brush(0x36, 0x36, 0x36);
            res["BorderLine"] = Brush(0x38, 0x38, 0x38);
            res["DividerLine"] = Brush(0x2E, 0x2E, 0x2E);
            res["TextPrimary"] = Brush(0xF3, 0xF3, 0xF3);
            res["TextSecondary"] = Brush(0xA6, 0xA6, 0xA6);
            res["SwitchOffBg"] = Brush(0x3A, 0x3A, 0x3A);
            res["SwitchOffBorder"] = Brush(0x6E, 0x6E, 0x6E);
            res["SwitchThumbOff"] = Brush(0xD8, 0xD8, 0xD8);
            res["DangerText"] = Brush(0xFF, 0x7A, 0x7A);
        }
        else
        {
            res["WinBg"] = Brush(0xF3, 0xF3, 0xF3);
            res["SurfaceBg"] = Brush(0xFF, 0xFF, 0xFF);
            res["ControlBg"] = Brush(0xF9, 0xF9, 0xF9);
            res["ControlHoverBg"] = Brush(0xEE, 0xEE, 0xEE);
            res["BorderLine"] = Brush(0xE0, 0xE0, 0xE0);
            res["DividerLine"] = Brush(0xE6, 0xE6, 0xE6);
            res["TextPrimary"] = Brush(0x1A, 0x1A, 0x1A);
            res["TextSecondary"] = Brush(0x5F, 0x5F, 0x5F);
            res["SwitchOffBg"] = Brush(0xE6, 0xE6, 0xE6);
            res["SwitchOffBorder"] = Brush(0x8C, 0x8C, 0x8C);
            res["SwitchThumbOff"] = Brush(0x5A, 0x5A, 0x5A);
            res["DangerText"] = Brush(0xC4, 0x2B, 0x1C);
        }

        System.Windows.Media.Color accent = GetSystemAccentColor(isDark);
        res["UiAccentBrush"] = new SolidColorBrush(accent);
        res["UiAccentTextBrush"] = IsBright(accent) ? Brush(0x00, 0x00, 0x00) : Brush(0xFF, 0xFF, 0xFF);

        ApplyTitleBarTheme(window, isDark);
    }

    public static void ApplyTitleBarTheme(Window window, bool isDark)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        int darkFlag = isDark ? 1 : 0;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkFlag, sizeof(int));
    }

    private static SolidColorBrush Brush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static bool IsBright(System.Windows.Media.Color c)
    {
        double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
        return lum > 0.62;
    }
}
