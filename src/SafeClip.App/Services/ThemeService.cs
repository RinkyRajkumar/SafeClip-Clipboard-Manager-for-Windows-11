using Microsoft.Win32;
using System.Windows;
using System.Windows.Media;

namespace SafeClip.Services;

public static class ThemeService
{
    public static void Apply(string requestedTheme)
    {
        var theme = requestedTheme;
        if (string.Equals(theme, "System", StringComparison.OrdinalIgnoreCase))
        {
            theme = IsSystemLightTheme() ? "Light" : "Dark";
        }

        var light = string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase);
        Set("WindowBrush", light ? "#F3F5F8" : "#0B0D12");
        Set("SurfaceBrush", light ? "#FFFFFF" : "#121722");
        Set("CardBrush", light ? "#F8FAFC" : "#181E2B");
        Set("CardHoverBrush", light ? "#EEF2F7" : "#202838");
        Set("BorderBrush", light ? "#DCE2EA" : "#2A3344");
        Set("PrimaryTextBrush", light ? "#172033" : "#F4F7FB");
        Set("SecondaryTextBrush", light ? "#657086" : "#9AA7BA");
        Set("InputBrush", light ? "#FFFFFF" : "#101620");
    }

    private static void Set(string key, string color) =>
        System.Windows.Application.Current.Resources[key] =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

    private static bool IsSystemLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
    }
}
