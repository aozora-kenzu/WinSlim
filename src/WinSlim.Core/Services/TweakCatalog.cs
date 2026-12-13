using WinSlim.Core.Models;

namespace WinSlim.Core.Services;

// Katalog tweak Windows 10/11 terverifikasi beserta 3 preset bawaan dan daftar inspeksi service/task
public static class TweakCatalog
{
    private static readonly IReadOnlyList<TweakDefinition> AllTweaks = BuildTweaks();
    private static readonly IReadOnlyDictionary<string, TweakDefinition> TweakMap =
        AllTweaks.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyList<PresetProfile> BuiltInPresets = BuildPresets();

    public static IReadOnlyList<TweakDefinition> GetAll() => AllTweaks;

    public static TweakDefinition? GetById(string id) =>
        TweakMap.TryGetValue(id, out var tweak) ? tweak : null;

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
        new() { ServiceName = "Spooler", DisplayName = "Print Spooler", Category = "Hardware", Description = "Spools print jobs; disable only if no physical or PDF printer is used.", Risk = RiskLevel.Advanced, IsRecommendedDisable = false }
    ];

    public static IReadOnlyList<ScheduledTaskItem> GetManagedTaskDefinitions() =>
    [
        new() { TaskPath = @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", TaskName = "Microsoft Compatibility Appraiser", Category = "Telemetry", Description = "Collects program telemetry information for Windows upgrade readiness.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Application Experience\ProgramDataUpdater", TaskName = "ProgramDataUpdater", Category = "Telemetry", Description = "Collects program compatibility data if opted into CEIP.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", TaskName = "CEIP Consolidator", Category = "Telemetry", Description = "Collects and sends usage data for Customer Experience Improvement Program.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip", TaskName = "CEIP USB Collector", Category = "Telemetry", Description = "Collects USB bus usage statistics for Microsoft.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector", TaskName = "Disk Diagnostic Data Collector", Category = "Diagnostics", Description = "Reports general disk and system information to Microsoft.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
        new() { TaskPath = @"\Microsoft\Windows\Feedback\Siuf\DmClient", TaskName = "Feedback SIUF DmClient", Category = "Feedback", Description = "Triggers periodic Windows Feedback Hub prompts.", Risk = RiskLevel.Safe, IsRecommendedDisable = true },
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
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", RegistryDataKind.String, "", deleteValueOnRevert: true)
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
            Id = "ui-disable-snap-suggestions",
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
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\GameBar", "AllowAutoGameMode", RegistryDataKind.DWord, "1", "1"),
                TweakOperation.Registry(RegistryRootHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", RegistryDataKind.DWord, "1", "1")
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
            Id = "perf-multimedia-scheduling",
            Name = "Optimize Multimedia & Gaming Thread Scheduling",
            Description = "Sets SystemResponsiveness to 10 and prioritizes Games GPU/CPU scheduling in MMCSS.",
            Category = TweakCategory.PowerAndPerformance,
            Risk = RiskLevel.Moderate,
            RequiresReboot = true,
            ImpactSummary = "Reduces micro-stutters and input latency under heavy load.",
            Tags = ["gaming", "latency", "mmcss"],
            Operations =
            [
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", RegistryDataKind.DWord, "10", "20"),
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "GPU Priority", RegistryDataKind.DWord, "8", "8"),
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

        // ==================== 7. WINDOWS DEFENDER (ADVANCED ONLY) ====================
        new()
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
                TweakOperation.Registry(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Spynet", "SubmitSamplesConsent", RegistryDataKind.DWord, "2", deleteValueOnRevert: true)
            ]
        },
        new()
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
        }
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
                "ui-bing-web-search",
                "ui-start-recommendations",
                "ui-widgets-disable",
                "ui-explorer-file-extensions",
                "svc-disable-diagtrack",
                "svc-disable-maps-retail",
                "svc-disable-wer",
                "svc-disable-remote-registry",
                "task-disable-telemetry-compat",
                "task-disable-ceip",
                "task-disable-feedback-wer",
                "task-disable-maps-diskdiag",
                "net-disable-content-delivery",
                "net-disable-explorer-ads",
                "net-disable-delivery-opt-p2p"
            ]
        },
        new()
        {
            Id = "preset-balanced",
            Name = "Balanced Slim",
            Description = "Includes all Safe Recommended tweaks plus classic context menu, UWP background app limits, and SSD-friendly SysMain tuning.",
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
                "ui-bing-web-search",
                "ui-start-recommendations",
                "ui-widgets-disable",
                "ui-taskbar-clutter",
                "ui-explorer-file-extensions",
                "ui-classic-context-menu",
                "ui-end-task-taskbar",
                "svc-disable-diagtrack",
                "svc-disable-maps-retail",
                "svc-disable-wer",
                "svc-disable-remote-registry",
                "svc-disable-sysmain",
                "task-disable-telemetry-compat",
                "task-disable-ceip",
                "task-disable-feedback-wer",
                "task-disable-maps-diskdiag",
                "perf-disable-gamedvr",
                "perf-background-apps-off",
                "net-disable-content-delivery",
                "net-disable-explorer-ads",
                "net-disable-delivery-opt-p2p",
                "net-disable-throttling-index"
            ]
        },
        new()
        {
            Id = "preset-gaming",
            Name = "Gaming / Low Latency",
            Description = "Focused on lower frame-time jitter, High Performance power plan, Game Mode ON, Game DVR OFF, and zero telemetry spikes.",
            Risk = RiskLevel.Moderate,
            IsBuiltIn = true,
            TweakIds =
            [
                "privacy-telemetry-min",
                "privacy-advertising-id",
                "privacy-feedback-prompts",
                "privacy-copilot-disable",
                "ui-bing-web-search",
                "ui-widgets-disable",
                "ui-disable-snap-suggestions",
                "svc-disable-diagtrack",
                "svc-disable-maps-retail",
                "svc-disable-wer",
                "svc-disable-sysmain",
                "task-disable-telemetry-compat",
                "task-disable-ceip",
                "task-disable-feedback-wer",
                "perf-game-mode-on",
                "perf-disable-gamedvr",
                "perf-background-apps-off",
                "perf-high-performance-plan",
                "perf-multimedia-scheduling",
                "net-disable-content-delivery",
                "net-disable-delivery-opt-p2p",
                "net-disable-throttling-index"
            ]
        }
    ];
}
