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

// ViewModel pusat aplikasi WinSlim dengan arsitektur MVVM untuk seluruh tab, Live Logs, Toast, dan Modal custom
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
    private int _maxBackupRetention = 30;
    private int _maxLogRetentionDays = 14;
    private CancellationTokenSource? _silentRefreshCts;

    // ==================== NAVIGASI & STATE GLOBAL ====================
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveTabDisplayName))]
    private string _activeTab = "Overview";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SidebarWidth))]
    private bool _isSidebarCollapsed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanModifyDefenderPreferences))]
    private bool _isBusy;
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
        "Network & Ads",
        "Security & Hardening"
    ];
    public IReadOnlyList<string> RiskFilters { get; } = ["All Risks", "Safe", "Moderate", "Advanced"];
    public IReadOnlyList<string> StatusFilters { get; } = ["All Status", "Default", "Partial", "Applied", "NotApplicable"];

    // ==================== SETTINGS ====================
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DryRunBackupNotice))]
    private bool _autoBackupBeforeApply = true;

    [ObservableProperty] private bool _autoCreateRestorePoint;
    [ObservableProperty] private bool _allowAdvancedTweaks;
    [ObservableProperty] private bool _autoScanOnStartup = true;
    [ObservableProperty] private string _updateStatusText = $"Current version: v{AppMetadata.Version}";
    public string DataFolderPath => _storage.Paths.DataDirectory;

    // ==================== LOGS, TOASTS & MODALS ====================
    public ObservableCollection<LogEntry> LogEntries { get; } = [];
    public ObservableCollection<ToastNotificationItem> Toasts { get; } = [];

    [ObservableProperty] private bool _isDryRunModalOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DryRunBackupNotice))]
    private DryRunPreview? _activeDryRunPreview;

    [ObservableProperty] private bool _isConfirmModalOpen;
    [ObservableProperty] private ConfirmModalRequest? _activeConfirmModal;
    [ObservableProperty] private bool _isAboutModalOpen;

    public string DryRunBackupNotice => ActiveDryRunPreview?.IsRevert == true
        ? "Reverting selected tweaks to Windows default settings."
        : AutoBackupBeforeApply
            ? "Auto-backup snapshot will be saved in data/backups/ before modifying Windows."
            : "Auto-backup is disabled in Settings; changes will be applied without a pre-apply snapshot.";

    // Callback opsional untuk dialog file picker dari View (Export / Import Preset JSON)
    public Func<string, Task<string?>>? PickSaveJsonPathAsync { get; set; }
    public Func<Task<string?>>? PickOpenJsonPathAsync { get; set; }

    public string AppTitle => $"{AppMetadata.AppName} v{AppMetadata.Version}";
    public string AppVersion => AppMetadata.Version;
    public string DeveloperName => AppMetadata.Developer;
    public string OrganizationName => AppMetadata.Organization;
    public string DeveloperEmail => AppMetadata.Email;
    public string DeveloperEmailMailto => $"mailto:{AppMetadata.Email}";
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
            if (opt.Id.Equals(PersonalizeService.BatteryPowerModeOptionId, StringComparison.OrdinalIgnoreCase))
            {
                BatteryPowerModeItem = item;
                continue;
            }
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
        try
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

            if (ActiveTab == "Apps" && !HasScannedAppx)
            {
                await ScanAppxPackagesAsync();
            }
            else if (ActiveTab == "Defender" && !HasScannedDefender)
            {
                await ScanDefenderStatusAsync();
            }
            else if (ActiveTab == "ServicesTasks" && _allServiceRows.Count == 0)
            {
                await ScanServicesAndTasksAsync();
            }
        }
        catch (Exception ex)
        {
            _log.Error("App", $"Startup initialization failed: {ex.Message}");
            ShowToast("Initialization Warning", ex.Message, LogLevel.Warning);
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
            row.IsSelected = row.Risk == RiskLevel.Safe
                             && row.Status != TweakStatus.Applied
                             && row.Status != TweakStatus.NotApplicable;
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
        if (IsBusy) return;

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
        if (IsBusy) return;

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
                var rpRes = await Task.Run(() => _restorePointService.CreateRestorePointAsync(backupLabel));
                if (!rpRes.Succeeded)
                {
                    ShowToast("Restore Point Notice", rpRes.Message, LogLevel.Warning);
                }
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
                await Task.Run(async () =>
                {
                    var existing = Process.GetProcessesByName("explorer");
                    foreach (var p in existing)
                    {
                        using (p)
                        {
                            try
                            {
                                p.Kill();
                                p.WaitForExit(3000);
                            }
                            catch
                            {
                                // Abaikan proses explorer yang sudah keluar
                            }
                        }
                    }

                    // Beri waktu Windows shell untuk otomatis memulai ulang explorer.exe sebelum memulai manual
                    await Task.Delay(600);
                    var respawned = Process.GetProcessesByName("explorer");
                    var hasRunningExplorer = respawned.Length > 0;
                    foreach (var p in respawned)
                    {
                        p.Dispose();
                    }

                    if (!hasRunningExplorer)
                    {
                        using var started = Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
                    }
                });
                PendingExplorerRestartBanner = false;
                _log.Success("Shell", "Windows Explorer restarted.");
                ShowToast("Explorer Restarted", "Shell UI changes are now active.", LogLevel.Success);
            });
    }

    // ==================== SETTINGS, ABOUT & UPDATES ====================
    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            _storage.Paths.EnsureDirectories();
            using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_storage.Paths.DataDirectory}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _log.Error("App", $"Failed to open data folder: {ex.Message}");
            ShowToast("Open Folder Failed", ex.Message, LogLevel.Warning);
        }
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
            using var _ = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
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
            try
            {
                await callback();
            }
            catch (Exception ex)
            {
                _log.Error("Confirm", $"Confirmed action failed: {ex.Message}");
                ShowToast("Action Failed", ex.Message, LogLevel.Error);
            }
        }
    }

    public void ShowToast(string title, string message, LogLevel severity = LogLevel.Info)
    {
        var singleLine = LogService.NormalizeSingleLine(message);
        if (singleLine.Length > 280)
        {
            singleLine = singleLine[..277].TrimEnd() + "...";
        }

        Dispatcher.UIThread.Post(() =>
        {
            var toast = new ToastNotificationItem
            {
                Title = title,
                Message = singleLine,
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
    partial void OnAllowAdvancedTweaksChanged(bool value)
    {
        if (!value)
        {
            foreach (var row in _allTweakRows)
            {
                if (row.IsSelected && row.Risk == RiskLevel.Advanced)
                {
                    row.IsSelected = false;
                }
            }
            SelectedTweaksCount = _allTweakRows.Count(r => r.IsSelected);
        }
        SaveCurrentSettings();
    }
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
            AutoScanOnStartup = s.AutoScanOnStartup;
            IsLogsExpanded = s.ShowLogsPanelOnStartup;
            LogsPanelHeight = s.LogsPanelHeight is >= 100 and <= 900 ? s.LogsPanelHeight : 180;
            IsSidebarCollapsed = s.IsSidebarCollapsed;
            _maxBackupRetention = s.MaxBackupRetention > 0 ? s.MaxBackupRetention : 30;
            _maxLogRetentionDays = s.MaxLogRetentionDays > 0 ? s.MaxLogRetentionDays : 14;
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

        var settings = _storage.LoadSettings();
        settings.AutoBackupBeforeApply = AutoBackupBeforeApply;
        settings.AutoCreateRestorePoint = AutoCreateRestorePoint;
        settings.AllowAdvancedTweaks = AllowAdvancedTweaks;
        settings.AutoScanOnStartup = AutoScanOnStartup;
        settings.ShowLogsPanelOnStartup = IsLogsExpanded;
        settings.LogsPanelHeight = Math.Round(LogsPanelHeight);
        settings.IsSidebarCollapsed = IsSidebarCollapsed;
        settings.MaxBackupRetention = _maxBackupRetention;
        settings.MaxLogRetentionDays = _maxLogRetentionDays;
        settings.LastActiveTab = ActiveTab;
        _storage.SaveSettings(settings);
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
        _silentRefreshCts?.Cancel();
        _silentRefreshCts?.Dispose();
        _silentRefreshCts = null;
    }
}
