namespace WinSlim.Core.Models;

// Representasi live Scheduled Task telemetri/maintenance untuk tab Services & Tasks
public sealed class ScheduledTaskItem
{
    public string TaskPath { get; set; } = string.Empty;
    public string TaskName { get; set; } = string.Empty;
    public string Category { get; set; } = "Telemetry";
    public string Description { get; set; } = string.Empty;
    public string State { get; set; } = "Unknown";
    public bool IsEnabled { get; set; }
    public bool Exists { get; set; }
    public RiskLevel Risk { get; set; } = RiskLevel.Safe;
    public bool IsRecommendedDisable { get; set; }
}
