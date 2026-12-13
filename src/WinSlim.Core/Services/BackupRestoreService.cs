using WinSlim.Core.Models;

namespace WinSlim.Core.Services;

// Layanan manajemen snapshot backup lokal, restore 1-klik, dan export/import profil JSON
public sealed class BackupRestoreService
{
    private readonly PortableStorageService _storage;
    private readonly TweakEngine _engine;
    private readonly LogService _log;

    public BackupRestoreService(
        PortableStorageService storage,
        TweakEngine engine,
        LogService log)
    {
        _storage = storage;
        _engine = engine;
        _log = log;
    }

    public IReadOnlyList<BackupSnapshot> ListSnapshots() => _storage.ListSnapshots();

    public BackupSnapshot? GetSnapshot(string snapshotId) => _storage.LoadSnapshot(snapshotId);

    public async Task<BackupSnapshot> CreateManualSnapshotAsync(
        string? name = null,
        IEnumerable<TweakDefinition>? scopeTweaks = null,
        CancellationToken ct = default)
    {
        var tweaks = scopeTweaks?.ToList() ?? TweakCatalog.GetAll().ToList();
        var label = string.IsNullOrWhiteSpace(name)
            ? $"Manual Snapshot ({DateTime.Now:yyyy-MM-dd HH:mm})"
            : name.Trim();

        var snapshot = await _engine.CaptureSnapshotAsync(
            tweaks,
            label,
            $"Full system baseline snapshot covering {tweaks.Count} catalog tweaks.",
            ct).ConfigureAwait(false);

        var settings = _storage.LoadSettings();
        _storage.SaveSnapshot(snapshot, settings.MaxBackupRetention);
        _log.Success("Backup", $"Created manual snapshot '{snapshot.Name}' ({snapshot.TotalEntries} entries).");
        return snapshot;
    }

    public async Task<SnapshotRestoreResult> RestoreSnapshotAsync(string snapshotId, CancellationToken ct = default)
    {
        var snapshot = _storage.LoadSnapshot(snapshotId)
            ?? throw new FileNotFoundException($"Backup snapshot '{snapshotId}' was not found.");

        return await _engine.RestoreSnapshotAsync(snapshot, ct).ConfigureAwait(false);
    }

    public bool DeleteSnapshot(string snapshotId)
    {
        var deleted = _storage.DeleteSnapshot(snapshotId);
        if (deleted)
        {
            _log.Info("Backup", $"Deleted snapshot '{snapshotId}'.");
        }

        return deleted;
    }

    public string ExportProfile(string profileName, IEnumerable<string> tweakIds, string? destinationPath = null)
    {
        var validIds = tweakIds
            .Where(id => TweakCatalog.GetById(id) is not null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var profile = new PresetProfile
        {
            Id = $"custom-{DateTime.UtcNow:yyyyMMddHHmmss}",
            Name = string.IsNullOrWhiteSpace(profileName) ? "WinSlim Custom Profile" : profileName.Trim(),
            Description = $"Exported WinSlim profile with {validIds.Count} tweak(s).",
            Risk = validIds.Select(id => TweakCatalog.GetById(id)!.Risk).DefaultIfEmpty(RiskLevel.Safe).Max(),
            IsBuiltIn = false,
            TweakIds = validIds
        };

        var filePath = _storage.ExportPreset(profile, destinationPath);
        _log.Success("Profile", $"Exported preset profile '{profile.Name}' ({validIds.Count} tweaks).");
        return filePath;
    }

    public PresetProfile ImportProfile(string filePath)
    {
        var profile = _storage.ImportPreset(filePath);
        profile.TweakIds = profile.TweakIds
            .Where(id => TweakCatalog.GetById(id) is not null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _log.Info("Profile", $"Imported preset profile '{profile.Name}' ({profile.TweakIds.Count} valid tweaks).");
        return profile;
    }
}
