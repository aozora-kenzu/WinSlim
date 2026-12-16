using System.Text.Json.Serialization;

namespace WinSlim.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TweakCategory
{
    PrivacyAndTelemetry,
    UiAndShell,
    Services,
    ScheduledTasks,
    PowerAndPerformance,
    NetworkAndAds,
    SecurityAndHardening
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RiskLevel
{
    Safe,
    Moderate,
    Advanced
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TweakStatus
{
    Unknown,
    Default,
    Partial,
    Applied,
    NotApplicable
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TweakOperationKind
{
    Registry,
    Service,
    ScheduledTask,
    PowerPlan,
    PowerOverlay
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RegistryRootHive
{
    LocalMachine,
    CurrentUser
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RegistryDataKind
{
    DWord,
    QWord,
    String,
    ExpandString,
    Binary,
    MultiString
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ServiceStartupMode
{
    Unknown,
    Automatic,
    AutomaticDelayed,
    Manual,
    Disabled,
    NotInstalled
}

// Definisi satu operasi atomik di dalam sebuah TweakDefinition
public sealed class TweakOperation
{
    public TweakOperationKind Kind { get; init; }

    // Properti operasi Registry
    public RegistryRootHive Hive { get; init; } = RegistryRootHive.LocalMachine;
    public string SubKeyPath { get; init; } = string.Empty;
    public string ValueName { get; init; } = string.Empty;
    public RegistryDataKind ValueKind { get; init; } = RegistryDataKind.DWord;
    public string? ApplyValue { get; init; }
    public string? DefaultValue { get; init; }
    public bool DeleteValueOnRevert { get; init; }
    public string? DeleteSubKeyTreeOnRevert { get; init; }

    // Properti operasi Windows Service
    public string ServiceName { get; init; } = string.Empty;
    public ServiceStartupMode ApplyStartupMode { get; init; } = ServiceStartupMode.Disabled;
    public ServiceStartupMode DefaultStartupMode { get; init; } = ServiceStartupMode.Manual;
    public bool StopServiceOnApply { get; init; } = true;

    // Properti operasi Scheduled Task
    public string TaskPath { get; init; } = string.Empty;
    public bool ApplyTaskEnabled { get; init; } = false;
    public bool DefaultTaskEnabled { get; init; } = true;

    // Properti operasi Power Plan
    public string PowerSchemeGuid { get; init; } = string.Empty;
    public string DefaultPowerSchemeGuid { get; init; } = "381b4222-f694-41f0-9685-ff5bb260df2e"; // Balanced

    public string GetTargetLabel() => Kind switch
    {
        TweakOperationKind.Registry => $"{(Hive == RegistryRootHive.LocalMachine ? "HKLM" : "HKCU")}\\{SubKeyPath}\\{ValueName}",
        TweakOperationKind.Service => $"Service: {ServiceName}",
        TweakOperationKind.ScheduledTask => $"Task: {TaskPath}",
        TweakOperationKind.PowerPlan => $"PowerPlan: {PowerSchemeGuid}",
        TweakOperationKind.PowerOverlay => $"PowerOverlay: {PowerSchemeGuid}",
        _ => "Unknown"
    };

    public static TweakOperation Registry(
        RegistryRootHive hive,
        string subKeyPath,
        string valueName,
        RegistryDataKind kind,
        string applyValue,
        string? defaultValue = null,
        bool deleteValueOnRevert = false,
        string? deleteSubKeyTreeOnRevert = null) => new()
        {
            Kind = TweakOperationKind.Registry,
            Hive = hive,
            SubKeyPath = subKeyPath,
            ValueName = valueName,
            ValueKind = kind,
            ApplyValue = applyValue,
            DefaultValue = defaultValue,
            DeleteValueOnRevert = deleteValueOnRevert,
            DeleteSubKeyTreeOnRevert = deleteSubKeyTreeOnRevert
        };

    public static TweakOperation Service(
        string serviceName,
        ServiceStartupMode applyMode,
        ServiceStartupMode defaultMode,
        bool stopOnApply = true) => new()
        {
            Kind = TweakOperationKind.Service,
            ServiceName = serviceName,
            ApplyStartupMode = applyMode,
            DefaultStartupMode = defaultMode,
            StopServiceOnApply = stopOnApply
        };

    public static TweakOperation ScheduledTask(
        string taskPath,
        bool applyEnabled = false,
        bool defaultEnabled = true) => new()
        {
            Kind = TweakOperationKind.ScheduledTask,
            TaskPath = taskPath,
            ApplyTaskEnabled = applyEnabled,
            DefaultTaskEnabled = defaultEnabled
        };

    public static TweakOperation PowerPlan(
        string schemeGuid,
        string defaultSchemeGuid = "381b4222-f694-41f0-9685-ff5bb260df2e") => new()
        {
            Kind = TweakOperationKind.PowerPlan,
            PowerSchemeGuid = schemeGuid,
            DefaultPowerSchemeGuid = defaultSchemeGuid
        };

    public static TweakOperation PowerOverlay(
        string overlayGuid,
        string defaultOverlayGuid = "00000000-0000-0000-0000-000000000000") => new()
        {
            Kind = TweakOperationKind.PowerOverlay,
            PowerSchemeGuid = overlayGuid,
            DefaultPowerSchemeGuid = defaultOverlayGuid
        };
}
