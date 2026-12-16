using WinSlim.Core.Models;

namespace WinSlim.Core.Services;

// Katalog tweak Windows 10/11 terverifikasi beserta 4 preset bawaan dan daftar inspeksi service/task
public static class TweakCatalog
{
    private static readonly TweakDefinition DefenderTuneTweak = new()
    {
        Id = "defender-tune-lightweight",
        Name = "Disable Defender Cloud Telemetry & Sample Submission",
        Description = "Disables Windows Defender SpyNet cloud reporting and automatic sample submission via Group Policy while keeping Real-Time Protection active.",
        Category = TweakCategory.PrivacyAndTelemetry,
        Risk = RiskLevel.Advanced,
        ImpactSummary = "Reduces Defender network uploads and background cloud lookups.",
        Tags = ["defender", "privacy", "telemetry", "advanced"],
        Operations =
        [
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Spynet", "SpynetReporting", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Spynet", "SubmitSamplesConsent", RegistryDataKind.DWord, "2", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Reporting", "DisableGenericRePorts", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Signature Updates", "DisableScheduledSignatureUpdateOnBattery", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
        ]
    };

    private static readonly TweakDefinition DefenderDisablePolicyTweak = new()
    {
        Id = "defender-disable-policy",
        Name = "Disable Windows Defender Real-Time & AntiSpyware Policy",
        Description = "Applies Defender disable policies and disables Defender maintenance scheduled tasks. Requires Tamper Protection to be turned OFF first in Windows Security.",
        Category = TweakCategory.PowerAndPerformance,
        Risk = RiskLevel.Advanced,
        RequiresReboot = true,
        ImpactSummary = "Eliminates MsMpEng.exe CPU/RAM & real-time I/O overhead. Only use if you manage security manually or use a third-party AV.",
        Tags = ["defender", "antivirus", "performance", "advanced"],
        Operations =
        [
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiVirus", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableRealtimeMonitoring", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableBehaviorMonitoring", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableOnAccessProtection", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
            TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableScanOnRealtimeEnable", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
            TweakOperation.ScheduledTask(@"\Microsoft\Windows\Windows Defender\Windows Defender Cache Maintenance", applyEnabled: false, defaultEnabled: true),
            TweakOperation.ScheduledTask(@"\Microsoft\Windows\Windows Defender\Windows Defender Cleanup", applyEnabled: false, defaultEnabled: true),
            TweakOperation.ScheduledTask(@"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan", applyEnabled: false, defaultEnabled: true),
            TweakOperation.ScheduledTask(@"\Microsoft\Windows\Windows Defender\Windows Defender Verification", applyEnabled: false, defaultEnabled: true)
        ]
    };

    private static readonly IReadOnlyList<TweakDefinition> AllTweaks = BuildTweaks();
    private static readonly IReadOnlyDictionary<string, TweakDefinition> TweakMap =
        AllTweaks.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyList<PresetProfile> BuiltInPresets = BuildPresets();

    public static IReadOnlyList<TweakDefinition> GetAll() => AllTweaks;

    public static TweakDefinition? GetById(string id) =>
        TweakMap.TryGetValue(id, out var tweak) ? tweak : null;

    public static TweakDefinition GetDefenderTuneTweak() => DefenderTuneTweak;

    public static TweakDefinition GetDefenderDisablePolicyTweak() => DefenderDisablePolicyTweak;

    public static IReadOnlyList<PresetProfile> GetBuiltInPresets() => BuiltInPresets;

    public static IReadOnlyList<ServiceControlItem> GetManagedServiceDefinitions() =>
    [
        new() { ServiceName = "DiagTrack", DisplayName = "Connected User Experiences and Telemetry", Category = "Telemetry", Description = "Collects and transmits Windows diagnostic and usage telemetry.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "dmwappushservice", DisplayName = "Device Management WAP Push", Category = "Telemetry", Description = "Routes WAP push telemetry and MDM messages.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "MapsBroker", DisplayName = "Downloaded Maps Manager", Category = "Background", Description = "Manages offline downloaded Windows Maps data.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "RetailDemo", DisplayName = "Retail Demo Service", Category = "Background", Description = "Controls device activity while in store retail demo mode.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "WerSvc", DisplayName = "Windows Error Reporting Service", Category = "Diagnostics", Description = "Sends crash dumps and error reports to Microsoft.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "RemoteRegistry", DisplayName = "Remote Registry", Category = "Security", Description = "Allows remote users to modify registry settings on this computer.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "Fax", DisplayName = "Fax Service", Category = "Legacy", Description = "Enables sending and receiving faxes via attached fax modems.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "SysMain", DisplayName = "SysMain (Superfetch)", Category = "Performance", Description = "Preloads frequently used apps into RAM; often unnecessary on fast NVMe SSDs.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { ServiceName = "WSearch", DisplayName = "Windows Search Indexer", Category = "Indexing", Description = "Provides content indexing and file property caching for Search.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { ServiceName = "XblAuthManager", DisplayName = "Xbox Live Auth Manager", Category = "Gaming", Description = "Provides authentication services for Xbox Live games.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { ServiceName = "XblGameSave", DisplayName = "Xbox Live Game Save", Category = "Gaming", Description = "Synchronizes save data for Xbox Live enabled games.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { ServiceName = "XboxNetApiSvc", DisplayName = "Xbox Live Networking Service", Category = "Gaming", Description = "Supports Xbox Live API networking.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { ServiceName = "Spooler", DisplayName = "Print Spooler", Category = "Hardware", Description = "Spools print jobs; disable only if no physical or PDF printer is used.", Risk = RiskLevel.Advanced, IsRecommendedDisable = false },
        new() { ServiceName = "TrkWks", DisplayName = "Distributed Link Tracking Client", Category = "Background", Description = "Maintains links between NTFS files across computers in a network.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "diagnosticshub.standardcollector.service", DisplayName = "Diagnostics Hub Standard Collector", Category = "Telemetry", Description = "Collects real-time ETW diagnostic tracing data when running.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "wercplsupport", DisplayName = "Problem Reports Control Panel Support", Category = "Diagnostics", Description = "Provides support for viewing and sending Windows problem reports.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "PcaSvc", DisplayName = "Program Compatibility Assistant", Category = "Diagnostics", Description = "Monitors programs for known compatibility issues and logs compatibility telemetry.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { ServiceName = "wisvc", DisplayName = "Windows Insider Service", Category = "Telemetry", Description = "Provides infrastructure support for the Windows Insider Program.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "Wecsvc", DisplayName = "Windows Event Collector", Category = "Diagnostics", Description = "Manages persistent subscriptions to events from remote sources.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { ServiceName = "WdiServiceHost", DisplayName = "Diagnostic Service Host", Category = "Diagnostics", Description = "Hosts Windows diagnostics that run in the Local Service context.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { ServiceName = "WdiSystemHost", DisplayName = "Diagnostic System Host", Category = "Diagnostics", Description = "Hosts Windows diagnostics that run in the Local System context.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false }
    ];

    public static IReadOnlyList<ScheduledTaskItem> GetManagedTaskDefinitions() =>
    [
        new() { TaskPath = @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", TaskName = "Microsoft Compatibility Appraiser", Category = "Telemetry", Description = "Collects program telemetry information for Windows upgrade readiness.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Application Experience\ProgramDataUpdater", TaskName = "ProgramDataUpdater", Category = "Telemetry", Description = "Collects program compatibility data if opted into CEIP.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Application Experience\PcaPatchDbTask", TaskName = "PCA Compatibility Patch DB", Category = "Telemetry", Description = "Updates the Program Compatibility Assistant database in the background.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", TaskName = "CEIP Consolidator", Category = "Telemetry", Description = "Collects and sends usage data for Customer Experience Improvement Program.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip", TaskName = "CEIP USB Collector", Category = "Telemetry", Description = "Collects USB bus usage statistics for Microsoft.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector", TaskName = "Disk Diagnostic Data Collector", Category = "Diagnostics", Description = "Reports general disk and system information to Microsoft.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Feedback\Siuf\DmClient", TaskName = "Feedback SIUF DmClient", Category = "Feedback", Description = "Triggers periodic Windows Feedback Hub prompts.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReporting", TaskName = "Windows Flighting Usage Data Reporting", Category = "Telemetry", Description = "Uploads Windows A/B feature rollout and flighting usage metrics.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Maps\MapsToastTask", TaskName = "Maps Toast Task", Category = "Background", Description = "Displays Windows Maps notifications.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Maps\MapsUpdateTask", TaskName = "Maps Update Task", Category = "Background", Description = "Checks for offline map updates in the background.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem", TaskName = "Power Efficiency Diagnostics", Category = "Diagnostics", Description = "Periodically analyzes system energy efficiency.", Risk = RiskLevel.Moderate, IsRecommendedDisable = false },
        new() { TaskPath = @"\Microsoft\Windows\Windows Error Reporting\QueueReporting", TaskName = "WER Queue Reporting", Category = "Diagnostics", Description = "Uploads queued Windows Error Reporting crash reports.", Risk = RiskLevel.Safe, IsRecommendedDisable = true }
    ];

    private static IReadOnlyList<TweakDefinition> BuildTweaks() =>
    [
        // ==================== 1. PRIVACY & TELEMETRY ====================
        new()
        {
            Id = "privacy-telemetry-min",
            Name = "Minimize Windows Diagnostic Telemetry",
            Description = "Sets AllowTelemetry policy to Security/Basic minimum and disables diagnostic tail experiences.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            RequiresReboot = true,
            ImpactSummary = "Reduces background telemetry uploads without breaking Windows Update.",
            Tags = ["telemetry", "privacy", "diagnostics"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "privacy-advertising-id",
            Name = "Disable Windows Advertising ID",
            Description = "Prevents apps from using your advertising ID for cross-app ad personalization.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Stops personalized ad tracking across UWP and Windows experiences.",
            Tags = ["ads", "privacy", "tracking"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-activity-history",
            Name = "Disable Activity History & Timeline Upload",
            Description = "Stops Windows from logging and uploading local app/document activity history to Microsoft.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Keeps local app usage history private on your machine.",
            Tags = ["privacy", "history", "cloud"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-feedback-prompts",
            Name = "Disable Windows Feedback Prompts",
            Description = "Sets SIUF feedback frequency to Never so Windows stops asking for ratings.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Eliminates periodic Microsoft Feedback Hub popups.",
            Tags = ["feedback", "privacy", "notifications"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-inking-typing",
            Name = "Disable Typing & Inking Data Collection",
            Description = "Turns off implicit ink/typing personalization telemetry and text harvesting.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Prevents keystroke pattern profiling for cloud dictionaries.",
            Tags = ["typing", "privacy", "telemetry"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", RegistryDataKind.DWord, "1", "0"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", RegistryDataKind.DWord, "1", "0"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Input\TIPC", "Enabled", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "privacy-app-launch-tracking",
            Name = "Disable Start Menu App Launch Tracking",
            Description = "Stops Windows from tracking which programs you launch to personalize Start suggestions.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Disables Start menu frequency tracking.",
            Tags = ["privacy", "start-menu"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "privacy-copilot-disable",
            Name = "Disable Windows Copilot Integration",
            Description = "Disables Windows Copilot via official policy and hides the Copilot taskbar entry.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Removes Copilot sidebar background triggers and taskbar button.",
            Tags = ["copilot", "ai", "privacy", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-recall-snapshots",
            Name = "Disable Windows Recall AI Snapshots",
            Description = "Prevents Windows AI Recall from capturing periodic screen snapshots via policy.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Blocks automated AI screen capture storage on supported builds.",
            Tags = ["recall", "ai", "privacy", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-location-tracking",
            Name = "Disable System-Wide Location Sensor Policy",
            Description = "Blocks apps and Windows telemetry from reading geolocation data via Group Policy.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Disables automatic timezone/weather geolocation lookups.",
            Tags = ["location", "privacy"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableLocation", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-experimentation",
            Name = "Disable Microsoft Experimentation & A/B Testing",
            Description = "Disables Windows feature experimentation policy and flighting usage data reporting.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Prevents Microsoft from enrolling your PC in background A/B tests.",
            Tags = ["privacy", "experimentation", "flighting"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\PolicyManager\default\System\AllowExperimentation", "value", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReporting", applyEnabled: false, defaultEnabled: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-oobe-nags",
            Name = "Disable 'Finish Setting Up Your Device' & OOBE Nags",
            Description = "Turns off post-update OOBE privacy override prompts and 'finish setting up' notifications.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Eliminates full-screen Microsoft account/cloud setup reminders after updates.",
            Tags = ["privacy", "oobe", "nags"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\OOBE", "DisablePrivacyExperience", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-speech-lang",
            Name = "Disable Online Speech & Language Fingerprinting",
            Description = "Turns off online cloud speech recognition and blocks websites from reading your Windows language list.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Reduces voice cloud uploads and browser accept-language fingerprinting.",
            Tags = ["privacy", "speech", "fingerprinting"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", RegistryDataKind.DWord, "1", "0")
            ]
        },
        new()
        {
            Id = "privacy-disable-settings-tips",
            Name = "Disable Windows Settings Online Tips",
            Description = "Disables online tip cards and contextual Microsoft suggestions inside the Settings app.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Keeps the Settings app faster and free of online promotional tips.",
            Tags = ["privacy", "settings", "tips"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\PolicyManager\default\Settings\AllowOnlineTips", "value", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "AllowOnlineTips", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-msrt-telemetry",
            Name = "Disable MSRT Infection Telemetry",
            Description = "Prevents Malicious Software Removal Tool (MSRT) from uploading infection and heartbeat reports.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Keeps local MSRT scans functional without Microsoft telemetry uploads.",
            Tags = ["privacy", "msrt", "telemetry"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\MRT", "DontReportInfectionInformation", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\RemovalTools\MpGears", "HeartbeatTrackingIndex", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-thirdparty-telemetry",
            Name = "Disable Office, NVIDIA & .NET CLI Telemetry",
            Description = "Opts out of telemetry across Microsoft Office, NVIDIA Control Panel, and .NET SDK CLI tools.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Stops common developer and productivity suite telemetry agents.",
            Tags = ["privacy", "office", "nvidia", "dotnet", "telemetry"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Policies\Microsoft\office\16.0\common", "sendcustomerdata", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Policies\Microsoft\office\16.0\common", "qmenable", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Policies\Microsoft\office\common\clienttelemetry", "sendtelemetry", RegistryDataKind.DWord, "3", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\NVIDIA Corporation\NVControlPanel2\Client", "OptInOrOutPreference", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Environment", "DOTNET_CLI_TELEMETRY_OPTOUT", RegistryDataKind.String, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-nearby-sharing",
            Name = "Disable Nearby Sharing & Shared Experiences",
            Description = "Disables Windows Connected Devices Platform (CDP) cross-device nearby sharing beacons.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Reduces Bluetooth/LAN device discovery broadcasts when Nearby Sharing isn't used.",
            Tags = ["privacy", "cdp", "sharing"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\CDP\SettingsPage", "BluetoothLastDisabledNearShare", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\CDP", "NearShareChannelUserAuthzPolicy", RegistryDataKind.DWord, "0", "2"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\CDP", "CdpSessionUserAuthzPolicy", RegistryDataKind.DWord, "1", "2")
            ]
        },
        new()
        {
            Id = "privacy-disable-wifi-sense",
            Name = "Disable Wi-Fi Sense & Hotspot Reporting",
            Description = "Disables Wi-Fi hotspot reporting telemetry and automatic connection to suggested open hotspots.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Prevents automatic Wi-Fi Sense background network telemetry.",
            Tags = ["privacy", "wifi", "telemetry"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\PolicyManager\default\WiFi\AllowWiFiHotSpotReporting", "value", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\PolicyManager\default\WiFi\AllowAutoConnectToWiFiSenseHotspots", "value", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\WcmSvc\wifinetworkmanager\config", "AutoConnectAllowedOEM", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-cloud-push-balloons",
            Name = "Disable Cloud Push Notifications & Feature Balloons",
            Description = "Stops cloud-driven WNS promotional push notifications and feature advertisement balloons.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Removes promotional cloud notifications and balloon nags.",
            Tags = ["privacy", "notifications", "ads"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CurrentVersion\PushNotifications", "NoCloudApplicationNotification", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "NoBalloonFeatureAdvertisements", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "privacy-disable-appcompat-telemetry",
            Name = "Disable AppCompat Telemetry & Program Inventory",
            Description = "Disables Application Compatibility Telemetry (AIT), inventory collector, and PCA while keeping compatibility shims intact.",
            Category = TweakCategory.PrivacyAndTelemetry,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Stops background app inventory scans without breaking older Win32 apps.",
            Tags = ["privacy", "telemetry", "appcompat"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableInventory", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisablePCA", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableUAR", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },

        // ==================== 2. UI & SHELL ====================
        new()
        {
            Id = "ui-bing-web-search",
            Name = "Disable Bing Web Search in Start Menu",
            Description = "Makes Start menu search strictly local by disabling Bing web results and SearchBox suggestions.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Faster local Start search with zero Bing web traffic.",
            Tags = ["search", "bing", "start-menu", "ui"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "ui-start-recommendations",
            Name = "Disable Start Menu Recommendations & Tips",
            Description = "Hides Microsoft tips, app promotions, and iris recommendations in Start Menu.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Cleaner Start Menu focused only on pinned and installed apps.",
            Tags = ["start-menu", "ads", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_AccountNotifications", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "ui-widgets-disable",
            Name = "Disable Windows Widgets & News Feed",
            Description = "Disables the Widgets board and News & Interests background WebView process.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Frees RAM used by Widgets / MSN feed background web processes.",
            Tags = ["widgets", "news", "ram", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "ui-taskbar-clutter",
            Name = "Hide Task View & Chat Buttons on Taskbar",
            Description = "Declutters the taskbar by hiding Task View and Chat/Teams icons.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Provides a cleaner, distraction-free taskbar layout.",
            Tags = ["taskbar", "ui"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarMn", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "ui-explorer-file-extensions",
            Name = "Show File Extensions & Open Explorer to This PC",
            Description = "Displays known file extensions for security clarity and launches Explorer directly to This PC.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Improves developer workflow and prevents spoofed file extension tricks.",
            Tags = ["explorer", "productivity", "security"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", RegistryDataKind.DWord, "1", "2")
            ]
        },
        new()
        {
            Id = "ui-classic-context-menu",
            Name = "Restore Classic Full Context Menu (Win11)",
            Description = "Restores the full Windows 10 right-click context menu immediately without clicking 'Show more options'.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "One-click access to 7-Zip, Git, and shell extensions in File Explorer.",
            Tags = ["context-menu", "win11", "explorer"],
            Operations =
            [
                TweakOperation.Registry(
                    RegistryRootHive.CurrentUser,
                    @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32",
                    "",
                    RegistryDataKind.String,
                    "",
                    deleteValueOnRevert: true,
                    deleteSubKeyTreeOnRevert: @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}")
            ]
        },
        new()
        {
            Id = "ui-end-task-taskbar",
            Name = "Enable 'End Task' on Taskbar Right-Click",
            Description = "Adds a direct End Task option when right-clicking applications on the Windows 11 taskbar.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Lets you force-close frozen apps without opening Task Manager.",
            Tags = ["taskbar", "developer", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", RegistryDataKind.DWord, "1", "0")
            ]
        },
        new()
        {
            Id = "ui-menu-delay-transparency",
            Name = "Reduce Shell Menu Delay & Disable Transparency",
            Description = "Lowers MenuShowDelay to 50ms and disables acrylic transparency for snappier desktop responsiveness.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Moderate,
            RequiresExplorerRestart = true,
            ImpactSummary = "Reduces DWM GPU overhead and speeds up menu transitions.",
            Tags = ["performance", "dwm", "ui"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Control Panel\Desktop", "MenuShowDelay", RegistryDataKind.String, "50", "400"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "ui-disable-auto-folder-discovery",
            Name = "Disable Automatic Folder Type Discovery",
            Description = "Forces File Explorer to use a generic fast folder template instead of scanning every file to guess folder types.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Significantly speeds up opening large media and Downloads folders.",
            Tags = ["explorer", "performance", "ui"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", RegistryDataKind.String, "NotSpecified", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "ui-enable-win11-sudo",
            Name = "Enable Native Windows 11 'sudo' (Inline Mode)",
            Description = "Enables Windows 11 24H2+ built-in sudo command in inline mode so elevated commands run in the current terminal.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Lets developers run 'sudo <cmd>' inline without spawning a separate UAC console window.",
            Tags = ["developer", "terminal", "sudo", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Sudo", "Enabled", RegistryDataKind.DWord, "3", "0")
            ]
        },
        new()
        {
            Id = "ui-disable-explorer-graph-recent",
            Name = "Disable Cloud Graph Recent Items in Explorer",
            Description = "Stops File Explorer Home from querying Microsoft Graph for cloud-based recent, favorite, and recommended files.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Makes File Explorer Home open instantaneously with strictly local items.",
            Tags = ["explorer", "onedrive", "privacy", "ui"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "DisableGraphRecentItems", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "ui-hide-desktop-spotlight",
            Name = "Hide Desktop Spotlight Icon (Win11 24H2+)",
            Description = "Hides the 'Learn about this picture' Windows Spotlight desktop icon.",
            Category = TweakCategory.UiAndShell,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Keeps the desktop free of the Spotlight info shortcut icon.",
            Tags = ["desktop", "spotlight", "ui", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}", RegistryDataKind.DWord, "1", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },

        // ==================== 3. SERVICES ====================
        new()
        {
            Id = "svc-disable-diagtrack",
            Name = "Disable Telemetry Service (DiagTrack)",
            Description = "Stops and disables Connected User Experiences and Telemetry (DiagTrack) & WAP Push service.",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Eliminates persistent background telemetry collector service.",
            Tags = ["services", "telemetry"],
            Operations =
            [
                TweakOperation.Service("DiagTrack", ServiceStartupMode.Disabled, ServiceStartupMode.Automatic),
                TweakOperation.Service("dmwappushservice", ServiceStartupMode.Disabled, ServiceStartupMode.Manual)
            ]
        },
        new()
        {
            Id = "svc-disable-maps-retail",
            Name = "Disable Offline Maps & Retail Demo Services",
            Description = "Disables MapsBroker and RetailDemo background services.",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Removes unused consumer demo and offline map background daemons.",
            Tags = ["services", "bloat"],
            Operations =
            [
                TweakOperation.Service("MapsBroker", ServiceStartupMode.Disabled, ServiceStartupMode.AutomaticDelayed),
                TweakOperation.Service("RetailDemo", ServiceStartupMode.Disabled, ServiceStartupMode.Manual)
            ]
        },
        new()
        {
            Id = "svc-disable-wer",
            Name = "Disable Windows Error Reporting Service",
            Description = "Sets WerSvc to Disabled and turns off automatic crash dump submission.",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Prevents background freeze/upload loops after application crashes.",
            Tags = ["services", "diagnostics"],
            Operations =
            [
                TweakOperation.Service("WerSvc", ServiceStartupMode.Disabled, ServiceStartupMode.Manual),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", RegistryDataKind.DWord, "1", "0")
            ]
        },
        new()
        {
            Id = "svc-disable-remote-registry",
            Name = "Disable Remote Registry & Legacy Fax Services",
            Description = "Hardens the system by disabling RemoteRegistry and legacy Fax services.",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Reduces attack surface and removes unused legacy services.",
            Tags = ["services", "security"],
            Operations =
            [
                TweakOperation.Service("RemoteRegistry", ServiceStartupMode.Disabled, ServiceStartupMode.Disabled),
                TweakOperation.Service("Fax", ServiceStartupMode.Disabled, ServiceStartupMode.Manual)
            ]
        },
        new()
        {
            Id = "svc-disable-sysmain",
            Name = "Disable SysMain (Superfetch)",
            Description = "Disables SysMain background disk/memory prefetcher (recommended mainly for fast SSD systems).",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Cuts background disk I/O spikes on NVMe/SATA SSD drives.",
            Tags = ["services", "ssd", "performance"],
            Operations =
            [
                TweakOperation.Service("SysMain", ServiceStartupMode.Disabled, ServiceStartupMode.Automatic)
            ]
        },
        new()
        {
            Id = "svc-disable-xbox",
            Name = "Set Xbox Live Services to Manual / Disabled",
            Description = "Disables Xbox Live Auth, Game Save, and Networking services when Xbox PC gaming is not used.",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Stops Xbox background services; revert if you use Xbox Game Pass.",
            Tags = ["services", "xbox"],
            Operations =
            [
                TweakOperation.Service("XblAuthManager", ServiceStartupMode.Disabled, ServiceStartupMode.Manual),
                TweakOperation.Service("XblGameSave", ServiceStartupMode.Disabled, ServiceStartupMode.Manual),
                TweakOperation.Service("XboxNetApiSvc", ServiceStartupMode.Disabled, ServiceStartupMode.Manual)
            ]
        },
        new()
        {
            Id = "svc-disable-wsearch",
            Name = "Disable Windows Search Indexer (WSearch)",
            Description = "Disables background file content indexing. Ideal if you use Everything or want zero disk indexing.",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Advanced,
            ImpactSummary = "Stops disk indexing CPU/IO; Start search and Outlook search will be slower.",
            Tags = ["services", "search", "disk", "advanced"],
            Operations =
            [
                TweakOperation.Service("WSearch", ServiceStartupMode.Disabled, ServiceStartupMode.AutomaticDelayed)
            ]
        },
        new()
        {
            Id = "svc-disable-diagnostics-tracking",
            Name = "Disable Diagnostic Hub, Problem Reports & Link Tracking",
            Description = "Disables TrkWks, diagnosticshub.standardcollector.service, and wercplsupport background services.",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Reduces unused background diagnostic collectors and NTFS link tracking.",
            Tags = ["services", "diagnostics", "telemetry"],
            Operations =
            [
                TweakOperation.Service("TrkWks", ServiceStartupMode.Disabled, ServiceStartupMode.Automatic),
                TweakOperation.Service("diagnosticshub.standardcollector.service", ServiceStartupMode.Disabled, ServiceStartupMode.Manual),
                TweakOperation.Service("wercplsupport", ServiceStartupMode.Disabled, ServiceStartupMode.Manual)
            ]
        },
        new()
        {
            Id = "svc-disable-insider-event-collector",
            Name = "Disable Windows Insider & Event Collector Services",
            Description = "Disables wisvc (Windows Insider Service) and Wecsvc (Windows Event Collector).",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Removes unused Insider flighting and remote event subscription services.",
            Tags = ["services", "telemetry", "insider"],
            Operations =
            [
                TweakOperation.Service("wisvc", ServiceStartupMode.Disabled, ServiceStartupMode.Manual),
                TweakOperation.Service("Wecsvc", ServiceStartupMode.Disabled, ServiceStartupMode.Manual)
            ]
        },

        // ==================== 4. SCHEDULED TASKS ====================
        new()
        {
            Id = "task-disable-telemetry-compat",
            Name = "Disable Compatibility Appraiser & ProgramDataUpdater",
            Description = "Disables Application Experience scheduled tasks known to spike CPU and disk usage at idle.",
            Category = TweakCategory.ScheduledTasks,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Eliminates Compattelrunner.exe periodic disk/CPU spikes.",
            Tags = ["tasks", "telemetry", "cpu"],
            Operations =
            [
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", applyEnabled: false, defaultEnabled: true),
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Application Experience\ProgramDataUpdater", applyEnabled: false, defaultEnabled: true)
            ]
        },
        new()
        {
            Id = "task-disable-ceip",
            Name = "Disable Customer Experience (CEIP) Tasks",
            Description = "Disables CEIP Consolidator and USB telemetry collector scheduled tasks.",
            Category = TweakCategory.ScheduledTasks,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Stops scheduled usage data consolidation jobs.",
            Tags = ["tasks", "ceip", "privacy"],
            Operations =
            [
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", applyEnabled: false, defaultEnabled: true),
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip", applyEnabled: false, defaultEnabled: true)
            ]
        },
        new()
        {
            Id = "task-disable-feedback-wer",
            Name = "Disable Feedback SIUF & Error Queue Tasks",
            Description = "Disables Feedback Hub reminder task and Windows Error Reporting queue upload task.",
            Category = TweakCategory.ScheduledTasks,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Stops scheduled feedback prompts and crash dump uploads.",
            Tags = ["tasks", "feedback", "diagnostics"],
            Operations =
            [
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Feedback\Siuf\DmClient", applyEnabled: false, defaultEnabled: true),
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Windows Error Reporting\QueueReporting", applyEnabled: false, defaultEnabled: true)
            ]
        },
        new()
        {
            Id = "task-disable-maps-diskdiag",
            Name = "Disable Maps Update & Disk Diagnostic Tasks",
            Description = "Disables Maps toast/update tasks and background Disk Diagnostic Data Collector.",
            Category = TweakCategory.ScheduledTasks,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Reduces background scheduled wake-ups.",
            Tags = ["tasks", "background"],
            Operations =
            [
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Maps\MapsToastTask", applyEnabled: false, defaultEnabled: true),
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Maps\MapsUpdateTask", applyEnabled: false, defaultEnabled: true),
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector", applyEnabled: false, defaultEnabled: true)
            ]
        },
        new()
        {
            Id = "task-disable-pca-flighting",
            Name = "Disable PCA Patch DB & Flighting Usage Tasks",
            Description = "Disables PcaPatchDbTask and Windows FeatureConfig UsageDataReporting scheduled tasks.",
            Category = TweakCategory.ScheduledTasks,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Stops scheduled compatibility DB updates and A/B rollout reporting.",
            Tags = ["tasks", "telemetry", "flighting"],
            Operations =
            [
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Application Experience\PcaPatchDbTask", applyEnabled: false, defaultEnabled: true),
                TweakOperation.ScheduledTask(@"\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReporting", applyEnabled: false, defaultEnabled: true)
            ]
        },

        // ==================== 5. POWER & PERFORMANCE ====================
        new()
        {
            Id = "perf-game-mode-on",
            Name = "Enable Windows Game Mode",
            Description = "Prioritizes foreground game processes and suppresses background notifications during gameplay.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Stabilizes frame pacing during full-screen gaming.",
            Tags = ["gaming", "performance"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\GameBar", "AllowAutoGameMode", RegistryDataKind.DWord, "1", "0"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", RegistryDataKind.DWord, "1", "0")
            ]
        },
        new()
        {
            Id = "perf-disable-gamedvr",
            Name = "Disable Xbox Game DVR Background Recording",
            Description = "Turns off background screen recording hooks in GameDVR that add frame-time latency.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            RequiresReboot = true,
            ImpactSummary = "Improves 1% low FPS and reduces GPU encoder overhead.",
            Tags = ["gaming", "fps", "latency"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-background-apps-off",
            Name = "Disable UWP Background Apps",
            Description = "Stops UWP Store apps from running silently in the background when closed.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Lowers idle RAM consumption and background wakeups.",
            Tags = ["ram", "battery", "uwp"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", RegistryDataKind.DWord, "1", "0"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", RegistryDataKind.DWord, "2", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-high-performance-plan",
            Name = "Activate High Performance Power Plan",
            Description = "Switches Windows active power scheme to High Performance (8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c).",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Eliminates aggressive CPU clock throttling; increases desktop power draw slightly.",
            Tags = ["power", "cpu", "gaming"],
            Operations =
            [
                TweakOperation.PowerPlan("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")
            ]
        },
        new()
        {
            Id = "perf-battery-best-performance",
            Name = "Power & Battery Mode: Best Performance",
            Description = "Switches Windows 10/11 Power Mode (Battery & Plugged In) from Windows Default to Best Performance overlay (synced with Personalize switcher).",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Maximizes CPU boost responsiveness on laptops/PCs; revert to follow Windows Default power mode.",
            Tags = ["power", "battery", "performance", "gaming"],
            Operations =
            [
                TweakOperation.PowerOverlay(Abstractions.PowerOverlayGuids.BestPerformanceString, Abstractions.PowerOverlayGuids.DefaultBalancedString)
            ]
        },
        new()
        {
            Id = "perf-multimedia-scheduling",
            Name = "Optimize Multimedia & Gaming Thread Scheduling",
            Description = "Sets SystemResponsiveness to 10 and prioritizes Games thread scheduling category and priority in MMCSS.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Reduces micro-stutters and input latency under heavy load.",
            Tags = ["gaming", "latency", "mmcss"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", RegistryDataKind.DWord, "10", "20"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Scheduling Category", RegistryDataKind.String, "High", "Medium"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Priority", RegistryDataKind.DWord, "6", "2")
            ]
        },
        new()
        {
            Id = "perf-disable-power-throttling",
            Name = "Disable Intel/AMD Windows Power Throttling",
            Description = "Turns off Windows Power Throttling policy for consistent CPU scheduling on desktop workstations.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Advanced,
            RequiresReboot = true,
            ImpactSummary = "Best for plugged-in desktops; not recommended for battery-first laptops.",
            Tags = ["power", "cpu", "advanced"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-enable-long-paths",
            Name = "Enable Win32 Long Paths (> 260 Characters)",
            Description = "Removes the legacy 260-character MAX_PATH restriction across NTFS and Win32 APIs.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            RequiresReboot = true,
            ImpactSummary = "Prevents deep node_modules, Git, and build path length errors.",
            Tags = ["developer", "filesystem", "paths"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", RegistryDataKind.DWord, "1", "0")
            ]
        },
        new()
        {
            Id = "perf-disable-startup-delay",
            Name = "Disable Startup App Launch Delay",
            Description = "Sets StartupDelayInMSec to 0 so desktop startup applications launch immediately after sign-in.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Speeds up desktop readiness right after Windows login.",
            Tags = ["startup", "boot", "performance"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-win32-priority-separation",
            Name = "Prioritize Foreground App Scheduling (Win32PrioritySeparation)",
            Description = "Sets Win32PrioritySeparation to 38 (0x26: short quantum, variable, high foreground boost) for responsive gaming & UI.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Improves foreground input responsiveness and frame consistency.",
            Tags = ["cpu", "scheduling", "gaming", "latency"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", RegistryDataKind.DWord, "38", "2")
            ]
        },
        new()
        {
            Id = "perf-disable-fth",
            Name = "Disable Fault Tolerant Heap (FTH)",
            Description = "Disables Windows Fault Tolerant Heap runtime memory mitigations that add overhead to apps/games after crashes.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Eliminates unexpected FTH memory/CPU slowdown on games and heavy apps.",
            Tags = ["memory", "fth", "gaming", "performance"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\FTH", "Enabled", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "perf-faster-shutdown",
            Name = "Reduce App & Service Shutdown Wait Timeouts",
            Description = "Lowers HungAppTimeout, WaitToKillAppTimeOut, and WaitToKillServiceTimeout to 2000ms for faster shutdown/reboot.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Cuts shutdown delays caused by slow-exiting background apps.",
            Tags = ["shutdown", "performance", "timeout"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Control Panel\Desktop", "HungAppTimeout", RegistryDataKind.String, "2000", "5000"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Control Panel\Desktop", "WaitToKillAppTimeOut", RegistryDataKind.String, "2000", "20000"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control", "WaitToKillServiceTimeout", RegistryDataKind.String, "2000", "5000")
            ]
        },
        new()
        {
            Id = "perf-disable-mouse-accel",
            Name = "Disable Mouse Acceleration (1:1 Raw Aim)",
            Description = "Turns off Enhance Pointer Precision (MouseSpeed/Threshold = 0) for consistent 1:1 cursor tracking.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Essential for FPS gaming muscle memory; changes desktop pointer curve immediately.",
            Tags = ["mouse", "gaming", "input"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Control Panel\Mouse", "MouseSpeed", RegistryDataKind.String, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold1", RegistryDataKind.String, "0", "6"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Control Panel\Mouse", "MouseThreshold2", RegistryDataKind.String, "0", "10")
            ]
        },
        new()
        {
            Id = "perf-disable-wu-auto-reboot",
            Name = "Disable Windows Update Auto-Reboot While Signed In",
            Description = "Keeps Windows Update enabled while preventing forced automatic restarts or wake-ups while a user is logged on.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Prevents losing unsaved work to overnight Windows Update reboots.",
            Tags = ["windows-update", "reboot", "stability"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "AUPowerManagement", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoRebootWithLoggedOnUsers", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-disable-rsop-logging",
            Name = "Disable RSoP Group Policy Background Logging",
            Description = "Turns off Resultant Set of Policy (RSoP) logging to reduce logon/boot disk I/O overhead.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            RequiresReboot = true,
            ImpactSummary = "Reduces background Group Policy database writes during startup.",
            Tags = ["boot", "io", "performance"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\System", "RSoPLogging", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-enable-linked-connections",
            Name = "Share Mapped Network Drives with Elevated Apps",
            Description = "Sets EnableLinkedConnections = 1 so mapped drives (Z:\\) remain visible in elevated Admin terminals and tools.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            RequiresReboot = true,
            ImpactSummary = "Fixes missing network drives when running scripts or installers as Administrator.",
            Tags = ["network", "uac", "productivity"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLinkedConnections", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-crash-control-minidump",
            Name = "Disable BSOD Auto-Reboot & Use 64KB Minidump",
            Description = "Keeps BSOD stop codes visible instead of rebooting immediately and limits crash dumps to 64KB minidumps.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Saves gigabytes of disk space on crashes and lets you read BSOD error codes.",
            Tags = ["stability", "crash", "storage"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\CrashControl", "AutoReboot", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", RegistryDataKind.DWord, "3", "7")
            ]
        },
        new()
        {
            Id = "perf-utc-hardware-clock",
            Name = "Use UTC Hardware Clock (Linux Dual-Boot Fix)",
            Description = "Configures Windows to treat the motherboard RTC clock as UTC (RealTimeIsUniversal = 1) to match Linux/macOS.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Prevents Windows/Linux clock drift on dual-boot machines.",
            Tags = ["dual-boot", "clock", "linux"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\TimeZoneInformation", "RealTimeIsUniversal", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "perf-enable-developer-mode",
            Name = "Enable Windows Developer Mode (Symlinks & Sideloading)",
            Description = "Turns on Windows Developer Mode so Git, pnpm, Cargo, Python venvs, and Visual Studio can create symlinks and sideload apps without elevation.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Allows unprivileged NTFS symlinks and local MSIX/UWP debugging in Visual Studio.",
            Tags = ["developer", "symlinks", "git", "wsl"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock", "AllowDevelopmentWithoutDevLicense", RegistryDataKind.DWord, "1", "0"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock", "AllowAllTrustedApps", RegistryDataKind.DWord, "1", "0")
            ]
        },
        new()
        {
            Id = "perf-powershell-remotesigned",
            Name = "Allow Local PowerShell Scripts (RemoteSigned)",
            Description = "Sets CurrentUser PowerShell ExecutionPolicy to RemoteSigned so local dev scripts (npm, pnpm, venv, build tools) execute cleanly while keeping signature checks for downloaded scripts.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Fixes 'running scripts is disabled on this system' errors for CLI dev tools.",
            Tags = ["developer", "powershell", "cli", "scripts"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell", "ExecutionPolicy", RegistryDataKind.String, "RemoteSigned", deleteValueOnRevert: true)
            ]
        },

        // ==================== 6. NETWORK & ADS ====================
        new()
        {
            Id = "net-disable-content-delivery",
            Name = "Block Silent App Installs & Lockscreen Ads",
            Description = "Disables ContentDeliveryManager silent app auto-installs, OEM suggestions, and spotlight ads.",
            Category = TweakCategory.NetworkAndAds,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Stops Windows from silently reinstalling sponsored apps like Candy Crush or TikTok.",
            Tags = ["ads", "bloat", "cdm"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338388Enabled", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", RegistryDataKind.DWord, "0", "1"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "net-disable-explorer-ads",
            Name = "Disable File Explorer Sync Provider Ads",
            Description = "Hides OneDrive upgrade banners and promotional notifications inside File Explorer.",
            Category = TweakCategory.NetworkAndAds,
            Risk = RiskLevel.Safe,
            RequiresExplorerRestart = true,
            ImpactSummary = "Removes promotional banners from File Explorer.",
            Tags = ["ads", "explorer", "onedrive"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "net-disable-delivery-opt-p2p",
            Name = "Disable Windows Update P2P Bandwidth Sharing",
            Description = "Restricts Delivery Optimization (DODownloadMode = 0) so your PC does not upload updates to external PCs.",
            Category = TweakCategory.NetworkAndAds,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Saves upload bandwidth while keeping normal Windows Update downloads intact.",
            Tags = ["network", "bandwidth", "p2p"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "net-disable-throttling-index",
            Name = "Remove Multimedia Network Throttling Index",
            Description = "Sets NetworkThrottlingIndex to 0xFFFFFFFF to prevent Windows from throttling network throughput during media playback.",
            Category = TweakCategory.NetworkAndAds,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Reduces network jitter during gaming, streaming, and high-throughput transfers.",
            Tags = ["network", "latency", "gaming"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", RegistryDataKind.DWord, "4294967295", "10")
            ]
        },
        new()
        {
            Id = "net-disable-llmnr",
            Name = "Disable LLMNR Multicast Name Resolution",
            Description = "Disables Link-Local Multicast Name Resolution via DNSClient policy to close local-network spoofing vectors.",
            Category = TweakCategory.NetworkAndAds,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Hardens local network name resolution and reduces multicast chatter.",
            Tags = ["network", "security", "llmnr"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient", "EnableMulticast", RegistryDataKind.DWord, "0", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "net-disable-smb-throttling",
            Name = "Disable SMB Bandwidth Throttling",
            Description = "Disables SMB client bandwidth throttling on high-latency or high-speed LAN/NAS file transfers.",
            Category = TweakCategory.NetworkAndAds,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Improves SMB/NAS file copy throughput on fast networks.",
            Tags = ["network", "smb", "throughput"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters", "DisableBandwidthThrottling", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },

        // ==================== 7. SECURITY & HARDENING ====================
        new()
        {
            Id = "sec-disable-remote-assistance",
            Name = "Disable Windows Remote Assistance",
            Description = "Disables unsolicited/solicited Remote Assistance connections (fAllowToGetHelp & fAllowFullControl = 0).",
            Category = TweakCategory.SecurityAndHardening,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Shrinks remote attack surface without affecting RDP.",
            Tags = ["security", "hardening", "remote"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowFullControl", RegistryDataKind.DWord, "0", deleteValueOnRevert: true),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", RegistryDataKind.DWord, "0", "1")
            ]
        },
        new()
        {
            Id = "sec-disable-wpbt",
            Name = "Disable Firmware WPBT Auto-Execution",
            Description = "Blocks Windows Platform Binary Table (WPBT) ACPI firmware payloads from auto-installing OEM utilities at boot.",
            Category = TweakCategory.SecurityAndHardening,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Prevents motherboard/laptop firmware from silently injecting bloatware.",
            Tags = ["security", "firmware", "wpbt", "bloat"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "sec-disable-bitlocker-auto-encrypt",
            Name = "Prevent Automatic BitLocker Device Encryption",
            Description = "Sets PreventDeviceEncryption = 1 so Windows 11 24H2+ does not silently enable BitLocker on clean setups or Microsoft Account sign-in.",
            Category = TweakCategory.SecurityAndHardening,
            Risk = RiskLevel.Moderate,
            ImpactSummary = "Avoids unrequested software disk encryption overhead; already-encrypted drives remain untouched.",
            Tags = ["security", "bitlocker", "ssd", "win11"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption", RegistryDataKind.DWord, "1", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "sec-disable-autoplay-autorun",
            Name = "Disable USB AutoPlay & AutoRun",
            Description = "Disables automatic media prompts and blocks autorun.inf execution across all drive types.",
            Category = TweakCategory.SecurityAndHardening,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Closes classic USB autorun vectors and stops annoying plug-in popups.",
            Tags = ["security", "usb", "autorun"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay", RegistryDataKind.DWord, "1", "0"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDriveTypeAutoRun", RegistryDataKind.DWord, "255", deleteValueOnRevert: true)
            ]
        },
        new()
        {
            Id = "sec-enable-msi-safe-mode",
            Name = "Enable Windows Installer (MSIServer) in Safe Mode",
            Description = "Registers MSIServer under SafeBoot Minimal and Network so .msi uninstallers and repairs work in Safe Mode.",
            Category = TweakCategory.SecurityAndHardening,
            Risk = RiskLevel.Safe,
            ImpactSummary = "Helpful troubleshooting safety net if broken drivers or apps need removal in Safe Mode.",
            Tags = ["security", "troubleshooting", "msi", "safe-mode"],
            Operations =
            [
                TweakOperation.Registry(
                    RegistryRootHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\SafeBoot\Minimal\MSIServer",
                    "",
                    RegistryDataKind.String,
                    "Service",
                    deleteValueOnRevert: true,
                    deleteSubKeyTreeOnRevert: @"SYSTEM\CurrentControlSet\Control\SafeBoot\Minimal\MSIServer"),
                TweakOperation.Registry(
                    RegistryRootHive.LocalMachine,
                    @"SYSTEM\CurrentControlSet\Control\SafeBoot\Network\MSIServer",
                    "",
                    RegistryDataKind.String,
                    "Service",
                    deleteValueOnRevert: true,
                    deleteSubKeyTreeOnRevert: @"SYSTEM\CurrentControlSet\Control\SafeBoot\Network\MSIServer")
            ]
        },

        // ==================== 7. WINDOWS DEFENDER LIGHTWEIGHT TUNING (ADVANCED ONLY) ====================
        // Catatan: Full Disable Defender dikelola eksklusif oleh WindowsDefenderService (GetDefenderDisablePolicyTweak)
        // agar selalu melewati pengecekan live Tamper Protection dan auto-backup deterministik.
        DefenderTuneTweak
    ];

    private static IReadOnlyList<PresetProfile> BuildPresets() =>
    [
        new()
        {
            Id = "preset-safe",
            Name = "Safe Recommended",
            Description = "Zero-breakage privacy, telemetry, ad-blocking, and UI declutter tweaks safe for every Windows 10/11 PC.",
            Risk = RiskLevel.Safe,
            IsBuiltIn = true,
            TweakIds =
            [
                "privacy-telemetry-min",
                "privacy-advertising-id",
                "privacy-activity-history",
                "privacy-feedback-prompts",
                "privacy-inking-typing",
                "privacy-app-launch-tracking",
                "privacy-copilot-disable",
                "privacy-recall-snapshots",
                "privacy-disable-experimentation",
                "privacy-disable-oobe-nags",
                "privacy-disable-speech-lang",
                "privacy-disable-settings-tips",
                "privacy-disable-msrt-telemetry",
                "privacy-disable-nearby-sharing",
                "privacy-disable-wifi-sense",
                "privacy-disable-cloud-push-balloons",
                "ui-bing-web-search",
                "ui-start-recommendations",
                "ui-widgets-disable",
                "ui-explorer-file-extensions",
                "ui-disable-auto-folder-discovery",
                "ui-disable-explorer-graph-recent",
                "ui-hide-desktop-spotlight",
                "svc-disable-diagtrack",
                "svc-disable-maps-retail",
                "svc-disable-wer",
                "svc-disable-remote-registry",
                "svc-disable-diagnostics-tracking",
                "svc-disable-insider-event-collector",
                "task-disable-telemetry-compat",
                "task-disable-ceip",
                "task-disable-feedback-wer",
                "task-disable-maps-diskdiag",
                "task-disable-pca-flighting",
                "perf-enable-long-paths",
                "perf-disable-startup-delay",
                "perf-disable-wu-auto-reboot",
                "perf-disable-rsop-logging",
                "perf-enable-linked-connections",
                "perf-crash-control-minidump",
                "net-disable-content-delivery",
                "net-disable-explorer-ads",
                "net-disable-delivery-opt-p2p",
                "net-disable-llmnr",
                "sec-disable-remote-assistance",
                "sec-disable-autoplay-autorun",
                "sec-enable-msi-safe-mode"
            ]
        },
        new()
        {
            Id = "preset-balanced",
            Name = "Balanced Slim",
            Description = "Includes all Safe Recommended tweaks plus classic context menu, FTH off, faster shutdown, SMB tuning, and SysMain tuning.",
            Risk = RiskLevel.Moderate,
            IsBuiltIn = true,
            TweakIds =
            [
                "privacy-telemetry-min",
                "privacy-advertising-id",
                "privacy-activity-history",
                "privacy-feedback-prompts",
                "privacy-inking-typing",
                "privacy-app-launch-tracking",
                "privacy-copilot-disable",
                "privacy-recall-snapshots",
                "privacy-disable-experimentation",
                "privacy-disable-oobe-nags",
                "privacy-disable-speech-lang",
                "privacy-disable-settings-tips",
                "privacy-disable-msrt-telemetry",
                "privacy-disable-nearby-sharing",
                "privacy-disable-wifi-sense",
                "privacy-disable-cloud-push-balloons",
                "privacy-disable-appcompat-telemetry",
                "ui-bing-web-search",
                "ui-start-recommendations",
                "ui-widgets-disable",
                "ui-taskbar-clutter",
                "ui-explorer-file-extensions",
                "ui-classic-context-menu",
                "ui-end-task-taskbar",
                "ui-disable-auto-folder-discovery",
                "ui-disable-explorer-graph-recent",
                "ui-hide-desktop-spotlight",
                "svc-disable-diagtrack",
                "svc-disable-maps-retail",
                "svc-disable-wer",
                "svc-disable-remote-registry",
                "svc-disable-sysmain",
                "svc-disable-diagnostics-tracking",
                "svc-disable-insider-event-collector",
                "task-disable-telemetry-compat",
                "task-disable-ceip",
                "task-disable-feedback-wer",
                "task-disable-maps-diskdiag",
                "task-disable-pca-flighting",
                "perf-disable-gamedvr",
                "perf-background-apps-off",
                "perf-enable-long-paths",
                "perf-disable-startup-delay",
                "perf-disable-fth",
                "perf-faster-shutdown",
                "perf-disable-wu-auto-reboot",
                "perf-disable-rsop-logging",
                "perf-enable-linked-connections",
                "perf-crash-control-minidump",
                "net-disable-content-delivery",
                "net-disable-explorer-ads",
                "net-disable-delivery-opt-p2p",
                "net-disable-throttling-index",
                "net-disable-llmnr",
                "net-disable-smb-throttling",
                "sec-disable-remote-assistance",
                "sec-disable-wpbt",
                "sec-disable-bitlocker-auto-encrypt",
                "sec-disable-autoplay-autorun",
                "sec-enable-msi-safe-mode"
            ]
        },
        new()
        {
            Id = "preset-gaming",
            Name = "Gaming / Low Latency",
            Description = "Focused on lower frame-time jitter, High Performance power plan, foreground priority, raw mouse input, FTH off, and zero telemetry spikes.",
            Risk = RiskLevel.Moderate,
            IsBuiltIn = true,
            TweakIds =
            [
                "privacy-telemetry-min",
                "privacy-advertising-id",
                "privacy-feedback-prompts",
                "privacy-copilot-disable",
                "privacy-disable-experimentation",
                "privacy-disable-oobe-nags",
                "privacy-disable-settings-tips",
                "privacy-disable-wifi-sense",
                "privacy-disable-cloud-push-balloons",
                "privacy-disable-appcompat-telemetry",
                "ui-bing-web-search",
                "ui-widgets-disable",
                "ui-menu-delay-transparency",
                "ui-disable-explorer-graph-recent",
                "ui-hide-desktop-spotlight",
                "svc-disable-diagtrack",
                "svc-disable-maps-retail",
                "svc-disable-wer",
                "svc-disable-sysmain",
                "svc-disable-diagnostics-tracking",
                "svc-disable-insider-event-collector",
                "task-disable-telemetry-compat",
                "task-disable-ceip",
                "task-disable-feedback-wer",
                "task-disable-pca-flighting",
                "perf-game-mode-on",
                "perf-disable-gamedvr",
                "perf-background-apps-off",
                "perf-high-performance-plan",
                "perf-battery-best-performance",
                "perf-multimedia-scheduling",
                "perf-enable-long-paths",
                "perf-disable-startup-delay",
                "perf-win32-priority-separation",
                "perf-disable-fth",
                "perf-disable-mouse-accel",
                "perf-disable-wu-auto-reboot",
                "perf-disable-rsop-logging",
                "perf-crash-control-minidump",
                "net-disable-content-delivery",
                "net-disable-delivery-opt-p2p",
                "net-disable-throttling-index",
                "net-disable-llmnr",
                "net-disable-smb-throttling",
                "sec-disable-remote-assistance",
                "sec-disable-bitlocker-auto-encrypt",
                "sec-disable-autoplay-autorun"
            ]
        },
        new()
        {
            Id = "preset-developer",
            Name = "Developer Workstation",
            Description = "Tailored for software developers: enables Developer Mode, Long Paths, native sudo, RemoteSigned scripts, and trims telemetry while keeping VS Profiler, WER dumps, Search, Task View, mDNS/LLMNR, UWP background tasks, and graceful DB/Docker shutdowns intact.",
            Risk = RiskLevel.Safe,
            IsBuiltIn = true,
            TweakIds =
            [
                "privacy-telemetry-min",
                "privacy-advertising-id",
                "privacy-activity-history",
                "privacy-feedback-prompts",
                "privacy-inking-typing",
                "privacy-app-launch-tracking",
                "privacy-copilot-disable",
                "privacy-recall-snapshots",
                "privacy-disable-experimentation",
                "privacy-disable-oobe-nags",
                "privacy-disable-speech-lang",
                "privacy-disable-settings-tips",
                "privacy-disable-msrt-telemetry",
                "privacy-disable-thirdparty-telemetry",
                "privacy-disable-nearby-sharing",
                "privacy-disable-wifi-sense",
                "privacy-disable-cloud-push-balloons",
                "ui-bing-web-search",
                "ui-start-recommendations",
                "ui-widgets-disable",
                "ui-explorer-file-extensions",
                "ui-classic-context-menu",
                "ui-end-task-taskbar",
                "ui-disable-auto-folder-discovery",
                "ui-enable-win11-sudo",
                "ui-disable-explorer-graph-recent",
                "ui-hide-desktop-spotlight",
                "svc-disable-diagtrack",
                "svc-disable-maps-retail",
                "svc-disable-remote-registry",
                "task-disable-telemetry-compat",
                "task-disable-ceip",
                "task-disable-maps-diskdiag",
                "task-disable-pca-flighting",
                "perf-disable-gamedvr",
                "perf-enable-long-paths",
                "perf-disable-startup-delay",
                "perf-disable-wu-auto-reboot",
                "perf-disable-rsop-logging",
                "perf-enable-linked-connections",
                "perf-enable-developer-mode",
                "perf-powershell-remotesigned",
                "net-disable-content-delivery",
                "net-disable-explorer-ads",
                "net-disable-delivery-opt-p2p",
                "sec-disable-remote-assistance",
                "sec-disable-autoplay-autorun",
                "sec-enable-msi-safe-mode"
            ]
        }
    ];
}
