namespace SafeClip.Models;

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }
    public bool MonitoringEnabled { get; set; } = true;
    public bool RiskWarningsEnabled { get; set; } = true;
    public bool UrlCleanerEnabled { get; set; } = true;
    public bool SensitiveDataProtectionEnabled { get; set; } = true;
    public int MaxHistoryItems { get; set; } = 500;
    public int AutoDeleteDays { get; set; } = 30;
    public string Theme { get; set; } = "Dark";
    public string HotkeyModifiers { get; set; } = "Ctrl+Shift";
    public string HotkeyKey { get; set; } = "V";

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
