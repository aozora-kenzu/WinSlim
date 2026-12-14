namespace WinSlim.Core.Models;

// Definisi lengkap satu item optimasi atau debloat Windows
public sealed class TweakDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required TweakCategory Category { get; init; }
    public required RiskLevel Risk { get; init; }
    public bool RequiresReboot { get; init; }
    public bool RequiresExplorerRestart { get; init; }
    public string ImpactSummary { get; init; } = string.Empty;
    public IReadOnlyList<string> Tags { get; init; } = [];
    public required IReadOnlyList<TweakOperation> Operations { get; init; }

    public string CategoryDisplayName => Category switch
    {
        TweakCategory.PrivacyAndTelemetry => "Privacy & Telemetry",
        TweakCategory.UiAndShell => "UI & Shell",
        TweakCategory.Services => "Services",
        TweakCategory.ScheduledTasks => "Scheduled Tasks",
        TweakCategory.PowerAndPerformance => "Power & Performance",
        TweakCategory.NetworkAndAds => "Network & Ads",
        TweakCategory.SecurityAndHardening => "Security & Hardening",
        _ => Category.ToString()
    };
}
