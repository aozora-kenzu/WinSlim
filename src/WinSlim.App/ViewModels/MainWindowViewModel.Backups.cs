using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Models;
using WinSlim.Core.Services;

namespace WinSlim.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    // ==================== BACKUPS, RESTORE POINT & PROFILES ====================
    [ObservableProperty] private BackupSnapshot? _selectedSnapshot;
    [ObservableProperty] private string _customProfileName = "My WinSlim Profile";
    public ObservableCollection<BackupSnapshot> Snapshots { get; } = [];

    [RelayCommand]
    private async Task CreateManualSnapshotAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Capturing full baseline snapshot...");
            var snap = await Task.Run(() => _backupService.CreateManualSnapshotAsync());
            RefreshSnapshotsList();
            SelectedSnapshot = Snapshots.FirstOrDefault(s => s.Id == snap.Id);
            ShowToast("Snapshot Created", $"Saved '{snap.Name}' ({snap.TotalEntries} entries).", LogLevel.Success);
        }
        catch (Exception ex)
        {
            _log.Error("Backup", ex.Message);
            ShowToast("Backup Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    [RelayCommand]
    private async Task CreateWindowsRestorePointAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Creating Windows System Restore Point...");
            var res = await Task.Run(() => _restorePointService.CreateRestorePointAsync());
            ShowToast(
                res.Succeeded ? "Restore Point Created" : "Restore Point Notice",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Warning);
        }
        catch (Exception ex)
        {
            _log.Error("RestorePoint", ex.Message);
            ShowToast("Restore Point Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    [RelayCommand]
    private void RequestRestoreSnapshot(BackupSnapshot? snapshot)
    {
        var target = snapshot ?? SelectedSnapshot;
        if (target is null || IsBusy) return;

        OpenConfirmModal(
            "Restore Backup Snapshot",
            $"Restore '{target.Name}' ({target.TotalEntries} recorded entries)? Registry values that did not exist before will be deleted and original states restored.",
            "Restore Now",
            isDanger: false,
            async () =>
            {
                try
                {
                    SetBusy(true, $"Restoring snapshot '{target.Name}'...");
                    var res = await Task.Run(() => _backupService.RestoreSnapshotAsync(target.Id));
                    ShowToast(
                        res.Succeeded ? "Snapshot Restored" : "Restored with Warnings",
                        $"Restored {res.RestoredCount} entries ({res.FailedCount} failed).",
                        res.Succeeded ? LogLevel.Success : LogLevel.Warning);
                }
                finally
                {
                    SetBusy(false, string.Empty);
                }

                await RescanSystemAsync();
            });
    }

    [RelayCommand]
    private void RequestDeleteSnapshot(BackupSnapshot? snapshot)
    {
        var target = snapshot ?? SelectedSnapshot;
        if (target is null) return;

        OpenConfirmModal(
            "Delete Backup Snapshot",
            $"Permanently delete snapshot '{target.Name}' from data/backups/?",
            "Delete",
            isDanger: true,
            () =>
            {
                _backupService.DeleteSnapshot(target.Id);
                RefreshSnapshotsList();
                ShowToast("Snapshot Deleted", $"Removed '{target.Name}'.", LogLevel.Info);
                return Task.CompletedTask;
            });
    }

    [RelayCommand]
    private async Task ExportCurrentAppliedProfileAsync()
    {
        if (IsBusy) return;

        var ids = _allTweakRows
            .Where(r => r.IsSelected || r.Status == TweakStatus.Applied)
            .Select(r => r.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ids.Count == 0)
        {
            ShowToast("Nothing to Export", "Select or apply at least one tweak before exporting.", LogLevel.Warning);
            return;
        }

        try
        {
            string? savePath = null;
            if (PickSaveJsonPathAsync is not null)
            {
                savePath = await PickSaveJsonPathAsync($"{CustomProfileName}.json");
                if (string.IsNullOrWhiteSpace(savePath))
                {
                    return;
                }
            }

            var profileName = !string.IsNullOrWhiteSpace(savePath)
                ? Path.GetFileNameWithoutExtension(savePath)
                : CustomProfileName;
            if (string.IsNullOrWhiteSpace(profileName))
            {
                profileName = CustomProfileName;
            }

            var path = _backupService.ExportProfile(profileName, ids, savePath);
            ShowToast("Profile Exported", $"Saved {ids.Count} tweaks to {Path.GetFileName(path)}.", LogLevel.Success);
        }
        catch (Exception ex)
        {
            _log.Error("Profile", $"Export failed: {ex.Message}");
            ShowToast("Export Failed", ex.Message, LogLevel.Error);
        }
    }

    [RelayCommand]
    private async Task ImportProfileAndPreviewAsync()
    {
        if (IsBusy || PickOpenJsonPathAsync is null) return;

        try
        {
            var path = await PickOpenJsonPathAsync();
            if (string.IsNullOrWhiteSpace(path)) return;

            var profile = _backupService.ImportProfile(path);
            var tweaks = profile.TweakIds
                .Select(TweakCatalog.GetById)
                .Where(t => t is not null)
                .Cast<TweakDefinition>()
                .ToList();

            if (tweaks.Count == 0)
            {
                ShowToast("Empty Profile", "No valid WinSlim tweaks found in that JSON file.", LogLevel.Warning);
                return;
            }

            await OpenDryRunPreviewAsync(
                tweaks,
                isRevert: false,
                title: $"Import & Apply Profile: {profile.Name}",
                backupLabel: $"Before Import: {profile.Name}");
        }
        catch (Exception ex)
        {
            _log.Error("Profile", $"Import failed: {ex.Message}");
            ShowToast("Import Failed", ex.Message, LogLevel.Error);
        }
    }

    private void RefreshSnapshotsList()
    {
        var list = _backupService.ListSnapshots();
        Snapshots.Clear();
        foreach (var snap in list)
        {
            Snapshots.Add(snap);
        }

        if (SelectedSnapshot is null || !Snapshots.Any(s => s.Id == SelectedSnapshot.Id))
        {
            SelectedSnapshot = Snapshots.FirstOrDefault();
        }

        var lastUtc = Snapshots.Count > 0 ? Snapshots.Max(s => s.CreatedAtUtc) : (DateTime?)null;
        LastBackupDisplay = lastUtc.HasValue
            ? lastUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
            : "No snapshot yet";

        var current = Overview;
        Overview = new SystemOverviewInfo
        {
            OsEdition = current.OsEdition,
            OsDisplayVersion = current.OsDisplayVersion,
            OsBuild = current.OsBuild,
            Architecture = current.Architecture,
            IsAdministrator = current.IsAdministrator,
            CpuName = current.CpuName,
            LogicalProcessors = current.LogicalProcessors,
            TotalMemoryMb = current.TotalMemoryMb,
            AvailableMemoryMb = current.AvailableMemoryMb,
            MemoryUsagePercent = current.MemoryUsagePercent,
            SystemUptime = current.SystemUptime,
            AppliedTweaksCount = current.AppliedTweaksCount,
            PartialTweaksCount = current.PartialTweaksCount,
            TotalTweaksCount = current.TotalTweaksCount,
            OptimizationScore = current.OptimizationScore,
            LastBackupUtc = lastUtc,
            BackupCount = Snapshots.Count
        };

        OnPropertyChanged(nameof(HasSnapshots));
    }
}
