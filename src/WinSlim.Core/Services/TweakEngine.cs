using System.Text.RegularExpressions;
using WinSlim.Core.Models;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Mesin utama pemindaian, dry-run preview, eksekusi tweak, dan rollback deterministik
public sealed partial class TweakEngine
{
    private const string HighPerformanceSchemeGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private readonly record struct ActivePowerSchemeInfo(string Guid, string RawOutput);

    private readonly IRegistryAccessor _registry;
    private readonly IServiceAccessor _services;
    private readonly IScheduledTaskAccessor _tasks;
    private readonly IProcessRunner _processRunner;
    private readonly PortableStorageService _storage;
    private readonly LogService _log;
    private readonly IPowerOverlayAccessor? _powerOverlay;
    private readonly object _aliasSync = new();
    private readonly Dictionary<string, string> _powerSchemeAliases = new(StringComparer.OrdinalIgnoreCase);

    public TweakEngine(
        IRegistryAccessor registry,
        IServiceAccessor services,
        IScheduledTaskAccessor tasks,
        IProcessRunner processRunner,
        PortableStorageService storage,
        LogService log,
        IPowerOverlayAccessor? powerOverlay = null)
    {
        _registry = registry;
        _services = services;
        _tasks = tasks;
        _processRunner = processRunner;
        _storage = storage;
        _log = log;
        _powerOverlay = powerOverlay;
        LoadSavedPowerSchemeAliases();
    }

    public async Task<IReadOnlyList<TweakScanResult>> ScanAllAsync(CancellationToken ct = default)
    {
        var activePower = await GetActivePowerSchemeInfoAsync(ct).ConfigureAwait(false);
        var taskCache = new Dictionary<string, ScheduledTaskStateSnapshot>(StringComparer.OrdinalIgnoreCase);
        var tweaks = TweakCatalog.GetAll();
        var results = new List<TweakScanResult>(tweaks.Count);

        foreach (var tweak in tweaks)
        {
            ct.ThrowIfCancellationRequested();
            results.Add(await ScanTweakInternalAsync(tweak, activePower, taskCache, ct).ConfigureAwait(false));
        }

        return results;
    }

    public async Task<TweakScanResult> ScanTweakAsync(TweakDefinition tweak, CancellationToken ct = default)
    {
        var needsPower = tweak.Operations.Any(o => o.Kind == TweakOperationKind.PowerPlan);
        var activePower = needsPower
            ? await GetActivePowerSchemeInfoAsync(ct).ConfigureAwait(false)
            : default;

        return await ScanTweakInternalAsync(tweak, activePower, null, ct).ConfigureAwait(false);
    }

    public async Task<DryRunPreview> BuildDryRunPreviewAsync(
        IEnumerable<TweakDefinition> tweaks,
        bool isRevert = false,
        string? actionTitle = null,
        CancellationToken ct = default)
    {
        var list = tweaks.ToList();
        var needsPower = list.SelectMany(t => t.Operations).Any(o => o.Kind == TweakOperationKind.PowerPlan);
        var activePower = needsPower
            ? await GetActivePowerSchemeInfoAsync(ct).ConfigureAwait(false)
            : default;

        var changes = new List<DryRunChangeItem>();
        foreach (var tweak in list)
        {
            foreach (var op in tweak.Operations)
            {
                ct.ThrowIfCancellationRequested();
                var item = await BuildDryRunItemAsync(tweak, op, isRevert, activePower, ct).ConfigureAwait(false);
                changes.Add(item);
            }
        }

        return new DryRunPreview
        {
            ActionTitle = actionTitle ?? (isRevert ? "Revert Selected Tweaks" : "Apply Selected Tweaks"),
            IsRevert = isRevert,
            RequiresReboot = list.Any(t => t.RequiresReboot),
            RequiresExplorerRestart = list.Any(t => t.RequiresExplorerRestart),
            ContainsAdvancedTweaks = list.Any(t => t.Risk == RiskLevel.Advanced),
            Changes = changes
        };
    }

    public async Task<BackupSnapshot> CaptureSnapshotAsync(
        IEnumerable<TweakDefinition> tweaks,
        string name,
        string description,
        CancellationToken ct = default)
    {
        var list = tweaks.ToList();
        var snapshot = new BackupSnapshot
        {
            Id = $"snap-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}",
            Name = name,
            Description = description,
            CreatedAtUtc = DateTime.UtcNow,
            AppVersion = AppMetadata.Version,
            OsVersion = Environment.OSVersion.VersionString,
            TweakIds = list.Select(t => t.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };

        var seenReg = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenSvc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenTask = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var powerCaptured = false;
        var overlayCaptured = false;

        foreach (var tweak in list)
        {
            foreach (var op in tweak.Operations)
            {
                ct.ThrowIfCancellationRequested();
                switch (op.Kind)
                {
                    case TweakOperationKind.Registry:
                        var regKey = $"{op.Hive}|{op.SubKeyPath}|{op.ValueName}";
                        if (!seenReg.Add(regKey))
                        {
                            break;
                        }

                        var currentReg = _registry.ReadValue(op.Hive, op.SubKeyPath, op.ValueName);
                        snapshot.RegistryEntries.Add(new RegistrySnapshotEntry
                        {
                            Hive = op.Hive,
                            SubKeyPath = op.SubKeyPath,
                            ValueName = op.ValueName,
                            Existed = currentReg.Existed,
                            ValueKind = currentReg.Existed ? currentReg.ValueKind : op.ValueKind,
                            OriginalValue = currentReg.Value,
                            PlannedNewValue = op.ApplyValue,
                            DeleteSubKeyTreeOnRestore = op.DeleteSubKeyTreeOnRevert
                        });
                        break;

                    case TweakOperationKind.Service:
                        if (!seenSvc.Add(op.ServiceName))
                        {
                            break;
                        }

                        var svcState = _services.GetServiceState(op.ServiceName);
                        snapshot.ServiceEntries.Add(new ServiceSnapshotEntry
                        {
                            ServiceName = op.ServiceName,
                            Existed = svcState.Exists,
                            OriginalStartupMode = svcState.StartupMode,
                            WasRunning = svcState.IsRunning,
                            PlannedStartupMode = op.ApplyStartupMode
                        });
                        break;

                    case TweakOperationKind.ScheduledTask:
                        if (!seenTask.Add(op.TaskPath))
                        {
                            break;
                        }

                        var taskState = await _tasks.GetTaskStateAsync(op.TaskPath, ct).ConfigureAwait(false);
                        snapshot.TaskEntries.Add(new ScheduledTaskSnapshotEntry
                        {
                            TaskPath = op.TaskPath,
                            Existed = taskState.Exists,
                            OriginalEnabled = taskState.IsEnabled,
                            PlannedEnabled = op.ApplyTaskEnabled
                        });
                        break;

                    case TweakOperationKind.PowerPlan:
                        if (powerCaptured)
                        {
                            break;
                        }

                        var currentGuid = await GetActivePowerSchemeGuidAsync(ct).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(currentGuid))
                        {
                            snapshot.PowerEntries.Add(new PowerPlanSnapshotEntry
                            {
                                OriginalSchemeGuid = currentGuid,
                                PlannedSchemeGuid = op.PowerSchemeGuid
                            });
                            powerCaptured = true;
                        }
                        break;

                    case TweakOperationKind.PowerOverlay:
                        if (overlayCaptured)
                        {
                            break;
                        }

                        snapshot.PowerOverlayEntries.Add(new PowerOverlaySnapshotEntry
                        {
                            OriginalOverlayGuid = GetCurrentPowerOverlayGuid().ToString("D"),
                            PlannedOverlayGuid = op.PowerSchemeGuid
                        });
                        overlayCaptured = true;
                        break;
                }
            }
        }

        return snapshot;
    }

    public async Task<TweakBatchResult> ApplyTweaksAsync(
        IEnumerable<TweakDefinition> tweaks,
        bool createAutoBackup = true,
        string? backupLabel = null,
        CancellationToken ct = default)
    {
        var list = tweaks.ToList();
        if (list.Count == 0)
        {
            return new TweakBatchResult();
        }

        string? snapshotId = null;
        if (createAutoBackup)
        {
            var snap = await CaptureSnapshotAsync(
                list,
                backupLabel ?? $"Auto Backup ({list.Count} tweaks)",
                $"Automatic deterministic snapshot captured before applying {list.Count} tweak(s).",
                ct).ConfigureAwait(false);

            var settings = _storage.LoadSettings();
            _storage.SaveSnapshot(snap, settings.MaxBackupRetention);
            snapshotId = snap.Id;
            _log.Info("Backup", $"Saved pre-apply snapshot '{snap.Id}' ({snap.TotalEntries} entries).");
        }

        var itemResults = new List<TweakItemExecutionResult>(list.Count);
        var succeededTweaks = new List<TweakDefinition>(list.Count);
        foreach (var tweak in list)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                foreach (var op in tweak.Operations)
                {
                    await ExecuteOperationAsync(op, isRevert: false, ct).ConfigureAwait(false);
                }

                succeededTweaks.Add(tweak);
                itemResults.Add(new TweakItemExecutionResult
                {
                    TweakId = tweak.Id,
                    TweakName = tweak.Name,
                    Succeeded = true,
                    Message = "Applied successfully."
                });
                _log.Success("TweakEngine", $"Applied tweak: {tweak.Name}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                itemResults.Add(new TweakItemExecutionResult
                {
                    TweakId = tweak.Id,
                    TweakName = tweak.Name,
                    Succeeded = false,
                    Message = ex.Message
                });
                _log.Error("TweakEngine", $"Failed to apply '{tweak.Name}': {ex.Message}");
            }
        }

        return new TweakBatchResult
        {
            BackupSnapshotId = snapshotId,
            RequiresReboot = succeededTweaks.Any(t => t.RequiresReboot),
            RequiresExplorerRestart = succeededTweaks.Any(t => t.RequiresExplorerRestart),
            Items = itemResults
        };
    }

    public async Task<TweakBatchResult> RevertTweaksAsync(
        IEnumerable<TweakDefinition> tweaks,
        CancellationToken ct = default)
    {
        var list = tweaks.ToList();
        var itemResults = new List<TweakItemExecutionResult>(list.Count);
        var succeededTweaks = new List<TweakDefinition>(list.Count);

        foreach (var tweak in list)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                foreach (var op in tweak.Operations)
                {
                    await ExecuteOperationAsync(op, isRevert: true, ct).ConfigureAwait(false);
                }

                succeededTweaks.Add(tweak);
                itemResults.Add(new TweakItemExecutionResult
                {
                    TweakId = tweak.Id,
                    TweakName = tweak.Name,
                    Succeeded = true,
                    Message = "Reverted to default."
                });
                _log.Success("TweakEngine", $"Reverted tweak: {tweak.Name}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                itemResults.Add(new TweakItemExecutionResult
                {
                    TweakId = tweak.Id,
                    TweakName = tweak.Name,
                    Succeeded = false,
                    Message = ex.Message
                });
                _log.Error("TweakEngine", $"Failed to revert '{tweak.Name}': {ex.Message}");
            }
        }

        return new TweakBatchResult
        {
            RequiresReboot = succeededTweaks.Any(t => t.RequiresReboot),
            RequiresExplorerRestart = succeededTweaks.Any(t => t.RequiresExplorerRestart),
            Items = itemResults
        };
    }

    public async Task<SnapshotRestoreResult> RestoreSnapshotAsync(BackupSnapshot snapshot, CancellationToken ct = default)
    {
        var restored = 0;
        var errors = new List<string>();

        foreach (var entry in snapshot.RegistryEntries)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (!entry.Existed)
                {
                    // Hapus subkey tree atau value yang awalnya belum ada agar sistem kembali persis seperti semula
                    if (!string.IsNullOrWhiteSpace(entry.DeleteSubKeyTreeOnRestore))
                    {
                        _registry.DeleteSubKeyTree(entry.Hive, entry.DeleteSubKeyTreeOnRestore);
                    }
                    else
                    {
                        _registry.DeleteValue(entry.Hive, entry.SubKeyPath, entry.ValueName);
                        SyncPowerOverlayIfNeeded(entry.Hive, entry.SubKeyPath, entry.ValueName, null);
                    }
                }
                else if (entry.OriginalValue is not null)
                {
                    _registry.WriteValue(entry.Hive, entry.SubKeyPath, entry.ValueName, entry.ValueKind, entry.OriginalValue);
                    SyncPowerOverlayIfNeeded(entry.Hive, entry.SubKeyPath, entry.ValueName, entry.OriginalValue);
                }
                restored++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"Registry {entry.SubKeyPath}\\{entry.ValueName}: {ex.Message}");
            }
        }

        foreach (var entry in snapshot.ServiceEntries)
        {
            ct.ThrowIfCancellationRequested();
            if (!entry.Existed)
            {
                continue;
            }

            try
            {
                _services.SetStartupMode(entry.ServiceName, entry.OriginalStartupMode);
                if (entry.WasRunning)
                {
                    try
                    {
                        _services.StartService(entry.ServiceName, TimeSpan.FromSeconds(10));
                    }
                    catch
                    {
                        // Startup mode sudah pulih; kegagalan start runtime bisa terjadi hingga reboot
                    }
                }
                restored++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"Service {entry.ServiceName}: {ex.Message}");
            }
        }

        foreach (var entry in snapshot.TaskEntries)
        {
            ct.ThrowIfCancellationRequested();
            if (!entry.Existed)
            {
                continue;
            }

            try
            {
                await _tasks.SetTaskEnabledAsync(entry.TaskPath, entry.OriginalEnabled, ct).ConfigureAwait(false);
                restored++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"Task {entry.TaskPath}: {ex.Message}");
            }
        }

        foreach (var entry in snapshot.PowerEntries)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(entry.OriginalSchemeGuid))
            {
                continue;
            }

            try
            {
                await SetActivePowerSchemeGuidAsync(entry.OriginalSchemeGuid, ct).ConfigureAwait(false);
                restored++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"PowerPlan {entry.OriginalSchemeGuid}: {ex.Message}");
            }
        }

        foreach (var entry in snapshot.PowerOverlayEntries)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(entry.OriginalOverlayGuid))
            {
                continue;
            }

            try
            {
                var guid = Guid.TryParse(entry.OriginalOverlayGuid, out var parsed)
                    ? parsed
                    : PowerOverlayGuids.DefaultBalanced;
                _powerOverlay?.SetActiveOverlayScheme(guid);
                restored++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"PowerOverlay {entry.OriginalOverlayGuid}: {ex.Message}");
            }
        }

        if (errors.Count == 0)
        {
            _log.Success("Restore", $"Restored snapshot '{snapshot.Id}' ({restored} entries).");
        }
        else
        {
            _log.Warning("Restore", $"Restored snapshot '{snapshot.Id}' with {errors.Count} error(s).");
        }

        return new SnapshotRestoreResult
        {
            SnapshotId = snapshot.Id,
            RestoredCount = restored,
            FailedCount = errors.Count,
            Errors = errors
        };
    }

    public Task<string?> SetServiceStartupWithBackupAsync(
        string serviceName,
        ServiceStartupMode targetMode,
        bool stopIfDisabled = true,
        bool createAutoBackup = true,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var state = _services.GetServiceState(serviceName);
        if (!state.Exists)
        {
            throw new InvalidOperationException($"Service '{serviceName}' is not installed on this system.");
        }

        string? snapshotId = null;
        if (createAutoBackup)
        {
            var snap = new BackupSnapshot
            {
                Id = $"snap-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}",
                Name = $"Before Service {targetMode}: {serviceName}",
                Description = $"Automatic snapshot captured before changing service '{serviceName}' from {state.StartupMode} to {targetMode}.",
                CreatedAtUtc = DateTime.UtcNow,
                AppVersion = AppMetadata.Version,
                OsVersion = Environment.OSVersion.VersionString,
                ServiceEntries =
                [
                    new ServiceSnapshotEntry
                    {
                        ServiceName = serviceName,
                        Existed = true,
                        OriginalStartupMode = state.StartupMode,
                        WasRunning = state.IsRunning,
                        PlannedStartupMode = targetMode
                    }
                ]
            };

            var settings = _storage.LoadSettings();
            _storage.SaveSnapshot(snap, settings.MaxBackupRetention);
            snapshotId = snap.Id;
            _log.Info("Backup", $"Saved pre-change service snapshot '{snap.Id}' for '{serviceName}'.");
        }

        _services.SetStartupMode(serviceName, targetMode);
        if (stopIfDisabled && targetMode == ServiceStartupMode.Disabled && state.IsRunning)
        {
            try
            {
                _services.StopService(serviceName, TimeSpan.FromSeconds(8));
            }
            catch
            {
                // Startup mode sudah diubah menjadi Disabled; stop tertunda saat reboot tetap aman
            }
        }

        return Task.FromResult(snapshotId);
    }

    public async Task<string?> SetScheduledTaskEnabledWithBackupAsync(
        string taskPath,
        string? taskLabel,
        bool enabled,
        bool createAutoBackup = true,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var state = await _tasks.GetTaskStateAsync(taskPath, ct).ConfigureAwait(false);
        if (!state.Exists)
        {
            throw new InvalidOperationException($"Scheduled task '{taskPath}' was not found.");
        }

        string? snapshotId = null;
        if (createAutoBackup)
        {
            var label = string.IsNullOrWhiteSpace(taskLabel) ? taskPath : taskLabel.Trim();
            var actionWord = enabled ? "Enable" : "Disable";
            var snap = new BackupSnapshot
            {
                Id = $"snap-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}",
                Name = $"Before Task {actionWord}: {label}",
                Description = $"Automatic snapshot captured before setting scheduled task '{taskPath}' to {(enabled ? "Enabled" : "Disabled")}.",
                CreatedAtUtc = DateTime.UtcNow,
                AppVersion = AppMetadata.Version,
                OsVersion = Environment.OSVersion.VersionString,
                TaskEntries =
                [
                    new ScheduledTaskSnapshotEntry
                    {
                        TaskPath = taskPath,
                        Existed = true,
                        OriginalEnabled = state.IsEnabled,
                        PlannedEnabled = enabled
                    }
                ]
            };

            var settings = _storage.LoadSettings();
            _storage.SaveSnapshot(snap, settings.MaxBackupRetention);
            snapshotId = snap.Id;
            _log.Info("Backup", $"Saved pre-change scheduled task snapshot '{snap.Id}' for '{label}'.");
        }

        await _tasks.SetTaskEnabledAsync(taskPath, enabled, ct).ConfigureAwait(false);
        return snapshotId;
    }

    public async Task<string> GetActivePowerSchemeGuidAsync(CancellationToken ct = default)
    {
        var info = await GetActivePowerSchemeInfoAsync(ct).ConfigureAwait(false);
        return info.Guid;
    }

    private async Task<ActivePowerSchemeInfo> GetActivePowerSchemeInfoAsync(CancellationToken ct)
    {
        var result = await _processRunner
            .RunAsync("powercfg.exe", "/GETACTIVESCHEME", TimeSpan.FromSeconds(10), ct)
            .ConfigureAwait(false);

        if (!result.Succeeded)
        {
            return default;
        }

        var match = GuidRegex().Match(result.StandardOutput);
        var guid = match.Success ? match.Value.ToLowerInvariant() : string.Empty;
        return new ActivePowerSchemeInfo(guid, result.StandardOutput);
    }

    private async Task SetActivePowerSchemeGuidAsync(string guid, CancellationToken ct)
    {
        if (!Guid.TryParse(guid, out var parsedGuid))
        {
            throw new ArgumentException($"Invalid power scheme GUID: '{guid}'.", nameof(guid));
        }

        var normalizedGuid = parsedGuid.ToString("D").ToLowerInvariant();

        // Langkah A: Aktifkan langsung jika skema sudah terdaftar di sistem
        var res = await _processRunner
            .RunAsync("powercfg.exe", $"/SETACTIVE {normalizedGuid}", TimeSpan.FromSeconds(10), ct)
            .ConfigureAwait(false);
        if (res.Succeeded)
        {
            return;
        }

        // Langkah A2: Gunakan ulang GUID hasil duplikasi sebelumnya agar tidak terus membuat skema duplikat baru
        if (TryGetPowerSchemeAlias(normalizedGuid, out var aliasedGuid))
        {
            var retryAlias = await _processRunner
                .RunAsync("powercfg.exe", $"/SETACTIVE {aliasedGuid}", TimeSpan.FromSeconds(10), ct)
                .ConfigureAwait(false);
            if (retryAlias.Succeeded)
            {
                return;
            }
        }

        // Langkah B: Jika skema tersembunyi (Modern Standby), duplikasi dengan destination GUID yang sama
        var dupExact = await _processRunner
            .RunAsync("powercfg.exe", $"/DUPLICATESCHEME {normalizedGuid} {normalizedGuid}", TimeSpan.FromSeconds(10), ct)
            .ConfigureAwait(false);
        if (dupExact.Succeeded)
        {
            var retryExact = await _processRunner
                .RunAsync("powercfg.exe", $"/SETACTIVE {normalizedGuid}", TimeSpan.FromSeconds(10), ct)
                .ConfigureAwait(false);
            if (retryExact.Succeeded)
            {
                return;
            }
        }

        // Langkah C: Duplikasi standar yang menghasilkan GUID baru di stdout, lalu aktifkan & simpan alias GUID tersebut
        var dupNew = await _processRunner
            .RunAsync("powercfg.exe", $"/DUPLICATESCHEME {normalizedGuid}", TimeSpan.FromSeconds(10), ct)
            .ConfigureAwait(false);
        if (dupNew.Succeeded)
        {
            var generatedMatch = GuidRegex().Match(dupNew.StandardOutput);
            if (generatedMatch.Success)
            {
                var targetGuid = generatedMatch.Value.ToLowerInvariant();
                var retryGenerated = await _processRunner
                    .RunAsync("powercfg.exe", $"/SETACTIVE {targetGuid}", TimeSpan.FromSeconds(10), ct)
                    .ConfigureAwait(false);
                if (retryGenerated.Succeeded)
                {
                    RememberPowerSchemeAlias(normalizedGuid, targetGuid);
                    return;
                }

                var genErr = PowerShellHelper.CleanConsoleOutput(
                    string.IsNullOrWhiteSpace(retryGenerated.StandardError)
                        ? retryGenerated.StandardOutput
                        : retryGenerated.StandardError);
                throw new InvalidOperationException($"powercfg failed to activate duplicated scheme '{targetGuid}': {genErr}");
            }
        }

        var err = PowerShellHelper.CleanConsoleOutput(
            string.IsNullOrWhiteSpace(dupNew.StandardError) ? dupNew.StandardOutput : dupNew.StandardError);
        if (string.IsNullOrWhiteSpace(err))
        {
            err = PowerShellHelper.CleanConsoleOutput(
                string.IsNullOrWhiteSpace(res.StandardError) ? res.StandardOutput : res.StandardError);
        }

        throw new InvalidOperationException($"powercfg failed to activate scheme '{normalizedGuid}': {err}");
    }

    private void LoadSavedPowerSchemeAliases()
    {
        try
        {
            var settings = _storage.LoadSettings();
            if (settings.PowerSchemeAliases is null)
            {
                return;
            }

            lock (_aliasSync)
            {
                foreach (var kv in settings.PowerSchemeAliases)
                {
                    if (Guid.TryParse(kv.Key, out var k) && Guid.TryParse(kv.Value, out var v))
                    {
                        _powerSchemeAliases[k.ToString("D").ToLowerInvariant()] = v.ToString("D").ToLowerInvariant();
                    }
                }
            }
        }
        catch
        {
            // Abaikan bila file settings.json belum tersedia atau sedang tidak dapat dibaca
        }
    }

    private bool TryGetPowerSchemeAlias(string canonicalGuid, out string aliasedGuid)
    {
        lock (_aliasSync)
        {
            if (_powerSchemeAliases.TryGetValue(canonicalGuid, out var found) && !string.IsNullOrWhiteSpace(found))
            {
                aliasedGuid = found;
                return true;
            }
        }

        aliasedGuid = string.Empty;
        return false;
    }

    private void RememberPowerSchemeAlias(string canonicalGuid, string duplicatedGuid)
    {
        lock (_aliasSync)
        {
            _powerSchemeAliases[canonicalGuid] = duplicatedGuid;
        }

        try
        {
            var settings = _storage.LoadSettings();
            settings.PowerSchemeAliases ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var existingKey = settings.PowerSchemeAliases.Keys
                .FirstOrDefault(k => string.Equals(k, canonicalGuid, StringComparison.OrdinalIgnoreCase));
            if (existingKey is not null && !string.Equals(existingKey, canonicalGuid, StringComparison.Ordinal))
            {
                settings.PowerSchemeAliases.Remove(existingKey);
            }

            settings.PowerSchemeAliases[canonicalGuid] = duplicatedGuid;
            _storage.SaveSettings(settings);
        }
        catch
        {
            // Alias tetap tersimpan di memori sesi aktif meskipun gagal ditulis ke disk
        }
    }

    private bool IsPowerSchemeApplied(ActivePowerSchemeInfo activePower, string targetSchemeGuid)
    {
        if (string.IsNullOrWhiteSpace(activePower.Guid) || string.IsNullOrWhiteSpace(targetSchemeGuid))
        {
            return false;
        }

        if (string.Equals(activePower.Guid, targetSchemeGuid, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (TryGetPowerSchemeAlias(targetSchemeGuid, out var aliasedGuid)
            && string.Equals(activePower.Guid, aliasedGuid, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(targetSchemeGuid, HighPerformanceSchemeGuid, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(activePower.RawOutput)
            && activePower.RawOutput.Contains("(High performance)", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private async Task<TweakScanResult> ScanTweakInternalAsync(
        TweakDefinition tweak,
        ActivePowerSchemeInfo activePower,
        Dictionary<string, ScheduledTaskStateSnapshot>? taskCache,
        CancellationToken ct)
    {
        var matched = 0;
        var applicable = 0;
        var total = tweak.Operations.Count;

        foreach (var op in tweak.Operations)
        {
            var (isApplicable, isApplied) = await EvaluateOperationAsync(op, activePower, taskCache, ct).ConfigureAwait(false);
            if (isApplicable)
            {
                applicable++;
                if (isApplied)
                {
                    matched++;
                }
            }
        }

        var status = applicable == 0
            ? TweakStatus.NotApplicable
            : matched == 0
                ? TweakStatus.Default
                : matched == applicable
                    ? TweakStatus.Applied
                    : TweakStatus.Partial;

        var detail = status switch
        {
            TweakStatus.NotApplicable => "Not applicable (not installed)",
            TweakStatus.Applied => $"All {applicable}/{applicable} operations applied",
            TweakStatus.Partial => $"{matched}/{applicable} applicable operations applied",
            _ => "System default"
        };

        return new TweakScanResult
        {
            Definition = tweak,
            Status = status,
            MatchedOperations = matched,
            TotalOperations = total,
            StatusDetail = detail
        };
    }

    private async Task<(bool IsApplicable, bool IsApplied)> EvaluateOperationAsync(
        TweakOperation op,
        ActivePowerSchemeInfo activePower,
        Dictionary<string, ScheduledTaskStateSnapshot>? taskCache,
        CancellationToken ct)
    {
        switch (op.Kind)
        {
            case TweakOperationKind.Registry:
            {
                var read = _registry.ReadValue(op.Hive, op.SubKeyPath, op.ValueName);
                var applied = read.Existed && string.Equals(read.Value, op.ApplyValue, StringComparison.OrdinalIgnoreCase);
                return (true, applied);
            }
            case TweakOperationKind.Service:
            {
                var svc = _services.GetServiceState(op.ServiceName);
                return svc.Exists ? (true, svc.StartupMode == op.ApplyStartupMode) : (false, false);
            }
            case TweakOperationKind.ScheduledTask:
            {
                ScheduledTaskStateSnapshot task;
                if (taskCache is not null && taskCache.TryGetValue(op.TaskPath, out var cached))
                {
                    task = cached;
                }
                else
                {
                    task = await _tasks.GetTaskStateAsync(op.TaskPath, ct).ConfigureAwait(false);
                    if (taskCache is not null)
                    {
                        taskCache[op.TaskPath] = task;
                    }
                }
                return task.Exists ? (true, task.IsEnabled == op.ApplyTaskEnabled) : (false, false);
            }
            case TweakOperationKind.PowerPlan:
            {
                return (true, IsPowerSchemeApplied(activePower, op.PowerSchemeGuid));
            }
            case TweakOperationKind.PowerOverlay:
            {
                var currentOverlay = GetCurrentPowerOverlayGuid();
                var target = Guid.TryParse(op.PowerSchemeGuid, out var parsed)
                    ? parsed
                    : PowerOverlayGuids.BestPerformance;
                return (true, currentOverlay == target);
            }
            default:
                return (false, false);
        }
    }

    private async Task<DryRunChangeItem> BuildDryRunItemAsync(
        TweakDefinition tweak,
        TweakOperation op,
        bool isRevert,
        ActivePowerSchemeInfo activePower,
        CancellationToken ct)
    {
        string currentText;
        string plannedText;
        bool willChange;

        switch (op.Kind)
        {
            case TweakOperationKind.Registry:
            {
                var read = _registry.ReadValue(op.Hive, op.SubKeyPath, op.ValueName);
                currentText = read.Existed ? (read.Value ?? string.Empty) : "<Not Set>";
                if (isRevert)
                {
                    if (!string.IsNullOrWhiteSpace(op.DeleteSubKeyTreeOnRevert))
                    {
                        plannedText = "<Delete Key Tree>";
                        willChange = read.Existed;
                    }
                    else if (op.DeleteValueOnRevert || op.DefaultValue is null)
                    {
                        plannedText = "<Delete Value>";
                        willChange = read.Existed;
                    }
                    else
                    {
                        plannedText = op.DefaultValue;
                        willChange = !read.Existed || !string.Equals(read.Value, op.DefaultValue, StringComparison.OrdinalIgnoreCase);
                    }
                }
                else
                {
                    plannedText = op.ApplyValue ?? string.Empty;
                    willChange = !read.Existed || !string.Equals(read.Value, op.ApplyValue, StringComparison.OrdinalIgnoreCase);
                }
                break;
            }
            case TweakOperationKind.Service:
            {
                var svc = _services.GetServiceState(op.ServiceName);
                currentText = svc.Exists ? $"{svc.StartupMode} ({svc.StatusText})" : "<Not Installed>";
                var targetMode = isRevert ? op.DefaultStartupMode : op.ApplyStartupMode;
                plannedText = svc.Exists ? targetMode.ToString() : "<Skip: Not Installed>";
                willChange = svc.Exists && svc.StartupMode != targetMode;
                break;
            }
            case TweakOperationKind.ScheduledTask:
            {
                var task = await _tasks.GetTaskStateAsync(op.TaskPath, ct).ConfigureAwait(false);
                currentText = task.Exists ? (task.IsEnabled ? "Enabled" : "Disabled") : "<Not Found>";
                var targetEnabled = isRevert ? op.DefaultTaskEnabled : op.ApplyTaskEnabled;
                plannedText = task.Exists ? (targetEnabled ? "Enabled" : "Disabled") : "<Skip: Not Found>";
                willChange = task.Exists && task.IsEnabled != targetEnabled;
                break;
            }
            case TweakOperationKind.PowerPlan:
            {
                currentText = string.IsNullOrWhiteSpace(activePower.Guid) ? "<Unknown>" : activePower.Guid;
                var targetGuid = isRevert ? op.DefaultPowerSchemeGuid : op.PowerSchemeGuid;
                plannedText = targetGuid;
                willChange = !IsPowerSchemeApplied(activePower, targetGuid);
                break;
            }
            case TweakOperationKind.PowerOverlay:
            {
                var currentOverlay = GetCurrentPowerOverlayGuid();
                currentText = FormatOverlayLabel(currentOverlay);
                var targetGuid = isRevert ? op.DefaultPowerSchemeGuid : op.PowerSchemeGuid;
                var parsedTarget = Guid.TryParse(targetGuid, out var parsed)
                    ? parsed
                    : PowerOverlayGuids.DefaultBalanced;
                plannedText = FormatOverlayLabel(parsedTarget);
                willChange = currentOverlay != parsedTarget;
                break;
            }
            default:
                currentText = "<Unknown>";
                plannedText = "<Unknown>";
                willChange = false;
                break;
        }

        return new DryRunChangeItem
        {
            TweakId = tweak.Id,
            TweakName = tweak.Name,
            Risk = tweak.Risk,
            OperationKind = op.Kind,
            Target = op.GetTargetLabel(),
            CurrentValue = currentText,
            PlannedValue = plannedText,
            WillChange = willChange
        };
    }

    private async Task ExecuteOperationAsync(TweakOperation op, bool isRevert, CancellationToken ct)
    {
        switch (op.Kind)
        {
            case TweakOperationKind.Registry:
                if (isRevert)
                {
                    if (!string.IsNullOrWhiteSpace(op.DeleteSubKeyTreeOnRevert))
                    {
                        _registry.DeleteSubKeyTree(op.Hive, op.DeleteSubKeyTreeOnRevert);
                    }
                    else if (op.DeleteValueOnRevert || op.DefaultValue is null)
                    {
                        _registry.DeleteValue(op.Hive, op.SubKeyPath, op.ValueName);
                        SyncPowerOverlayIfNeeded(op.Hive, op.SubKeyPath, op.ValueName, null);
                    }
                    else
                    {
                        _registry.WriteValue(op.Hive, op.SubKeyPath, op.ValueName, op.ValueKind, op.DefaultValue);
                        SyncPowerOverlayIfNeeded(op.Hive, op.SubKeyPath, op.ValueName, op.DefaultValue);
                    }
                }
                else
                {
                    var applyVal = op.ApplyValue ?? string.Empty;
                    _registry.WriteValue(op.Hive, op.SubKeyPath, op.ValueName, op.ValueKind, applyVal);
                    SyncPowerOverlayIfNeeded(op.Hive, op.SubKeyPath, op.ValueName, applyVal);
                }
                break;

            case TweakOperationKind.Service:
            {
                var state = _services.GetServiceState(op.ServiceName);
                if (!state.Exists)
                {
                    return;
                }

                var targetMode = isRevert ? op.DefaultStartupMode : op.ApplyStartupMode;
                _services.SetStartupMode(op.ServiceName, targetMode);

                if (!isRevert && op.StopServiceOnApply && state.IsRunning)
                {
                    try
                    {
                        _services.StopService(op.ServiceName, TimeSpan.FromSeconds(10));
                    }
                    catch
                    {
                        // Startup mode sudah diubah menjadi Disabled; stop tertunda saat reboot tetap aman
                    }
                }
                break;
            }

            case TweakOperationKind.ScheduledTask:
            {
                var state = await _tasks.GetTaskStateAsync(op.TaskPath, ct).ConfigureAwait(false);
                if (!state.Exists)
                {
                    return;
                }

                var targetEnabled = isRevert ? op.DefaultTaskEnabled : op.ApplyTaskEnabled;
                await _tasks.SetTaskEnabledAsync(op.TaskPath, targetEnabled, ct).ConfigureAwait(false);
                break;
            }

            case TweakOperationKind.PowerPlan:
            {
                var targetGuid = isRevert ? op.DefaultPowerSchemeGuid : op.PowerSchemeGuid;
                await SetActivePowerSchemeGuidAsync(targetGuid, ct).ConfigureAwait(false);
                break;
            }
            case TweakOperationKind.PowerOverlay:
            {
                var targetGuid = isRevert ? op.DefaultPowerSchemeGuid : op.PowerSchemeGuid;
                var guid = Guid.TryParse(targetGuid, out var parsed)
                    ? parsed
                    : PowerOverlayGuids.DefaultBalanced;
                if (_powerOverlay is null)
                {
                    throw new InvalidOperationException("Windows Power Overlay accessor is not available.");
                }
                _powerOverlay.SetActiveOverlayScheme(guid);
                break;
            }
        }
    }

    private Guid GetCurrentPowerOverlayGuid()
    {
        if (_powerOverlay is not null)
        {
            return _powerOverlay.GetActiveOverlayScheme();
        }

        var dc = _registry.ReadValue(
            RegistryRootHive.LocalMachine,
            @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes",
            "ActiveOverlayDcPowerScheme");
        return dc.Existed && Guid.TryParse(dc.Value, out var parsed)
            ? parsed
            : PowerOverlayGuids.DefaultBalanced;
    }

    private static string FormatOverlayLabel(Guid guid)
    {
        if (guid == PowerOverlayGuids.BestPerformance) return "Best Performance";
        if (guid == PowerOverlayGuids.BetterBattery) return "Best Power Efficiency";
        if (guid == Guid.Empty) return "Default (Balanced)";
        return guid.ToString("D");
    }

    private void SyncPowerOverlayIfNeeded(RegistryRootHive hive, string subKeyPath, string valueName, string? rawGuid)
    {
        if (_powerOverlay is null
            || hive != RegistryRootHive.LocalMachine
            || !subKeyPath.Equals(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!valueName.Equals("ActiveOverlayDcPowerScheme", StringComparison.OrdinalIgnoreCase)
            && !valueName.Equals("ActiveOverlayAcPowerScheme", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var guid = Guid.TryParse(rawGuid, out var parsed) ? parsed : PowerOverlayGuids.DefaultBalanced;
        _powerOverlay.SetActiveOverlayScheme(guid);
    }

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidRegex();
}
