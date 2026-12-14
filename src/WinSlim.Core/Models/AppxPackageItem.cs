using System.Text.Json.Serialization;

namespace WinSlim.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AppxSafetyClassification
{
    SafeToRemove,
    Optional,
    Protected
}

// Item paket UWP / Provisioned Appx terpasang di Windows
public sealed class AppxPackageItem
{
    public string Name { get; set; } = string.Empty;
    public string PackageFullName { get; set; } = string.Empty;
    public string PackageFamilyName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Category { get; set; } = "Other";
    public bool IsProvisioned { get; set; }
    public AppxSafetyClassification Classification { get; set; } = AppxSafetyClassification.Optional;
    public string ProtectionReason { get; set; } = string.Empty;
    public string? WingetId { get; set; }

    public bool IsProtected => Classification == AppxSafetyClassification.Protected;
}
