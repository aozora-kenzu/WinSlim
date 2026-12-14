using CommunityToolkit.Mvvm.ComponentModel;
using WinSlim.Core.Models;

namespace WinSlim.App.ViewModels;

// Model baris Tweak dengan state seleksi & status hasil pemindaian live
public sealed partial class TweakRowViewModel : ObservableObject
{
    public TweakDefinition Definition { get; }

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private TweakStatus _status = TweakStatus.Unknown;

    [ObservableProperty]
    private string _statusDetail = "Not scanned";

    public string Id => Definition.Id;
    public string Name => Definition.Name;
    public string Description => Definition.Description;
    public string CategoryName => Definition.CategoryDisplayName;
    public TweakCategory Category => Definition.Category;
    public RiskLevel Risk => Definition.Risk;
    public string RiskLabel => Definition.Risk.ToString().ToUpperInvariant();
    public string ImpactSummary => Definition.ImpactSummary;
    public int OperationCount => Definition.Operations.Count;
    public bool RequiresReboot => Definition.RequiresReboot;
    public bool RequiresExplorerRestart => Definition.RequiresExplorerRestart;
    public string RebootHint => RequiresReboot
        ? "REBOOT"
        : RequiresExplorerRestart
            ? "EXPLORER"
            : "INSTANT";

    public TweakRowViewModel(TweakDefinition definition)
    {
        Definition = definition;
    }

    public void UpdateScan(TweakScanResult scan)
    {
        Status = scan.Status;
        StatusDetail = scan.StatusDetail;
    }
}

// Model baris paket UWP Appx
public sealed partial class AppxRowViewModel : ObservableObject
{
    public AppxPackageItem Package { get; }

    [ObservableProperty]
    private bool _isSelected;

    public string Name => Package.Name;
    public string DisplayName => Package.DisplayName;
    public string Category => Package.Category;
    public string Version => Package.Version;
    public bool IsProvisioned => Package.IsProvisioned;
    public bool IsProtected => Package.IsProtected;
    public bool CanSelect => !Package.IsProtected;
    public bool HasWingetId => !string.IsNullOrWhiteSpace(Package.WingetId);
    public string ProvisionedBadge => Package.IsProvisioned ? "PROVISIONED" : "USER";
    public AppxSafetyClassification Classification => Package.Classification;
    public string SafetyBadge => Package.Classification switch
    {
        AppxSafetyClassification.SafeToRemove => "SAFE",
        AppxSafetyClassification.Optional => "OPTIONAL",
        AppxSafetyClassification.Protected => "PROTECTED",
        _ => "OPTIONAL"
    };
    public string Subtitle => Package.IsProtected ? Package.ProtectionReason : Package.Name;

    public AppxRowViewModel(AppxPackageItem package)
    {
        Package = package;
    }
}

// Model baris live Windows Service
public sealed partial class ServiceRowViewModel : ObservableObject
{
    public ServiceControlItem Item { get; }

    [ObservableProperty]
    private string _currentStatus;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartupText))]
    private ServiceStartupMode _startupMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanModify))]
    private bool _isInstalled;

    public string ServiceName => Item.ServiceName;
    public string DisplayName => Item.DisplayName;
    public string Description => Item.Description;
    public string Category => Item.Category;
    public RiskLevel Risk => Item.Risk;
    public string RiskLabel => Item.Risk.ToString().ToUpperInvariant();
    public string StartupText => StartupMode.ToString();
    public bool CanModify => IsInstalled;

    public ServiceRowViewModel(ServiceControlItem item)
    {
        Item = item;
        _currentStatus = item.CurrentStatus;
        _startupMode = item.StartupMode;
        _isInstalled = item.IsInstalled;
    }
}

// Model baris live Scheduled Task
public sealed partial class TaskRowViewModel : ObservableObject
{
    public ScheduledTaskItem Item { get; }

    [ObservableProperty]
    private string _state;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBadge))]
    private bool _isEnabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBadge))]
    private bool _exists;

    public string TaskPath => Item.TaskPath;
    public string TaskName => Item.TaskName;
    public string Category => Item.Category;
    public string Description => Item.Description;
    public RiskLevel Risk => Item.Risk;
    public string RiskLabel => Item.Risk.ToString().ToUpperInvariant();
    public string StatusBadge => !Exists ? "NOT FOUND" : IsEnabled ? "ENABLED" : "DISABLED";

    public TaskRowViewModel(ScheduledTaskItem item)
    {
        Item = item;
        _state = item.State;
        _isEnabled = item.IsEnabled;
        _exists = item.Exists;
    }
}

// Model kartu Preset pada halaman Overview
public sealed class PresetCardViewModel
{
    public PresetProfile Profile { get; }
    public string Id => Profile.Id;
    public string Name => Profile.Name;
    public string Description => Profile.Description;
    public RiskLevel Risk => Profile.Risk;
    public string RiskLabel => Profile.Risk.ToString().ToUpperInvariant();
    public int TweakCount => Profile.TweakIds.Count;
    public string IconName => Profile.Id switch
    {
        "preset-safe" => "shield-check",
        "preset-balanced" => "sliders",
        "preset-gaming" => "bolt",
        "preset-developer" => "code",
        _ => "sparkles"
    };

    public PresetCardViewModel(PresetProfile profile)
    {
        Profile = profile;
    }
}

// Entri Toast in-app (pengganti MessageBox OS sesuai AGENTS.md)
public sealed class ToastNotificationItem
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public LogLevel Severity { get; init; } = LogLevel.Info;
}

// State modal konfirmasi custom
public sealed class ConfirmModalRequest
{
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string ConfirmLabel { get; init; } = "Confirm";
    public bool IsDanger { get; init; }
    public Func<Task>? OnConfirmAsync { get; init; }
}

// Model satu baris live toggle di halaman Personalize
public sealed partial class PersonalizeItemViewModel : ObservableObject
{
    private readonly Action<PersonalizeItemViewModel, bool> _onToggled;
    private bool _suppressCallback;

    public PersonalizeOptionDefinition Definition { get; }

    [ObservableProperty]
    private bool _isEnabled;

    public string Id => Definition.Id;
    public string Name => Definition.Name;
    public string Description => Definition.Description;
    public PersonalizeGroup Group => Definition.Group;
    public string ApplyHint => Definition.ApplyHint;
    public bool RequiresExplorerRestart => Definition.RequiresExplorerRestart;
    public bool RequiresReboot => Definition.RequiresReboot;

    public PersonalizeItemViewModel(
        PersonalizeOptionDefinition definition,
        Action<PersonalizeItemViewModel, bool> onToggled)
    {
        Definition = definition;
        _onToggled = onToggled;
    }

    public void SetStateSilently(bool enabled)
    {
        _suppressCallback = true;
        try
        {
            IsEnabled = enabled;
        }
        finally
        {
            _suppressCallback = false;
        }
    }

    partial void OnIsEnabledChanged(bool value)
    {
        if (!_suppressCallback)
        {
            _onToggled(this, value);
        }
    }
}
