using System.Text.Json;
using Microsoft.Win32;
using SafeClip.Data;
using SafeClip.Models;

namespace SafeClip.Services;

public sealed class SettingsService(IClipRepository repository)
{
    private const string SettingsKey = "application";
    private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        var json = await repository.GetSettingAsync(SettingsKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new AppSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        settings.MaxHistoryItems = Math.Clamp(settings.MaxHistoryItems, 10, 10000);
        settings.AutoDeleteDays = Math.Clamp(settings.AutoDeleteDays, 1, 3650);
        var json = JsonSerializer.Serialize(settings);
        await repository.SaveSettingAsync(SettingsKey, json, cancellationToken);
        ApplyStartupSetting(settings.StartWithWindows);
    }

    private static void ApplyStartupSetting(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, writable: true);
        if (key is null)
        {
            return;
        }

        if (!enabled)
        {
            key.DeleteValue("SafeClip", throwOnMissingValue: false);
            return;
        }

        var executable = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(executable))
        {
            key.SetValue("SafeClip", $"\"{executable}\"");
        }
    }
}
