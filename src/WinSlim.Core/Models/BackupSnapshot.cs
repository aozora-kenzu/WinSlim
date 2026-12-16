namespace WinSlim.Core.Models;

// Snapshot backup deterministik sebelum modifikasi sistem disimpan di data/backups/*.json
public sealed class BackupSnapshot
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string AppVersion { get; set; } = AppMetadata.Version;
    public string OsVersion { get; set; } = string.Empty;
    public List<string> TweakIds { get; set; } = [];
    public List<RegistrySnapshotEntry> RegistryEntries { get; set; } = [];
    public List<ServiceSnapshotEntry> ServiceEntries { get; set; } = [];
    public List<ScheduledTaskSnapshotEntry> TaskEntries { get; set; } = [];
    public List<PowerPlanSnapshotEntry> PowerEntries { get; set; } = [];
    public List<PowerOverlaySnapshotEntry> PowerOverlayEntries { get; set; } = [];

    public int TotalEntries =>
        RegistryEntries.Count + ServiceEntries.Count + TaskEntries.Count + PowerEntries.Count + PowerOverlayEntries.Count;
}

public sealed class RegistrySnapshotEntry
{
    public RegistryRootHive Hive { get; set; }
    public string SubKeyPath { get; set; } = string.Empty;
    public string ValueName { get; set; } = string.Empty;
    public bool Existed { get; set; }
    public RegistryDataKind ValueKind { get; set; } = RegistryDataKind.DWord;
    public string? OriginalValue { get; set; }
    public string? PlannedNewValue { get; set; }
    public string? DeleteSubKeyTreeOnRestore { get; set; }
}

public sealed class ServiceSnapshotEntry
{
    public string ServiceName { get; set; } = string.Empty;
    public bool Existed { get; set; }
    public ServiceStartupMode OriginalStartupMode { get; set; }
    public bool WasRunning { get; set; }
    public ServiceStartupMode PlannedStartupMode { get; set; }
}

public sealed class ScheduledTaskSnapshotEntry
{
    public string TaskPath { get; set; } = string.Empty;
    public bool Existed { get; set; }
    public bool OriginalEnabled { get; set; }
    public bool PlannedEnabled { get; set; }
}

public sealed class PowerPlanSnapshotEntry
{
    public string OriginalSchemeGuid { get; set; } = string.Empty;
    public string PlannedSchemeGuid { get; set; } = string.Empty;
}

public sealed class PowerOverlaySnapshotEntry
{
    public string OriginalOverlayGuid { get; set; } = string.Empty;
    public string PlannedOverlayGuid { get; set; } = string.Empty;
}
