using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Models;

namespace WinSlim.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    // ==================== WINDOWS DEFENDER ====================
    [ObservableProperty] private DefenderStatusInfo _defenderStatus = new();
    [ObservableProperty] private string _defenderRealTimeDisplay = "Unknown";
    [ObservableProperty] private string _defenderTamperDisplay = "Unknown";
    [ObservableProperty] private string _defenderCpuCapDisplay = "N/A";
    [ObservableProperty] private string _selectedExclusionKind = "Path";
    [ObservableProperty] private string _newExclusionValue = string.Empty;
    [ObservableProperty] private bool _hasScannedDefender;
    public ObservableCollection<DefenderExclusionEntry> DefenderExclusions { get; } = [];
    public IReadOnlyList<string> DefenderExclusionKinds { get; } = ["Path", "Extension", "Process"];
    public bool HasDefenderExclusions => DefenderExclusions.Count > 0;

    public bool IsDefenderServiceUnavailable =>
        HasScannedDefender && (!DefenderStatus.IsServiceInstalled || !DefenderStatus.IsServiceRunning || !DefenderStatus.IsAvailable);

    public string DefenderUnavailableTitle =>
        !DefenderStatus.IsServiceInstalled
            ? "Windows Defender Is Not Installed"
            : "Windows Defender Service Is Inactive";

    public string DefenderUnavailableMessage =>
        !DefenderStatus.IsServiceInstalled
            ? "WinDefend service was not found on this OS build. Live CPU Cap and Exclusions cannot be configured; Group Policy controls remain available."
            : "WinDefend service is currently stopped or disabled by policy. Live CPU Cap and Exclusions require Defender to be running (Group Policy controls still apply).";

    public bool CanModifyDefenderPreferences =>
        !IsBusy && (!HasScannedDefender || (DefenderStatus.IsAvailable && DefenderStatus.IsServiceRunning));

    [RelayCommand]
    private async Task ScanDefenderStatusAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Inspecting Windows Defender & Tamper Protection status...");
            var status = await Task.Run(() => _defenderService.GetStatusAsync());

            DefenderStatus = status;
            DefenderRealTimeDisplay = !status.IsServiceInstalled
                ? "NOT INSTALLED"
                : !status.IsAvailable
                    ? (status.IsPolicyDisabled ? "DISABLED" : "INACTIVE")
                    : status.RealTimeProtectionEnabled ? "ON" : "OFF";
            DefenderTamperDisplay = !status.IsServiceInstalled
                ? "N/A"
                : !status.IsAvailable
                    ? "Unavailable"
                    : status.TamperProtectionEnabled ? "ON (Locked)" : "OFF (Unlocked)";
            DefenderCpuCapDisplay = status.IsAvailable
                ? $"{status.ScanAvgCpuLoadFactor}%"
                : "N/A";

            DefenderExclusions.Clear();
            foreach (var p in status.ExclusionPaths)
                DefenderExclusions.Add(new DefenderExclusionEntry { Kind = DefenderExclusionKind.Path, Value = p });
            foreach (var ext in status.ExclusionExtensions)
                DefenderExclusions.Add(new DefenderExclusionEntry { Kind = DefenderExclusionKind.Extension, Value = ext });
            foreach (var proc in status.ExclusionProcesses)
                DefenderExclusions.Add(new DefenderExclusionEntry { Kind = DefenderExclusionKind.Process, Value = proc });

            HasScannedDefender = true;
            OnPropertyChanged(nameof(HasDefenderExclusions));
            OnPropertyChanged(nameof(IsDefenderServiceUnavailable));
            OnPropertyChanged(nameof(DefenderUnavailableTitle));
            OnPropertyChanged(nameof(DefenderUnavailableMessage));
            OnPropertyChanged(nameof(CanModifyDefenderPreferences));
            StatusBarMessage = $"Defender status: {status.StatusSummary} (CPU Cap: {DefenderCpuCapDisplay}, Exclusions: {DefenderExclusions.Count})";
            _log.Info("Defender", StatusBarMessage);
        }
        catch (Exception ex)
        {
            _log.Error("Defender", $"Defender inspection failed: {ex.Message}");
            ShowToast("Defender Scan Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    [RelayCommand]
    private void OpenWindowsSecurity()
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo("windowsdefender://threatsettings") { UseShellExecute = true });
            _log.Info("Defender", "Opened Windows Security Threat Protection settings.");
        }
        catch (Exception ex)
        {
            ShowToast("Unable to Open Security", ex.Message, LogLevel.Warning);
        }
    }

    [RelayCommand]
    private async Task SetDefenderCpuCapAsync(string? percentText)
    {
        if (IsBusy || !int.TryParse(percentText, out var percent)) return;

        try
        {
            SetBusy(true, $"Setting Defender scan CPU cap to {percent}%...");
            var res = await Task.Run(() => _defenderService.SetScanCpuLimitAsync(percent));
            ShowToast(
                res.Succeeded ? "Defender CPU Cap Updated" : "Update Failed",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Warning);
        }
        catch (Exception ex)
        {
            _log.Error("Defender", $"CPU cap update failed: {ex.Message}");
            ShowToast("Update Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanDefenderStatusAsync();
    }

    [RelayCommand]
    private async Task DisableDefenderCloudTelemetryAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Disabling Defender cloud reporting & sample submission...");
            var autoBackup = AutoBackupBeforeApply;
            var res = await Task.Run(() => _defenderService.SetCloudTelemetryDisabledAsync(true, autoBackup));
            if (autoBackup)
            {
                RefreshSnapshotsList();
            }

            ShowToast(
                res.Succeeded ? "Defender Telemetry Disabled" : "Notice",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Warning);
        }
        catch (Exception ex)
        {
            _log.Error("Defender", $"Cloud telemetry update failed: {ex.Message}");
            ShowToast("Update Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanDefenderStatusAsync();
    }

    [RelayCommand]
    private async Task AddDefenderExclusionAsync()
    {
        if (IsBusy) return;

        var raw = NewExclusionValue.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            ShowToast("Empty Exclusion", "Enter a folder path, extension (e.g. .pdb), or process name (e.g. dotnet.exe).", LogLevel.Warning);
            return;
        }

        var kind = SelectedExclusionKind switch
        {
            "Extension" => DefenderExclusionKind.Extension,
            "Process" => DefenderExclusionKind.Process,
            _ => DefenderExclusionKind.Path
        };

        try
        {
            SetBusy(true, $"Adding {kind} exclusion...");
            var res = await Task.Run(() => _defenderService.AddExclusionAsync(kind, raw));
            if (res.Succeeded)
            {
                NewExclusionValue = string.Empty;
            }
            ShowToast(
                res.Succeeded ? "Exclusion Added" : "Exclusion Failed",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Error);
        }
        catch (Exception ex)
        {
            _log.Error("Defender", $"Add exclusion failed: {ex.Message}");
            ShowToast("Exclusion Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanDefenderStatusAsync();
    }

    [RelayCommand]
    private async Task RemoveDefenderExclusionAsync(DefenderExclusionEntry? entry)
    {
        if (entry is null || IsBusy) return;

        try
        {
            SetBusy(true, $"Removing {entry.Kind} exclusion...");
            var res = await Task.Run(() => _defenderService.RemoveExclusionAsync(entry.Kind, entry.Value));
            ShowToast(
                res.Succeeded ? "Exclusion Removed" : "Remove Failed",
                res.Message,
                res.Succeeded ? LogLevel.Info : LogLevel.Error);
        }
        catch (Exception ex)
        {
            _log.Error("Defender", $"Remove exclusion failed: {ex.Message}");
            ShowToast("Remove Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanDefenderStatusAsync();
    }

    [RelayCommand]
    private async Task AddCommonDevExclusionsAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Adding common developer build exclusions...");
            var res = await Task.Run(() => _defenderService.AddCommonDevExclusionsAsync());
            ShowToast(
                res.Succeeded ? "Dev Exclusions Added" : "Exclusion Error",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Error);
        }
        catch (Exception ex)
        {
            _log.Error("Defender", $"Add developer exclusions failed: {ex.Message}");
            ShowToast("Exclusion Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanDefenderStatusAsync();
    }

    [RelayCommand]
    private void RequestDisableDefenderFull()
    {
        if (IsBusy) return;

        OpenConfirmModal(
            "Disable Windows Defender (Full Policy)",
            "WinSlim will save a deterministic backup snapshot, disable Windows Defender Real-Time Protection & AntiSpyware policies, and disable all 4 Defender scheduled tasks. Make sure 'Tamper Protection' is turned OFF in Windows Security first. Continue?",
            "Disable Defender",
            isDanger: true,
            async () =>
            {
                try
                {
                    SetBusy(true, "Applying Windows Defender disable policies...");
                    var res = await Task.Run(() => _defenderService.DisableDefenderFullAsync(AutoBackupBeforeApply));
                    ShowToast(
                        res.Succeeded ? "Defender Disabled" : "Action Blocked / Warning",
                        res.Message,
                        res.Succeeded ? LogLevel.Success : LogLevel.Warning);
                }
                finally
                {
                    SetBusy(false, string.Empty);
                }

                await ScanDefenderStatusAsync();
                await RescanSystemAsync();
            });
    }

    [RelayCommand]
    private void RequestEnableDefenderFull()
    {
        if (IsBusy) return;

        OpenConfirmModal(
            "Re-Enable Windows Defender",
            "WinSlim will remove Defender disable policies, re-enable all 4 Defender scheduled tasks, and restore Real-Time Protection defaults. Continue?",
            "Re-Enable Defender",
            isDanger: false,
            async () =>
            {
                try
                {
                    SetBusy(true, "Re-enabling Windows Defender...");
                    var res = await Task.Run(() => _defenderService.EnableDefenderFullAsync());
                    ShowToast(
                        res.Succeeded ? "Defender Re-Enabled" : "Error",
                        res.Message,
                        res.Succeeded ? LogLevel.Success : LogLevel.Warning);
                }
                finally
                {
                    SetBusy(false, string.Empty);
                }

                await ScanDefenderStatusAsync();
                await RescanSystemAsync();
            });
    }
}
