using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Models;
using WinSlim.Core.Services;

namespace WinSlim.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    // ==================== SERVICES & SCHEDULED TASKS ====================
    [ObservableProperty] private string _servicesTasksSubTab = "Services";
    [ObservableProperty] private string _servicesSearchText = string.Empty;
    public ObservableCollection<ServiceRowViewModel> FilteredServices { get; } = [];
    public ObservableCollection<TaskRowViewModel> FilteredTasks { get; } = [];

    [RelayCommand]
    private void SelectServicesTasksSubTab(string subTab)
    {
        ServicesTasksSubTab = subTab;
    }

    [RelayCommand]
    private async Task ScanServicesAndTasksAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Inspecting Windows Services & Telemetry Scheduled Tasks...");

            var servicesList = await Task.Run(() =>
            {
                var defs = TweakCatalog.GetManagedServiceDefinitions();
                var list = new List<ServiceRowViewModel>(defs.Count);
                foreach (var def in defs)
                {
                    var state = _serviceAccessor.GetServiceState(def.ServiceName);
                    def.CurrentStatus = state.StatusText;
                    def.StartupMode = state.StartupMode;
                    def.IsInstalled = state.Exists;
                    list.Add(new ServiceRowViewModel(def));
                }
                return list;
            });

            var tasksList = await Task.Run(async () =>
            {
                var defs = TweakCatalog.GetManagedTaskDefinitions();
                var list = new List<TaskRowViewModel>(defs.Count);
                foreach (var def in defs)
                {
                    var state = await _taskAccessor.GetTaskStateAsync(def.TaskPath);
                    def.State = state.StateText;
                    def.IsEnabled = state.IsEnabled;
                    def.Exists = state.Exists;
                    list.Add(new TaskRowViewModel(def));
                }
                return list;
            });

            _allServiceRows.Clear();
            _allServiceRows.AddRange(servicesList);
            _allTaskRows.Clear();
            _allTaskRows.AddRange(tasksList);

            RefreshFilteredServicesAndTasks();
            StatusBarMessage = $"Loaded {_allServiceRows.Count} managed services and {_allTaskRows.Count} scheduled tasks.";
            _log.Info("ServicesTasks", StatusBarMessage);
        }
        catch (Exception ex)
        {
            _log.Error("ServicesTasks", ex.Message);
            ShowToast("Inspection Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    [RelayCommand]
    private async Task SetServiceDisabledAsync(ServiceRowViewModel? row)
    {
        if (row is null || !row.IsInstalled || IsBusy) return;

        var succeeded = false;
        try
        {
            SetBusy(true, $"Disabling service {row.ServiceName}...");
            await Task.Run(() =>
            {
                _serviceAccessor.SetStartupMode(row.ServiceName, ServiceStartupMode.Disabled);
                try { _serviceAccessor.StopService(row.ServiceName, TimeSpan.FromSeconds(8)); } catch { }
            });
            succeeded = true;
            _log.Success("Services", $"Disabled service '{row.ServiceName}'.");
            ShowToast("Service Updated", $"{row.ServiceName} set to Disabled.", LogLevel.Success);
        }
        catch (Exception ex)
        {
            _log.Error("Services", $"Failed to disable '{row.ServiceName}': {ex.Message}");
            ShowToast("Service Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanServicesAndTasksAsync();
        if (succeeded)
        {
            ScheduleSilentTweakRefresh();
        }
    }

    [RelayCommand]
    private async Task SetServiceManualAsync(ServiceRowViewModel? row)
    {
        if (row is null || !row.IsInstalled || IsBusy) return;

        var succeeded = false;
        try
        {
            SetBusy(true, $"Setting service {row.ServiceName} to Manual...");
            await Task.Run(() => _serviceAccessor.SetStartupMode(row.ServiceName, ServiceStartupMode.Manual));
            succeeded = true;
            _log.Success("Services", $"Set service '{row.ServiceName}' to Manual.");
            ShowToast("Service Updated", $"{row.ServiceName} set to Manual.", LogLevel.Success);
        }
        catch (Exception ex)
        {
            _log.Error("Services", $"Failed to set '{row.ServiceName}' to Manual: {ex.Message}");
            ShowToast("Service Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanServicesAndTasksAsync();
        if (succeeded)
        {
            ScheduleSilentTweakRefresh();
        }
    }

    [RelayCommand]
    private async Task ToggleScheduledTaskAsync(TaskRowViewModel? row)
    {
        if (row is null || !row.Exists || IsBusy) return;

        var targetEnabled = !row.IsEnabled;
        var succeeded = false;
        try
        {
            SetBusy(true, $"{(targetEnabled ? "Enabling" : "Disabling")} task {row.TaskName}...");
            await Task.Run(() => _taskAccessor.SetTaskEnabledAsync(row.TaskPath, targetEnabled));
            succeeded = true;
            _log.Success("Tasks", $"Task '{row.TaskName}' set to {(targetEnabled ? "Enabled" : "Disabled")}.");
            ShowToast("Scheduled Task Updated", $"{row.TaskName} is now {(targetEnabled ? "Enabled" : "Disabled")}.", LogLevel.Success);
        }
        catch (Exception ex)
        {
            _log.Error("Tasks", ex.Message);
            ShowToast("Task Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await ScanServicesAndTasksAsync();
        if (succeeded)
        {
            ScheduleSilentTweakRefresh();
        }
    }

    private void RefreshFilteredServicesAndTasks()
    {
        var q = ServicesSearchText.Trim();
        FilteredServices.Clear();
        foreach (var s in _allServiceRows.Where(s =>
                     string.IsNullOrEmpty(q)
                     || s.ServiceName.Contains(q, StringComparison.OrdinalIgnoreCase)
                     || s.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                     || s.Category.Contains(q, StringComparison.OrdinalIgnoreCase)))
        {
            FilteredServices.Add(s);
        }

        FilteredTasks.Clear();
        foreach (var t in _allTaskRows.Where(t =>
                     string.IsNullOrEmpty(q)
                     || t.TaskName.Contains(q, StringComparison.OrdinalIgnoreCase)
                     || t.TaskPath.Contains(q, StringComparison.OrdinalIgnoreCase)
                     || t.Category.Contains(q, StringComparison.OrdinalIgnoreCase)))
        {
            FilteredTasks.Add(t);
        }
    }
}
