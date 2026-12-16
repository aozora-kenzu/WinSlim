namespace WinSlim.Core.Models;

// Pengaturan aplikasi portable yang disimpan di data/settings.json
public sealed class AppSettings
{
    public bool AutoBackupBeforeApply { get; set; } = true;
    public bool AutoCreateRestorePoint { get; set; } = false;
    public bool AllowAdvancedTweaks { get; set; } = false;
    public bool ShowLogsPanelOnStartup { get; set; } = false;
    public double LogsPanelHeight { get; set; } = 180;
    public bool IsSidebarCollapsed { get; set; } = false;
    public bool AutoScanOnStartup { get; set; } = true;
    public int MaxBackupRetention { get; set; } = 30;
    public int MaxLogRetentionDays { get; set; } = 14;
    public string LastActiveTab { get; set; } = "Overview";
    public Dictionary<string, string> PowerSchemeAliases { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
