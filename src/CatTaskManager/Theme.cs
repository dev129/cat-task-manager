using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace CatTaskManager;

/// <summary>Follows the Windows "app mode" (light/dark) setting.</summary>
static class Theme
{
    public static bool? ForcedLight;   // for screenshots in CI

    public static bool SystemIsLight()
    {
        if (ForcedLight is bool f) return f;
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v ? v != 0 : true;
        }
        catch { return true; }
    }

    static bool? applied;

    public static void Apply(bool light)
    {
        if (applied == light) return;
        applied = light;
        var r = Application.Current.Resources;
        void Set(string key, string hex) => r[key] = Freeze(new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)));
        if (light)
        {
            Set("Bg", "#FFF7F1EA"); Set("Panel", "#FFFFFFFF"); Set("Stage", "#FFFFE9D3"); Set("Text", "#FF2A1F26");
            Set("SubText", "#FF7A6E74"); Set("Accent", "#FFF28C38"); Set("Line", "#FFE6DCD2"); Set("RowAlt", "#FFFBF6F1");
            Set("Danger", "#FFE8475F"); Set("Muted", "#FFB4AAB0"); Set("Select", "#FFFFD9B5");
        }
        else
        {
            Set("Bg", "#FF1E1A1D"); Set("Panel", "#FF27222A"); Set("Stage", "#FF332A33"); Set("Text", "#FFF4ECE6");
            Set("SubText", "#FFB3A8AE"); Set("Accent", "#FFF6A060"); Set("Line", "#FF3A333C"); Set("RowAlt", "#FF2C2630");
            Set("Danger", "#FFFF6B7F"); Set("Muted", "#FF6E6470"); Set("Select", "#FF5A4234");
        }
    }

    static Brush Freeze(Brush b) { b.Freeze(); return b; }
}
