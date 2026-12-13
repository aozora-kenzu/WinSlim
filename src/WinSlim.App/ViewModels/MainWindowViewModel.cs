using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core;
using WinSlim.Core.Models;
using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.App.ViewModels;

// ViewModel pusat aplikasi WinSlim dengan arsitektur MVVM untuk 6 tab, Live Logs, Toast, dan Modal custom
[SupportedOSPlatform("windows")]
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly PortableStorageService _storage;
    private readonly LogService _log;
    private readonly TweakEngine _engine;
    private readonly BackupRestoreService _backupService;
    private readonly WindowsRestorePointService _restorePointService;
    private readonly AppxManagerService _appxService;
    private readonly WindowsDefenderService _defenderService;
    private readonly PersonalizeService _personalizeService;
    private readonly SystemInfoService _systemInfoService;
    private readonly GitHubUpdateService _updateService;
    private readonly IServiceAccessor _serviceAccessor;
    private readonly IScheduledTaskAccessor _taskAccessor;

    private readonly List<TweakRowViewModel> _allTweakRows = [];
    private readonly List<AppxRowViewModel> _allAppxRows = [];
    private readonly List<ServiceRowViewModel> _allServiceRows = [];
    private readonly List<TaskRowViewModel> _allTaskRows = [];
    private readonly List<PersonalizeItemViewModel> _allPersonalizeItems = [];

    private IReadOnlyList<TweakDefinition> _pendingDryRunTweaks = [];
    private bool _pendingDryRunIsRevert;
    private string? _pendingDryRunBackupLabel;
    private bool _isLoadingSettings;

    // ==================== NAVIGASI & STATE GLOBAL ====================
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveTabDisplayName))]
    private string _activeTab = "Overview";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SidebarWidth))]
    private bool _isSidebarCollapsed;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _busyMessage = string.Empty;
    [ObservableProperty] private string _statusBarMessage = "Ready";
    [ObservableProperty] private bool _isLogsExpanded;
    [ObservableProperty] private double _logsPanelHeight = 180;
    [ObservableProperty] private bool _isAdministrator = true;

    public double SidebarWidth => IsSidebarCollapsed ? 58 : 228;
    public int TotalCatalogTweaks => _allTweakRows.Count;
    public bool HasSnapshots => Snapshots.Count > 0;

    public string ActiveTabDisplayName => ActiveTab switch
    {
        "Overview" => "Overview",
        "Tweaks" => "System Tweaks",
        "Personalize" => "Personalize & Shell",
        "Apps" => "UWP & Provisioned Apps",
        "Defender" => "Windows Defender Control",
        "ServicesTasks" => "Services & Tasks",
        "Backups" => "Backups & Profiles",
        "Settings" => "Settings",
        _ => ActiveTab
    };

    // ==================== PERSONALIZE & SHELL ====================
    [ObservableProperty] private bool _pendingExplorerRestartBanner;
    [ObservableProperty] private int _personalizeActiveCount;
    public int PersonalizeTotalCount => _allPersonalizeItems.Count;
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeThemeItems { get; } = [];
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeTaskbarItems { get; } = [];
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeExplorerItems { get; } = [];
    public ObservableCollection<PersonalizeItemViewModel> PersonalizeUsabilityItems { get; } = [];

    // ==================== WINDOWS DEFENDER ====================
    [ObservableProperty] private DefenderStatusInfo _defenderStatus = new();
    [ObservableProperty] private string _defenderRealTimeDisplay = "Unknown";
    [ObservableProperty] private string _defenderTamperDisplay = "Unknown";
    [ObservableProperty] private string _selectedExclusionKind = "Path";
    [ObservableProperty] private string _newExclusionValue = string.Empty;
    [ObservableProperty] private bool _hasScannedDefender;
    public ObservableCollection<DefenderExclusionEntry> DefenderExclusions { get; } = [];
    public IReadOnlyList<string> DefenderExclusionKinds { get; } = ["Path", "Extension", "Process"];
    public bool HasDefenderExclusions => DefenderExclusions.Count > 0;

    // ==================== OVERVIEW ====================
    [ObservableProperty] private SystemOverviewInfo _overview = new();
    [ObservableProperty] private string _uptimeDisplay = "0h 0m";
    [ObservableProperty] private string _memoryDisplay = "0 / 0 MB";
    [ObservableProperty] private string _lastBackupDisplay = "No backup yet";
    public ObservableCollection<PresetCardViewModel> Presets { get; } = [];

    // ==================== TWEAKS ====================
    [ObservableProperty] private string _tweakSearchText = string.Empty;
    [ObservableProperty] private string _selectedCategoryFilter = "All Categories";
    [ObservableProperty] private string _selectedRiskFilter = "All Risks";
    [ObservableProperty] private string _selectedStatusFilter = "All Status";
    [ObservableProperty] private int _selectedTweaksCount;
    public ObservableCollection<TweakRowViewModel> FilteredTweaks { get; } = [];
    public IReadOnlyList<string> CategoryFilters { get; } =
    [
        "All Categories",
        "Privacy & Telemetry",
        "UI & Shell",
        "Services",
        "Scheduled Tasks",
        "Power & Performance",
        "Network & Ads"
    ];
    public IReadOnlyList<string> RiskFilters { get; } = ["All Risks", "Safe", "Moderate", "Advanced"];
    public IReadOnlyList<string> StatusFilters { get; } = ["All Status", "Default", "Partial", "Applied"];

    // ==================== APPX APPS ====================
    [ObservableProperty] private string _appxSearchText = string.Empty;
    [ObservableProperty] private string _selectedAppxFilter = "All Apps";
    [ObservableProperty] private bool _removeProvisionedToo = true;
    [ObservableProperty] private int _selectedAppxCount;
    [ObservableProperty] private bool _hasScannedAppx;
    public ObservableCollection<AppxRowViewModel> FilteredAppx { get; } = [];
    public IReadOnlyList<string> AppxFilters { get; } = ["All Apps", "Safe to Remove", "Optional", "Protected"];

    // ==================== SERVICES & TASKS ====================
    [ObservableProperty] private string _servicesTasksSubTab = "Services";
    [ObservableProperty] private string _servicesSearchText = string.Empty;
    public ObservableCollection<ServiceRowViewModel> FilteredServices { get; } = [];
    public ObservableCollection<TaskRowViewModel> FilteredTasks { get; } = [];

    // ==================== BACKUPS & PROFILES ====================
    [ObservableProperty] private BackupSnapshot? _selectedSnapshot;
    [ObservableProperty] private string _customProfileName = "My WinSlim Profile";
    public ObservableCollection<BackupSnapshot> Snapshots { get; } = [];

    // ==================== SETTINGS ====================
    [ObservableProperty] private bool _autoBackupBeforeApply = true;
    [ObservableProperty] private bool _autoCreateRestorePoint;
    [ObservableProperty] private bool _allowAdvancedTweaks;
    [ObservableProperty] private bool _confirmBeforeApply = true;
    [ObservableProperty] private bool _autoScanOnStartup = true;
    [ObservableProperty] private string _updateStatusText = $"Current version: v{AppMetadata.Version}";
    public string DataFolderPath => _storage.Paths.DataDirectory;

    // ==================== LOGS, TOASTS & MODALS ====================
    public ObservableCollection<LogEntry> LogEntries { get; } = [];
    public ObservableCollection<ToastNotificationItem> Toasts { get; } = [];

    [ObservableProperty] private bool _isDryRunModalOpen;
    [ObservableProperty] private DryRunPreview? _activeDryRunPreview;
    [ObservableProperty] private bool _isConfirmModalOpen;
    [ObservableProperty] private ConfirmModalRequest? _activeConfirmModal;
    [ObservableProperty] private bool _isAboutModalOpen;

    // Callback opsional untuk dialog file picker dari View (Export / Import Preset JSON)
    public Func<string, Task<string?>>? PickSaveJsonPathAsync { get; set; }
    public Func<Task<string?>>? PickOpenJsonPathAsync { get; set; }

    public string AppTitle => $"{AppMetadata.AppName} v{AppMetadata.Version}";
    public string AppVersion => AppMetadata.Version;
    public string DeveloperName => AppMetadata.Developer;
    public string OrganizationName => AppMetadata.Organization;
    public string DeveloperEmail => AppMetadata.Email;
    public string DeveloperWebsite => AppMetadata.Website;
    public string DeveloperTelegram => AppMetadata.Telegram;
    public string RepositoryUrl => AppMetadata.RepositoryUrl;
    public string LicenseText => AppMetadata.License;

    public MainWindowViewModel(
        PortableStorageService storage,
        LogService log,
        TweakEngine engine,
        BackupRestoreService backupService,
        WindowsRestorePointService restorePointService,
        AppxManagerService appxService,
        WindowsDefenderService defenderService,
        PersonalizeService personalizeService,
        SystemInfoService systemInfoService,
        GitHubUpdateService updateService,
        IServiceAccessor serviceAccessor,
        IScheduledTaskAccessor taskAccessor)
    {
        _storage = storage;
        _log = log;
        _engine = engine;
        _backupService = backupService;
        _restorePointService = restorePointService;
        _appxService = appxService;
        _defenderService = defenderService;
        _personalizeService = personalizeService;
        _systemInfoService = systemInfoService;
        _updateService = updateService;
        _serviceAccessor = serviceAccessor;
        _taskAccessor = taskAccessor;

        IsAdministrator = SystemInfoService.IsRunningAsAdministrator();

        foreach (var preset in TweakCatalog.GetBuiltInPresets())
        {
            Presets.Add(new PresetCardViewModel(preset));
        }

        foreach (var opt in PersonalizeService.GetAllOptions())
        {
            var item = new PersonalizeItemViewModel(opt, OnPersonalizeItemToggled);
            _allPersonalizeItems.Add(item);
            switch (opt.Group)
            {
                case PersonalizeGroup.ThemeAndVisuals:
                    PersonalizeThemeItems.Add(item);
                    break;
                case PersonalizeGroup.TaskbarAndStart:
                    PersonalizeTaskbarItems.Add(item);
                    break;
                case PersonalizeGroup.ExplorerAndContextMenu:
                    PersonalizeExplorerItems.Add(item);
                    break;
                case PersonalizeGroup.UsabilityAndQol:
                    PersonalizeUsabilityItems.Add(item);
                    break;
            }
        }

        foreach (var tweak in TweakCatalog.GetAll())
        {
            var row = new TweakRowViewModel(tweak);
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(TweakRowViewModel.IsSelected))
                {
                    if (row.IsSelected && row.Risk == RiskLevel.Advanced && !AllowAdvancedTweaks)
                    {
                        row.IsSelected = false;
                        ShowToast("Advanced Locked", "Enable 'Allow Advanced Tweaks' in Settings first.", LogLevel.Warning);
                        return;
                    }
                    SelectedTweaksCount = _allTweakRows.Count(r => r.IsSelected);
                }
            };
            _allTweakRows.Add(row);
        }

        LoadSettingsIntoViewModel();
        RefreshFilteredTweaks();
        RefreshSnapshotsList();

        _log.EntryAdded += OnLogEntryAdded;
        foreach (var existing in _log.GetSnapshot())
        {
            LogEntries.Add(existing);
        }

        _log.Info("App", $"WinSlim v{AppMetadata.Version} initialized (Admin={IsAdministrator}).");
    }

    public async Task InitializeAsync()
    {
        RefreshPersonalizeStatesSync();

        if (AutoScanOnStartup)
        {
            await RescanSystemAsync();
        }
        else
        {
            RefreshOverviewMetrics([]);
        }
    }

    // ==================== NAVIGASI ====================
    [RelayCommand]
    private void SelectTab(string tabName)
    {
        ActiveTab = tabName;
        SaveCurrentSettings();

        if (tabName == "Personalize" && !IsBusy)
        {
            _ = ScanPersonalizeAsync();
        }
        else if (tabName == "Apps" && !HasScannedAppx && !IsBusy)
        {
            _ = ScanAppxPackagesAsync();
        }
        else if (tabName == "Defender" && !HasScannedDefender && !IsBusy)
        {
            _ = ScanDefenderStatusAsync();
        }
        else if (tabName == "ServicesTasks" && _allServiceRows.Count == 0 && !IsBusy)
        {
            _ = ScanServicesAndTasksAsync();
        }
    }

    // ==================== PERSONALIZE & SHELL ====================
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
        var result = _personalizeService.SetOptionEnabled(item.Definition, enabled);
        if (!result.Succeeded)
        {
            // Kembalikan state toggle jika penulisan Registry gagal
            item.SetStateSilently(!enabled);
            ShowToast("Personalize Error", result.Message, LogLevel.Error);
            return;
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

        // Sinkronisasi ringan dengan tab Tweaks secara latar belakang agar status tidak bentrok
        if (!IsBusy)
        {
            _ = RefreshTweakStatusesSilentAsync();
        }
    }

    private async Task RefreshTweakStatusesSilentAsync()
    {
        try
        {
            var scans = await Task.Run(() => _engine.ScanAllAsync());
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
        catch
        {
            // Abaikan kegagalan sinkronisasi background agar tidak mengganggu toggle user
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
            "WinSlim will restore all 21 Theme, Taskbar, File Explorer, Context Menu, and Usability options back to Windows defaults. Continue?",
            "Reset Defaults",
            isDanger: true,
            async () =>
            {
                try
                {
                    SetBusy(true, "Resetting Personalize & Shell options to Windows defaults...");
                    var res = await Task.Run(() => _personalizeService.ResetAllToDefaults());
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

    // ==================== WINDOWS DEFENDER CONTROL ====================
    [RelayCommand]
    private async Task ScanDefenderStatusAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Inspecting Windows Defender & Tamper Protection status...");
            var status = await Task.Run(() => _defenderService.GetStatusAsync());

            DefenderStatus = status;
            DefenderRealTimeDisplay = status.RealTimeProtectionEnabled ? "ON" : "OFF";
            DefenderTamperDisplay = status.TamperProtectionEnabled ? "ON (Locked)" : "OFF (Unlocked)";

            DefenderExclusions.Clear();
            foreach (var p in status.ExclusionPaths)
                DefenderExclusions.Add(new DefenderExclusionEntry { Kind = DefenderExclusionKind.Path, Value = p });
            foreach (var ext in status.ExclusionExtensions)
                DefenderExclusions.Add(new DefenderExclusionEntry { Kind = DefenderExclusionKind.Extension, Value = ext });
            foreach (var proc in status.ExclusionProcesses)
                DefenderExclusions.Add(new DefenderExclusionEntry { Kind = DefenderExclusionKind.Process, Value = proc });

            HasScannedDefender = true;
            OnPropertyChanged(nameof(HasDefenderExclusions));
            StatusBarMessage = $"Defender status: {status.StatusSummary} (CPU Cap: {status.ScanAvgCpuLoadFactor}%, Exclusions: {DefenderExclusions.Count})";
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
            Process.Start(new ProcessStartInfo("windowsdefender://threatsettings") { UseShellExecute = true });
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
            var res = await Task.Run(() => _defenderService.SetCloudTelemetryDisabledAsync(true));
            ShowToast(
                res.Succeeded ? "Defender Telemetry Disabled" : "Notice",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Warning);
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

    [RelayCommand]
    private void SelectServicesTasksSubTab(string subTab)
    {
        ServicesTasksSubTab = subTab;
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarCollapsed = !IsSidebarCollapsed;
        SaveCurrentSettings();
    }

    [RelayCommand]
    private void ToggleLogsPanel()
    {
        IsLogsExpanded = !IsLogsExpanded;
        SaveCurrentSettings();
    }

    [RelayCommand]
    private void ClearLogs()
    {
        _log.ClearMemory();
        LogEntries.Clear();
    }

    // ==================== PEMINDAIAN SISTEM ====================
    [RelayCommand]
    private async Task RescanSystemAsync()
    {
        if (IsBusy) return;

        try
        {
            SetBusy(true, "Scanning Windows telemetry, registry, services, and tasks...");
            var scans = await Task.Run(() => _engine.ScanAllAsync());

            var byId = scans.ToDictionary(s => s.Definition.Id, StringComparer.OrdinalIgnoreCase);
            foreach (var row in _allTweakRows)
            {
                if (byId.TryGetValue(row.Id, out var scan))
                {
                    row.UpdateScan(scan);
                }
            }

            RefreshFilteredTweaks();
            RefreshSnapshotsList();
            RefreshOverviewMetrics(scans);
            RefreshPersonalizeStatesSync();

            StatusBarMessage = $"Scan complete: {Overview.AppliedTweaksCount}/{Overview.TotalTweaksCount} tweaks applied ({Overview.OptimizationScore}% score)";
            _log.Success("Scanner", StatusBarMessage);
        }
        catch (Exception ex)
        {
            _log.Error("Scanner", $"System scan failed: {ex.Message}");
            ShowToast("Scan Failed", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    // ==================== PRESETS & TWEAKS ====================
    [RelayCommand]
    private async Task PreviewPresetAsync(PresetCardViewModel? card)
    {
        if (card is null || IsBusy) return;

        var tweaks = card.Profile.TweakIds
            .Select(TweakCatalog.GetById)
            .Where(t => t is not null)
            .Cast<TweakDefinition>()
            .ToList();

        await OpenDryRunPreviewAsync(
            tweaks,
            isRevert: false,
            title: $"Apply Preset: {card.Name}",
            backupLabel: $"Before Preset: {card.Name}");
    }

    [RelayCommand]
    private void SelectAllSafeTweaks()
    {
        foreach (var row in FilteredTweaks)
        {
            row.IsSelected = row.Risk == RiskLevel.Safe && row.Status != TweakStatus.Applied;
        }
    }

    [RelayCommand]
    private void ClearTweakSelection()
    {
        foreach (var row in _allTweakRows)
        {
            row.IsSelected = false;
        }
    }

    [RelayCommand]
    private async Task PreviewApplySelectedTweaksAsync()
    {
        var selected = _allTweakRows.Where(r => r.IsSelected).Select(r => r.Definition).ToList();
        if (selected.Count == 0)
        {
            ShowToast("No Tweaks Selected", "Select one or more tweaks first.", LogLevel.Warning);
            return;
        }

        await OpenDryRunPreviewAsync(
            selected,
            isRevert: false,
            title: $"Apply {selected.Count} Selected Tweak(s)",
            backupLabel: $"Auto Backup ({selected.Count} tweaks)");
    }

    [RelayCommand]
    private async Task PreviewRevertSelectedTweaksAsync()
    {
        var selected = _allTweakRows.Where(r => r.IsSelected).Select(r => r.Definition).ToList();
        if (selected.Count == 0)
        {
            ShowToast("No Tweaks Selected", "Select one or more tweaks to revert.", LogLevel.Warning);
            return;
        }

        await OpenDryRunPreviewAsync(
            selected,
            isRevert: true,
            title: $"Revert {selected.Count} Selected Tweak(s)",
            backupLabel: null);
    }

    private async Task OpenDryRunPreviewAsync(
        IReadOnlyList<TweakDefinition> tweaks,
        bool isRevert,
        string title,
        string? backupLabel)
    {
        try
        {
            SetBusy(true, "Computing exact Dry-Run Preview...");
            var preview = await Task.Run(() => _engine.BuildDryRunPreviewAsync(tweaks, isRevert, title));
            _pendingDryRunTweaks = tweaks;
            _pendingDryRunIsRevert = isRevert;
            _pendingDryRunBackupLabel = backupLabel;
            ActiveDryRunPreview = preview;
            IsDryRunModalOpen = true;
        }
        catch (Exception ex)
        {
            _log.Error("DryRun", $"Failed to build preview: {ex.Message}");
            ShowToast("Preview Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    [RelayCommand]
    private void CloseDryRunModal()
    {
        IsDryRunModalOpen = false;
        ActiveDryRunPreview = null;
    }

    [RelayCommand]
    private async Task ConfirmExecuteDryRunAsync()
    {
        var tweaks = _pendingDryRunTweaks;
        var isRevert = _pendingDryRunIsRevert;
        var backupLabel = _pendingDryRunBackupLabel;
        IsDryRunModalOpen = false;
        ActiveDryRunPreview = null;

        if (tweaks.Count == 0 || IsBusy) return;

        try
        {
            if (!isRevert && AutoCreateRestorePoint)
            {
                SetBusy(true, "Creating Windows System Restore Point...");
                await Task.Run(() => _restorePointService.CreateRestorePointAsync(backupLabel));
            }

            SetBusy(true, isRevert ? "Reverting selected tweaks..." : "Applying tweaks and saving backup...");
            var result = isRevert
                ? await Task.Run(() => _engine.RevertTweaksAsync(tweaks))
                : await Task.Run(() => _engine.ApplyTweaksAsync(tweaks, AutoBackupBeforeApply, backupLabel));

            var actionWord = isRevert ? "Reverted" : "Applied";
            if (result.Succeeded)
            {
                var suffix = result.RequiresReboot
                    ? " Reboot recommended for full effect."
                    : result.RequiresExplorerRestart
                        ? " Restart Explorer to see UI updates immediately."
                        : string.Empty;
                ShowToast($"{actionWord} Successfully", $"{result.SucceededCount} tweak(s) processed.{suffix}", LogLevel.Success);
            }
            else
            {
                ShowToast($"{actionWord} with Errors", $"{result.SucceededCount} succeeded, {result.FailedCount} failed. Check Live Logs.", LogLevel.Warning);
            }

            ClearTweakSelection();
        }
        catch (Exception ex)
        {
            _log.Error("Execution", ex.Message);
            ShowToast("Execution Error", ex.Message, LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }

        await RescanSystemAsync();
    }

    [RelayCommand]
    private void RequestRestartExplorer()
    {
        OpenConfirmModal(
            "Restart Windows Explorer",
            "Restarting explorer.exe applies taskbar, Start menu, and context menu changes immediately. Open File Explorer windows will close.",
            "Restart Explorer",
            isDanger: false,
            async () =>
            {
                await Task.Run(() =>
                {
                    foreach (var p in Process.GetProcessesByName("explorer"))
                    {
                        try { p.Kill(); p.WaitForExit(3000); } catch { }
                    }
                    Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
                });
                PendingExplorerRestartBanner = false;
                _log.Success("Shell", "Windows Explorer restarted.");
                ShowToast("Explorer Restarted", "Shell UI changes are now active.", LogLevel.Success);
            });
    }

    // ==================== APPX APPS ====================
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
        var selected = _allAppxRows.Where(r => r.IsSelected && !r.IsProtected).Select(r => r.Package).ToList();
        if (selected.Count == 0)
        {
            ShowToast("No Removable Apps Selected", "Select one or more non-protected UWP apps first.", LogLevel.Warning);
            return;
        }

        OpenConfirmModal(
            $"Remove {selected.Count} UWP Package(s)",
            $"WinSlim will remove {selected.Count} selected app(s)" +
            (RemoveProvisionedToo ? " and their Provisioned packages so they do not return for new users." : " for current users."),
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

        try
        {
            SetBusy(true, $"Reinstalling {row.DisplayName} via winget...");
            var res = await Task.Run(() => _appxService.ReinstallViaWingetAsync(row.Package));
            ShowToast(
                res.Succeeded ? "Reinstalled" : "Winget Failed",
                res.Message,
                res.Succeeded ? LogLevel.Success : LogLevel.Error);
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    // ==================== SERVICES & SCHEDULED TASKS ====================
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

        try
        {
            SetBusy(true, $"Disabling service {row.ServiceName}...");
            await Task.Run(() =>
            {
                _serviceAccessor.SetStartupMode(row.ServiceName, ServiceStartupMode.Disabled);
                try { _serviceAccessor.StopService(row.ServiceName, TimeSpan.FromSeconds(8)); } catch { }
            });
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
    }

    [RelayCommand]
    private async Task SetServiceManualAsync(ServiceRowViewModel? row)
    {
        if (row is null || !row.IsInstalled || IsBusy) return;

        try
        {
            SetBusy(true, $"Setting service {row.ServiceName} to Manual...");
            await Task.Run(() => _serviceAccessor.SetStartupMode(row.ServiceName, ServiceStartupMode.Manual));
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
    }

    [RelayCommand]
    private async Task ToggleScheduledTaskAsync(TaskRowViewModel? row)
    {
        if (row is null || !row.Exists || IsBusy) return;

        var targetEnabled = !row.IsEnabled;
        try
        {
            SetBusy(true, $"{(targetEnabled ? "Enabling" : "Disabling")} task {row.TaskName}...");
            await Task.Run(() => _taskAccessor.SetTaskEnabledAsync(row.TaskPath, targetEnabled));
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
    }

    // ==================== BACKUPS, RESTORE POINT & PROFILES ====================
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

        string? savePath = null;
        if (PickSaveJsonPathAsync is not null)
        {
            savePath = await PickSaveJsonPathAsync($"{CustomProfileName}.json");
            if (string.IsNullOrWhiteSpace(savePath))
            {
                return;
            }
        }

        var path = _backupService.ExportProfile(CustomProfileName, ids, savePath);
        ShowToast("Profile Exported", $"Saved {ids.Count} tweaks to {Path.GetFileName(path)}.", LogLevel.Success);
    }

    [RelayCommand]
    private async Task ImportProfileAndPreviewAsync()
    {
        if (PickOpenJsonPathAsync is null) return;

        var path = await PickOpenJsonPathAsync();
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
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

    // ==================== SETTINGS, ABOUT & UPDATES ====================
    [RelayCommand]
    private void OpenDataFolder()
    {
        _storage.Paths.EnsureDirectories();
        Process.Start(new ProcessStartInfo("explorer.exe", _storage.Paths.DataDirectory) { UseShellExecute = true });
    }

    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        if (IsBusy) return;

        try
        {
            UpdateStatusText = "Checking GitHub Releases...";
            var res = await Task.Run(() => _updateService.CheckForUpdatesAsync());
            if (!res.Succeeded)
            {
                UpdateStatusText = $"Check failed: {res.ErrorMessage}";
                ShowToast("Update Check Failed", res.ErrorMessage, LogLevel.Warning);
                return;
            }

            if (res.HasUpdate)
            {
                UpdateStatusText = $"New version available: v{res.LatestVersion} (current v{res.CurrentVersion})";
                ShowToast("Update Available", $"WinSlim v{res.LatestVersion} is available on GitHub.", LogLevel.Success);
            }
            else
            {
                UpdateStatusText = $"Up to date (v{res.CurrentVersion})";
                ShowToast("Up to Date", $"WinSlim v{res.CurrentVersion} is the latest version.", LogLevel.Info);
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Check failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenAboutModal() => IsAboutModalOpen = true;

    [RelayCommand]
    private void CloseAboutModal() => IsAboutModalOpen = false;

    [RelayCommand]
    private void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ShowToast("Open Link Failed", ex.Message, LogLevel.Warning);
        }
    }

    // ==================== CONFIRM MODAL & TOASTS ====================
    private void OpenConfirmModal(string title, string message, string confirmLabel, bool isDanger, Func<Task> onConfirm)
    {
        ActiveConfirmModal = new ConfirmModalRequest
        {
            Title = title,
            Message = message,
            ConfirmLabel = confirmLabel,
            IsDanger = isDanger,
            OnConfirmAsync = onConfirm
        };
        IsConfirmModalOpen = true;
    }

    [RelayCommand]
    private void CloseConfirmModal()
    {
        IsConfirmModalOpen = false;
        ActiveConfirmModal = null;
    }

    [RelayCommand]
    private async Task AcceptConfirmModalAsync()
    {
        var callback = ActiveConfirmModal?.OnConfirmAsync;
        IsConfirmModalOpen = false;
        ActiveConfirmModal = null;
        if (callback is not null)
        {
            await callback();
        }
    }

    public void ShowToast(string title, string message, LogLevel severity = LogLevel.Info)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var toast = new ToastNotificationItem
            {
                Title = title,
                Message = message,
                Severity = severity
            };
            Toasts.Add(toast);
            while (Toasts.Count > 4)
            {
                Toasts.RemoveAt(0);
            }

            _ = AutoDismissToastAsync(toast.Id);
        });
    }

    [RelayCommand]
    private void DismissToast(ToastNotificationItem? toast)
    {
        if (toast is not null)
        {
            Toasts.Remove(toast);
        }
    }

    private async Task AutoDismissToastAsync(Guid id)
    {
        await Task.Delay(TimeSpan.FromSeconds(5));
        Dispatcher.UIThread.Post(() =>
        {
            var item = Toasts.FirstOrDefault(t => t.Id == id);
            if (item is not null)
            {
                Toasts.Remove(item);
            }
        });
    }

    // ==================== FILTER & REACTIVE HANDLERS ====================
    partial void OnTweakSearchTextChanged(string value) => RefreshFilteredTweaks();
    partial void OnSelectedCategoryFilterChanged(string value) => RefreshFilteredTweaks();
    partial void OnSelectedRiskFilterChanged(string value) => RefreshFilteredTweaks();
    partial void OnSelectedStatusFilterChanged(string value) => RefreshFilteredTweaks();
    partial void OnAppxSearchTextChanged(string value) => RefreshFilteredAppx();
    partial void OnSelectedAppxFilterChanged(string value) => RefreshFilteredAppx();
    partial void OnServicesSearchTextChanged(string value) => RefreshFilteredServicesAndTasks();

    partial void OnAutoBackupBeforeApplyChanged(bool value) => SaveCurrentSettings();
    partial void OnAutoCreateRestorePointChanged(bool value) => SaveCurrentSettings();
    partial void OnAllowAdvancedTweaksChanged(bool value) => SaveCurrentSettings();
    partial void OnConfirmBeforeApplyChanged(bool value) => SaveCurrentSettings();
    partial void OnAutoScanOnStartupChanged(bool value) => SaveCurrentSettings();

    private void RefreshFilteredTweaks()
    {
        var q = TweakSearchText.Trim();
        var filtered = _allTweakRows.Where(r =>
        {
            if (SelectedCategoryFilter != "All Categories" &&
                !string.Equals(r.CategoryName, SelectedCategoryFilter, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (SelectedRiskFilter != "All Risks" &&
                !string.Equals(r.Risk.ToString(), SelectedRiskFilter, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (SelectedStatusFilter != "All Status" &&
                !string.Equals(r.Status.ToString(), SelectedStatusFilter, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(q))
            {
                return r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                       || r.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
                       || r.Id.Contains(q, StringComparison.OrdinalIgnoreCase)
                       || r.Definition.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase));
            }

            return true;
        });

        FilteredTweaks.Clear();
        foreach (var item in filtered)
        {
            FilteredTweaks.Add(item);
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

        OnPropertyChanged(nameof(HasSnapshots));
    }

    private void RefreshOverviewMetrics(IReadOnlyList<TweakScanResult> scans)
    {
        Overview = _systemInfoService.CollectOverview(scans, Snapshots);
        UptimeDisplay = $"{(int)Overview.SystemUptime.TotalHours}h {Overview.SystemUptime.Minutes}m";
        var usedMb = Math.Max(0, Overview.TotalMemoryMb - Overview.AvailableMemoryMb);
        MemoryDisplay = $"{usedMb / 1024.0:0.0} / {Overview.TotalMemoryMb / 1024.0:0.0} GB ({Overview.MemoryUsagePercent:0}%)";
        LastBackupDisplay = Overview.LastBackupUtc.HasValue
            ? Overview.LastBackupUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")
            : "No snapshot yet";
    }

    private void LoadSettingsIntoViewModel()
    {
        _isLoadingSettings = true;
        try
        {
            var s = _storage.LoadSettings();
            AutoBackupBeforeApply = s.AutoBackupBeforeApply;
            AutoCreateRestorePoint = s.AutoCreateRestorePoint;
            AllowAdvancedTweaks = s.AllowAdvancedTweaks;
            ConfirmBeforeApply = s.ConfirmBeforeApply;
            AutoScanOnStartup = s.AutoScanOnStartup;
            IsLogsExpanded = s.ShowLogsPanelOnStartup;
            LogsPanelHeight = s.LogsPanelHeight is >= 100 and <= 900 ? s.LogsPanelHeight : 180;
            IsSidebarCollapsed = s.IsSidebarCollapsed;
            ActiveTab = string.IsNullOrWhiteSpace(s.LastActiveTab) ? "Overview" : s.LastActiveTab;
        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    public void CommitLogsPanelHeight() => SaveCurrentSettings();

    private void SaveCurrentSettings()
    {
        if (_isLoadingSettings)
        {
            return;
        }

        _storage.SaveSettings(new AppSettings
        {
            AutoBackupBeforeApply = AutoBackupBeforeApply,
            AutoCreateRestorePoint = AutoCreateRestorePoint,
            AllowAdvancedTweaks = AllowAdvancedTweaks,
            ConfirmBeforeApply = ConfirmBeforeApply,
            AutoScanOnStartup = AutoScanOnStartup,
            ShowLogsPanelOnStartup = IsLogsExpanded,
            LogsPanelHeight = Math.Round(LogsPanelHeight),
            IsSidebarCollapsed = IsSidebarCollapsed,
            LastActiveTab = ActiveTab
        });
    }

    private void SetBusy(bool busy, string message)
    {
        IsBusy = busy;
        BusyMessage = message;
        if (!string.IsNullOrWhiteSpace(message))
        {
            StatusBarMessage = message;
        }
    }

    private void OnLogEntryAdded(LogEntry entry)
    {
        Dispatcher.UIThread.Post(() =>
        {
            LogEntries.Add(entry);
            while (LogEntries.Count > 500)
            {
                LogEntries.RemoveAt(0);
            }
        });
    }

    public void Dispose()
    {
        _log.EntryAdded -= OnLogEntryAdded;
    }
}
