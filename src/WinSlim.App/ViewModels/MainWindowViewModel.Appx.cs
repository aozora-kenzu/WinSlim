using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Models;

namespace WinSlim.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    // ==================== APPX APPS ====================
    [ObservableProperty] private string _appxSearchText = string.Empty;
    [ObservableProperty] private string _selectedAppxFilter = "All Apps";
    [ObservableProperty] private bool _removeProvisionedToo = true;
    [ObservableProperty] private int _selectedAppxCount;
    [ObservableProperty] private bool _hasScannedAppx;
    public ObservableCollection<AppxRowViewModel> FilteredAppx { get; } = [];
    public IReadOnlyList<string> AppxFilters { get; } = ["All Apps", "Safe to Remove", "Optional", "Protected"];

    [RelayCommand]
    private async Task ScanAppxPackagesAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Scanning installed UWP & Provisioned packages...");
            var packages = await Task.Run(() => _appxService.ScanInstalledPackagesAsync());

            _allAppxRows.Clear();
            foreach (var pkg in packages)
            {
                var row = new AppxRowViewModel(pkg);
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(AppxRowViewModel.IsSelected))
                    {
                        SelectedAppxCount = _allAppxRows.Count(r => r.IsSelected);
                    }
                };
                _allAppxRows.Add(row);
            }

            HasScannedAppx = true;
            SelectedAppxCount = 0;
            RefreshFilteredAppx();
            StatusBarMessage = $"Found {_allAppxRows.Count} UWP packages ({_allAppxRows.Count(a => a.Classification == AppxSafetyClassification.SafeToRemove)} safe bloatware).";
            _log.Info("Appx", StatusBarMessage);
        }
        catch (Exception ex)
        {
            _log.Error("Appx", $"Appx scan failed: {ex.Message}");
            ShowToast("Appx Scan Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    [RelayCommand]
    private void SelectAllSafeBloatware()
    {
        foreach (var row in FilteredAppx)
        {
            if (row.Classification == AppxSafetyClassification.SafeToRemove && !row.IsProtected)
            {
                row.IsSelected = true;
            }
        }
    }

    [RelayCommand]
    private void RequestRemoveSelectedAppx()
    {
        if (IsBusy) return;

        var selected = _allAppxRows.Where(r => r.IsSelected && !r.IsProtected).Select(r => r.Package).ToList();
        if (selected.Count == 0)
        {
            ShowToast("No Removable Apps Selected", "Select one or more non-protected UWP apps first.", LogLevel.Warning);
            return;
        }

        OpenConfirmModal(
            $"Remove {selected.Count} UWP Package(s)",
            $"WinSlim will remove {selected.Count} selected app(s)" +
            (RemoveProvisionedToo
                ? ", deprovision them for new users, and write AppxAllUserStore\\Deprovisioned anti-reinstall markers so Windows Update does not silently reinstall them."
                : " for current users."),
            "Remove Apps",
            isDanger: true,
            async () =>
            {
                try
                {
                    SetBusy(true, $"Removing {selected.Count} UWP package(s)...");
                    var results = await Task.Run(() => _appxService.RemovePackagesAsync(selected, RemoveProvisionedToo));
                    var ok = results.Count(r => r.Succeeded);
                    var fail = results.Count - ok;
                    ShowToast(
                        fail == 0 ? "Apps Removed" : "Completed with Warnings",
                        $"{ok} removed, {fail} failed.",
                        fail == 0 ? LogLevel.Success : LogLevel.Warning);
                }
                finally
                {
                    SetBusy(false, string.Empty);
                }

                await ScanAppxPackagesAsync();
            });
    }

    [RelayCommand]
    private async Task ReinstallAppxViaWingetAsync(AppxRowViewModel? row)
    {
        if (row is null || !row.HasWingetId || IsBusy) return;

        var succeeded = false;
        try
        {
            SetBusy(true, $"Reinstalling {row.DisplayName} via winget...");
            var res = await Task.Run(() => _appxService.ReinstallViaWingetAsync(row.Package));
            succeeded = res.Succeeded;
            ShowToast(
                res.Succeeded ? "Reinstalled" : "Winget Failed",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Error);
        }
        catch (Exception ex)
        {
            _log.Error("Appx", $"Winget reinstall failed for '{row.DisplayName}': {ex.Message}");
            ShowToast("Winget Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        if (succeeded)
        {
            await ScanAppxPackagesAsync();
        }
    }

    private void RefreshFilteredAppx()
    {
        var q = AppxSearchText.Trim();
        var filtered = _allAppxRows.Where(r =>
        {
            if (SelectedAppxFilter == "Safe to Remove" && r.Classification != AppxSafetyClassification.SafeToRemove)
                return false;
            if (SelectedAppxFilter == "Optional" && r.Classification != AppxSafetyClassification.Optional)
                return false;
            if (SelectedAppxFilter == "Protected" && r.Classification != AppxSafetyClassification.Protected)
                return false;

            if (!string.IsNullOrEmpty(q))
            {
                return r.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                       || r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                       || r.Category.Contains(q, StringComparison.OrdinalIgnoreCase);
            }

            return true;
        });

        FilteredAppx.Clear();
        foreach (var item in filtered)
        {
            FilteredAppx.Add(item);
        }
    }
}
