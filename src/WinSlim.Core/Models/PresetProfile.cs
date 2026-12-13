namespace WinSlim.Core.Models;

// Profil preset optimasi 1-klik atau hasil export/import JSON user
public sealed class PresetProfile
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public RiskLevel Risk { get; set; } = RiskLevel.Safe;
    public bool IsBuiltIn { get; set; }
    public string AppVersion { get; set; } = AppMetadata.Version;
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public List<string> TweakIds { get; set; } = [];
}
