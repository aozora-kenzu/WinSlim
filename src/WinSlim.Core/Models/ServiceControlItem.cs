namespace WinSlim.Core.Models;

// Representasi live Windows Service untuk tab Services & Tasks
public sealed class ServiceControlItem
{
    public string ServiceName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "System";
    public string CurrentStatus { get; set; } = "Unknown";
    public ServiceStartupMode StartupMode { get; set; } = ServiceStartupMode.Unknown;
    public RiskLevel Risk { get; set; } = RiskLevel.Safe;
    public bool IsRecommendedDisable { get; set; }
    public bool IsInstalled { get; set; }
}
