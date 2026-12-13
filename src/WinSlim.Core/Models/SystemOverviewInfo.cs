namespace WinSlim.Core.Models;

// Ringkasan informasi OS, hardware, privilege, dan skor optimasi untuk tab Overview
public sealed class SystemOverviewInfo
{
    public string OsEdition { get; set; } = "Windows";
    public string OsDisplayVersion { get; set; } = string.Empty;
    public string OsBuild { get; set; } = string.Empty;
    public string Architecture { get; set; } = "x64";
    public bool IsAdministrator { get; set; }
    public string CpuName { get; set; } = string.Empty;
    public int LogicalProcessors { get; set; }
    public long TotalMemoryMb { get; set; }
    public long AvailableMemoryMb { get; set; }
    public double MemoryUsagePercent { get; set; }
    public TimeSpan SystemUptime { get; set; }
    public int AppliedTweaksCount { get; set; }
    public int PartialTweaksCount { get; set; }
    public int TotalTweaksCount { get; set; }
    public int OptimizationScore { get; set; }
    public DateTime? LastBackupUtc { get; set; }
    public int BackupCount { get; set; }
}
