using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Models;

namespace WinSlim.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    // ==================== PERSONALIZE & SHELL ====================
    [ObservableProperty] private bool _pendingExplorerRestartBanner;
    [ObservableProperty] private int _personalizeActiveCount;
    public int PersonalizeTotalCount => _allPersonalizeItems.Count;
    public PersonalizeItemViewModel? BatteryPowerModeItem { get; private set; }
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeThemeItems { get; } = [];
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeTaskbarItems { get; } = [];
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeExplorerItems { get; } = [];
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeUsabilityItems { get; } = [];

    [RelayCommand]
    private async Task ScanPersonalizeAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Reading live Windows Personalize & Shell states...");
            var states = await Task.Run(() => _personalizeService.ScanAll());
            ApplyPersonalizeStates(states);
            StatusBarMessage = $"Personalize synced: {PersonalizeActiveCount}/{PersonalizeTotalCount} options enabled.";
        }
        catch (Exception ex)
        {
            _log.Error("Personalize", $"Failed to read Personalize states: {ex.Message}");
            ShowToast("Personalize Scan Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    private void RefreshPersonalizeStatesSync()
    {
        try
        {
            var states = _personalizeService.ScanAll();
            ApplyPersonalizeStates(states);
        }
        catch (Exception ex)
        {
            _log.Warning("Personalize", $"Initial Personalize scan warning: {ex.Message}");
        }
    }

    private void ApplyPersonalizeStates(IReadOnlyList<PersonalizeOptionState> states)
    {
        var byId = states.ToDictionary(s => s.Definition.Id, s => s.IsEnabled, StringComparer.OrdinalIgnoreCase);
        foreach (var item in _allPersonalizeItems)
        {
            if (byId.TryGetValue(item.Id, out var enabled))
            {
                item.SetStateSilently(enabled);
            }
        }

        PersonalizeActiveCount = _allPersonalizeItems.Count(i => i.IsEnabled);
    }

    private void OnPersonalizeItemToggled(PersonalizeItemViewModel item, bool enabled)
    {
        _ = HandlePersonalizeToggledAsync(item, enabled);
    }

    private async Task HandlePersonalizeToggledAsync(PersonalizeItemViewModel item, bool enabled)
    {
        try
        {
            var autoBackup = AutoBackupBeforeApply;
            var result = await Task.Run(() =>
                _personalizeService.SetOptionEnabled(item.Definition, enabled, autoBackup));

            if (!result.Succeeded)
            {
                // Kembalikan state toggle jika penulisan Registry gagal
                item.SetStateSilently(!enabled);
                ShowToast("Personalize Error", result.Message, LogLevel.Error);
                return;
            }

            if (autoBackup)
            {
                RefreshSnapshotsList();
            }

            PersonalizeActiveCount = _allPersonalizeItems.Count(i => i.IsEnabled);

            if (result.RequiresExplorerRestart)
            {
                PendingExplorerRestartBanner = true;
            }

            var suffix = result.RequiresReboot
                ? " Reboot required to take effect."
                : result.RequiresExplorerRestart
                    ? " Restart Explorer to apply immediately."
                    : string.Empty;

            StatusBarMessage = $"{result.Message}{suffix}";
            ShowToast(enabled ? "Enabled" : "Disabled", $"{item.Name}.{suffix}", LogLevel.Success);

            // Sinkronisasi ringan dengan tab Tweaks secara debounce agar tidak memicu scan paralel bertumpuk
            if (!IsBusy)
            {
                ScheduleSilentTweakRefresh();
            }
        }
        catch (Exception ex)
        {
            item.SetStateSilently(!enabled);
            _log.Error("Personalize", $"Toggle '{item.Name}' failed: {ex.Message}");
            ShowToast("Personalize Error", ex.Message, LogLevel.Error);
        }
    }

    private void ScheduleSilentTweakRefresh()
    {
        _silentRefreshCts?.Cancel();
        _silentRefreshCts?.Dispose();
        var cts = new CancellationTokenSource();
        _silentRefreshCts = cts;
        _ = RefreshTweakStatusesSilentAsync(cts.Token);
    }

    private async Task RefreshTweakStatusesSilentAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(350, ct);
            var scans = await Task.Run(() => _engine.ScanAllAsync(ct), ct);
            ct.ThrowIfCancellationRequested();

            var byId = scans.ToDictionary(s => s.Definition.Id, StringComparer.OrdinalIgnoreCase);
            Dispatcher.UIThread.Post(() =>
            {
                foreach (var row in _allTweakRows)
                {
                    if (byId.TryGetValue(row.Id, out var scan))
                    {
                        row.UpdateScan(scan);
                    }
                }
                RefreshOverviewMetrics(scans);
            });
        }
        catch (OperationCanceledException)
        {
            // Dibatalkan oleh toggle berikutnya atau saat aplikasi ditutup
        }
        catch
        {
            // Abaikan kegagalan sinkronisasi background agar tidak mengganggu toggle user
        }
    }

    [RelayCommand]
    private void SetBatteryPowerMode(string? mode)
    {
        if (BatteryPowerModeItem is null || IsBusy) return;

        var wantBestPerformance = string.Equals(mode, "BestPerformance", StringComparison.OrdinalIgnoreCase);
        if (BatteryPowerModeItem.IsEnabled != wantBestPerformance)
        {
            BatteryPowerModeItem.IsEnabled = wantBestPerformance;
        }
    }

    [RelayCommand]
    private void DismissExplorerRestartBanner()
    {
        PendingExplorerRestartBanner = false;
    }

    [RelayCommand]
    private void RequestResetPersonalizeDefaults()
    {
        if (IsBusy) return;

        OpenConfirmModal(
            "Reset Personalize to Windows Defaults",
            $"WinSlim will restore all {PersonalizeTotalCount} Theme, Taskbar, File Explorer, Context Menu, and Usability options back to Windows defaults. Continue?",
            "Reset Defaults",
            isDanger: true,
            async () =>
            {
                try
                {
                    SetBusy(true, "Resetting Personalize & Shell options to Windows defaults...");
                    var autoBackup = AutoBackupBeforeApply;
                    var res = await Task.Run(() => _personalizeService.ResetAllToDefaults(autoBackup));
                    var states = await Task.Run(() => _personalizeService.ScanAll());
                    ApplyPersonalizeStates(states);
                    PendingExplorerRestartBanner = true;

                    ShowToast(
                        res.Succeeded ? "Personalize Reset" : "Reset Completed with Warnings",
                        res.Message,
                        res.Succeeded ? LogLevel.Success : LogLevel.Warning);
                }
                finally
                {
                    SetBusy(false, string.Empty);
                }

                await RescanSystemAsync();
            });
    }
}
