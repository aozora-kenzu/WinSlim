using WinSlim.Core.Models;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Layanan live toggle kustomisasi visual, Taskbar, File Explorer, dan Quality-of-Life Windows 10/11
public sealed class PersonalizeService
{
    public const string BatteryPowerModeOptionId = "pers-battery-best-performance";

    private readonly IRegistryAccessor _registry;
    private readonly LogService _log;
    private readonly PortableStorageService? _storage;
    private readonly IPowerOverlayAccessor? _powerOverlay;

    private static readonly IReadOnlyList<PersonalizeOptionDefinition> Catalog = BuildCatalog();
    private static readonly IReadOnlyDictionary<string, PersonalizeOptionDefinition> CatalogMap =
        Catalog.ToDictionary(o => o.Id, StringComparer.OrdinalIgnoreCase);

    public PersonalizeService(
        IRegistryAccessor registry,
        LogService log,
        PortableStorageService? storage = null,
        IPowerOverlayAccessor? powerOverlay = null)
    {
        _registry = registry;
        _log = log;
        _storage = storage;
        _powerOverlay = powerOverlay;
    }

    public static IReadOnlyList<PersonalizeOptionDefinition> GetAllOptions() => Catalog;

    public static PersonalizeOptionDefinition? GetById(string id) =>
        CatalogMap.TryGetValue(id, out var opt) ? opt : null;

    public IReadOnlyList<PersonalizeOptionState> ScanAll()
    {
        var results = new List<PersonalizeOptionState>(Catalog.Count);
        foreach (var option in Catalog)
        {
            results.Add(new PersonalizeOptionState(option, IsOptionEnabled(option)));
        }

        return results;
    }

    public bool IsOptionEnabled(PersonalizeOptionDefinition option)
    {
        if (option.Id.Equals(BatteryPowerModeOptionId, StringComparison.OrdinalIgnoreCase) && _powerOverlay is not null)
        {
            return _powerOverlay.GetActiveOverlayScheme() == PowerOverlayGuids.BestPerformance;
        }

        foreach (var entry in option.Entries)
        {
            var current = _registry.ReadValue(entry.Hive, entry.SubKeyPath, entry.ValueName);
            if (!current.Existed || !string.Equals(current.Value, entry.EnabledValue, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return option.Entries.Count > 0;
    }

    public PersonalizeChangeResult SetOptionEnabled(
        PersonalizeOptionDefinition option,
        bool enabled,
        bool createAutoBackup = false)
    {
        try
        {
            if (createAutoBackup && _storage is not null)
            {
                CaptureAndSaveBackupSnapshot(
                    [option],
                    enabled,
                    $"Before Personalize {(enabled ? "Enable" : "Disable")}: {option.Name}",
                    $"Automatic snapshot captured before {(enabled ? "enabling" : "disabling")} '{option.Name}'.");
            }

            if (option.Id.Equals(BatteryPowerModeOptionId, StringComparison.OrdinalIgnoreCase) && _powerOverlay is not null)
            {
                _powerOverlay.SetActiveOverlayScheme(
                    enabled ? PowerOverlayGuids.BestPerformance : PowerOverlayGuids.DefaultBalanced);
                var modeLabel = enabled ? "Best Performance" : "Windows Default";
                _log.Success("Personalize", $"Switched Power & Battery Mode to {modeLabel}.");
                return new PersonalizeChangeResult(
                    true,
                    $"Power & Battery Mode set to {modeLabel}.",
                    option.RequiresExplorerRestart,
                    option.RequiresReboot);
            }

            foreach (var entry in option.Entries)
            {
                if (enabled)
                {
                    _registry.WriteValue(entry.Hive, entry.SubKeyPath, entry.ValueName, entry.ValueKind, entry.EnabledValue);
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(entry.DeleteSubKeyTreeWhenDisabled))
                    {
                        _registry.DeleteSubKeyTree(entry.Hive, entry.DeleteSubKeyTreeWhenDisabled);
                    }
                    else if (entry.DeleteValueWhenDisabled || entry.DisabledValue is null)
                    {
                        _registry.DeleteValue(entry.Hive, entry.SubKeyPath, entry.ValueName);
                    }
                    else
                    {
                        _registry.WriteValue(entry.Hive, entry.SubKeyPath, entry.ValueName, entry.ValueKind, entry.DisabledValue);
                    }
                }
            }

            var verb = enabled ? "Enabled" : "Disabled";
            _log.Success("Personalize", $"{verb}: {option.Name}");
            return new PersonalizeChangeResult(
                true,
                $"{verb} '{option.Name}'.",
                option.RequiresExplorerRestart,
                option.RequiresReboot);
        }
        catch (Exception ex)
        {
            _log.Error("Personalize", $"Failed to update '{option.Name}': {ex.Message}");
            return new PersonalizeChangeResult(false, ex.Message);
        }
    }

    public PersonalizeChangeResult ResetAllToDefaults(bool createAutoBackup = false)
    {
        if (createAutoBackup && _storage is not null)
        {
            try
            {
                CaptureAndSaveBackupSnapshot(
                    Catalog,
                    enabled: false,
                    "Before Reset Personalize Defaults",
                    $"Automatic snapshot captured before resetting {Catalog.Count} Personalize options to defaults.");
            }
            catch (Exception ex)
            {
                _log.Warning("Personalize", $"Unable to capture pre-reset backup snapshot: {ex.Message}");
            }
        }

        var errors = new List<string>();
        foreach (var option in Catalog)
        {
            var res = SetOptionEnabled(option, false, createAutoBackup: false);
            if (!res.Succeeded)
            {
                errors.Add($"{option.Name}: {res.Message}");
            }
        }

        if (errors.Count == 0)
        {
            _log.Success("Personalize", $"Reset all {Catalog.Count} Personalize options to Windows defaults.");
            return new PersonalizeChangeResult(
                true,
                $"Reset all {Catalog.Count} options to Windows defaults. Restart Explorer to apply immediately.",
                RequiresExplorerRestart: true,
                RequiresReboot: false);
        }

        return new PersonalizeChangeResult(
            false,
            $"Reset completed with {errors.Count} error(s). Check Live Logs.",
            RequiresExplorerRestart: true);
    }

    private void CaptureAndSaveBackupSnapshot(
        IReadOnlyList<PersonalizeOptionDefinition> options,
        bool enabled,
        string name,
        string description)
    {
        if (_storage is null)
        {
            return;
        }

        var snapshot = new BackupSnapshot
        {
            Id = $"snap-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}",
            Name = name,
            Description = description,
            CreatedAtUtc = DateTime.UtcNow,
            AppVersion = AppMetadata.Version,
            OsVersion = Environment.OSVersion.VersionString,
            TweakIds = options.Select(o => o.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        };

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var overlayCaptured = false;
        foreach (var opt in options)
        {
            if (opt.Id.Equals(BatteryPowerModeOptionId, StringComparison.OrdinalIgnoreCase) && _powerOverlay is not null)
            {
                if (!overlayCaptured)
                {
                    var currentOverlay = _powerOverlay.GetActiveOverlayScheme();
                    snapshot.PowerOverlayEntries.Add(new PowerOverlaySnapshotEntry
                    {
                        OriginalOverlayGuid = currentOverlay.ToString("D"),
                        PlannedOverlayGuid = enabled
                            ? PowerOverlayGuids.BestPerformanceString
                            : PowerOverlayGuids.DefaultBalancedString
                    });
                    overlayCaptured = true;
                }
                continue;
            }

            foreach (var entry in opt.Entries)
            {
                var key = $"{entry.Hive}|{entry.SubKeyPath}|{entry.ValueName}";
                if (!seen.Add(key))
                {
                    continue;
                }

                var current = _registry.ReadValue(entry.Hive, entry.SubKeyPath, entry.ValueName);
                snapshot.RegistryEntries.Add(new RegistrySnapshotEntry
                {
                    Hive = entry.Hive,
                    SubKeyPath = entry.SubKeyPath,
                    ValueName = entry.ValueName,
                    Existed = current.Existed,
                    ValueKind = current.Existed ? current.ValueKind : entry.ValueKind,
                    OriginalValue = current.Value,
                    PlannedNewValue = enabled
                        ? entry.EnabledValue
                        : (entry.DeleteValueWhenDisabled || !string.IsNullOrWhiteSpace(entry.DeleteSubKeyTreeWhenDisabled)
                            ? "<Delete>"
                            : entry.DisabledValue),
                    DeleteSubKeyTreeOnRestore = enabled ? entry.DeleteSubKeyTreeWhenDisabled : null
                });
            }
        }

        var settings = _storage.LoadSettings();
        _storage.SaveSnapshot(snapshot, settings.MaxBackupRetention);
        _log.Info("Backup", $"Saved Personalize snapshot '{snapshot.Id}' ({snapshot.TotalEntries} entries).");
    }

    private static IReadOnlyList<PersonalizeOptionDefinition> BuildCatalog() =>
    [
        // ==================== 1. THEME & VISUALS ====================
        new()
        {
            Id = "pers-dark-theme",
            Name = "Windows Dark Theme (Apps & System)",
            Description = "Switches both Windows shell (taskbar, Start) and installed apps to Dark Mode simultaneously.",
            Group = PersonalizeGroup.ThemeAndVisuals,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    ValueName = "AppsUseLightTheme",
                    EnabledValue = "0",
                    DisabledValue = "1"
                },
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    ValueName = "SystemUsesLightTheme",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-disable-transparency",
            Name = "Disable Transparency Effects",
            Description = "Turns off Acrylic and Mica DWM transparency to lower GPU usage and improve visual clarity.",
            Group = PersonalizeGroup.ThemeAndVisuals,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    ValueName = "EnableTransparency",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-snappy-animations",
            Name = "Snappy Menu & Window Animations",
            Description = "Lowers MenuShowDelay to 50ms and disables sluggish minimize/maximize window animations.",
            Group = PersonalizeGroup.ThemeAndVisuals,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Control Panel\Desktop",
                    ValueName = "MenuShowDelay",
                    ValueKind = RegistryDataKind.String,
                    EnabledValue = "50",
                    DisabledValue = "400"
                },
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Control Panel\Desktop\WindowMetrics",
                    ValueName = "MinAnimate",
                    ValueKind = RegistryDataKind.String,
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-disable-lockscreen-ads",
            Name = "Disable Lock Screen Spotlight Ads & Tips",
            Description = "Removes Windows Spotlight promotional facts, tips, and suggestions from the lock screen.",
            Group = PersonalizeGroup.ThemeAndVisuals,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    ValueName = "RotatingLockScreenOverlayEnabled",
                    EnabledValue = "0",
                    DisabledValue = "1"
                },
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    ValueName = "SubscribedContent-338387Enabled",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-best-wallpaper-quality",
            Name = "Disable Desktop Wallpaper JPEG Compression",
            Description = "Sets JPEGImportQuality to 100% so Windows stops compressing desktop wallpapers.",
            Group = PersonalizeGroup.ThemeAndVisuals,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Control Panel\Desktop",
                    ValueName = "JPEGImportQuality",
                    EnabledValue = "100",
                    DeleteValueWhenDisabled = true
                }
            ]
        },
        new()
        {
            Id = "pers-hide-desktop-spotlight",
            Name = "Hide Desktop Spotlight Icon (Win11 24H2+)",
            Description = "Hides the 'Learn about this picture' Windows Spotlight shortcut icon on the desktop.",
            Group = PersonalizeGroup.ThemeAndVisuals,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel",
                    ValueName = "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}",
                    EnabledValue = "1",
                    DeleteValueWhenDisabled = true
                },
                new()
                {
                    Hive = RegistryRootHive.LocalMachine,
                    SubKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel",
                    ValueName = "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}",
                    EnabledValue = "1",
                    DeleteValueWhenDisabled = true
                }
            ]
        },

        // ==================== 2. TASKBAR & START MENU ====================
        new()
        {
            Id = "pers-taskbar-left",
            Name = "Align Taskbar Icons to Left (Windows 11)",
            Description = "Moves Start and pinned taskbar icons to the classic Windows 10 left-aligned position.",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = false,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "TaskbarAl",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-hide-taskbar-search",
            Name = "Hide Taskbar Search Box",
            Description = "Hides the Search box/icon from the taskbar (you can still press Win and type to search).",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Search",
                    ValueName = "SearchboxTaskbarMode",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-hide-widgets",
            Name = "Hide Widgets & News Feed Icon",
            Description = "Removes the Widgets / MSN Weather feed button from the taskbar.",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "TaskbarDa",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-hide-task-view",
            Name = "Hide Task View Button",
            Description = "Removes the Task View virtual desktop button from the taskbar (Win+Tab still works).",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "ShowTaskViewButton",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-hide-chat",
            Name = "Hide Chat / Teams Taskbar Icon",
            Description = "Removes the Microsoft Teams / Chat shortcut icon from the taskbar.",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "TaskbarMn",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-clock-seconds",
            Name = "Show Seconds in Taskbar Clock",
            Description = "Displays live seconds (HH:mm:ss) in the system tray clock.",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "ShowSecondsInSystemClock",
                    EnabledValue = "1",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-end-task",
            Name = "Enable 'End Task' on Taskbar Right-Click",
            Description = "Adds a direct End Task action when right-clicking running apps on the Windows 11 taskbar.",
            Group = PersonalizeGroup.TaskbarAndStart,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings",
                    ValueName = "TaskbarEndTask",
                    EnabledValue = "1",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-hide-start-recs",
            Name = "Disable Start Menu Recommendations & Tips",
            Description = "Hides Microsoft tips, promotional app cards, and account nags inside the Start Menu.",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "Start_IrisRecommendations",
                    EnabledValue = "0",
                    DisabledValue = "1"
                },
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "Start_AccountNotifications",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-alt-tab-windows-only",
            Name = "Show Open Windows Only in Alt+Tab",
            Description = "Prevents individual Microsoft Edge browser tabs from cluttering the Alt+Tab task switcher.",
            Group = PersonalizeGroup.TaskbarAndStart,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "MultiTaskingAltTabFilter",
                    EnabledValue = "3",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-disable-desktop-peek",
            Name = "Disable Show Desktop Peek on Taskbar Edge",
            Description = "Prevents accidental desktop previews when hovering over the far-right corner of the taskbar.",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "DisablePreviewDesktop",
                    EnabledValue = "1",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-disable-taskbar-animations",
            Name = "Disable Taskbar Thumbnail & Preview Animations",
            Description = "Disables taskbar window animations so taskbar hover previews and transitions respond instantaneously.",
            Group = PersonalizeGroup.TaskbarAndStart,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "TaskbarAnimations",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },

        // ==================== 3. FILE EXPLORER & CONTEXT MENU ====================
        new()
        {
            Id = "pers-classic-context-menu",
            Name = "Classic Full Context Menu (Windows 11)",
            Description = "Restores the full classic Windows 10 right-click menu immediately without 'Show more options'.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32",
                    ValueName = "",
                    ValueKind = RegistryDataKind.String,
                    EnabledValue = "",
                    DeleteSubKeyTreeWhenDisabled = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}"
                }
            ]
        },
        new()
        {
            Id = "pers-show-extensions",
            Name = "Show File Extensions",
            Description = "Always displays known file extensions (.exe, .json, .cs, .ps1) in File Explorer.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "HideFileExt",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-show-hidden",
            Name = "Show Hidden Files & Folders",
            Description = "Reveals hidden files and dotfiles (.git, .env, AppData) inside File Explorer.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "Hidden",
                    EnabledValue = "1",
                    DisabledValue = "2"
                }
            ]
        },
        new()
        {
            Id = "pers-launch-this-pc",
            Name = "Open File Explorer to 'This PC'",
            Description = "Opens new File Explorer windows directly to This PC instead of Quick Access / Home.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "LaunchTo",
                    EnabledValue = "1",
                    DisabledValue = "2"
                }
            ]
        },
        new()
        {
            Id = "pers-compact-mode",
            Name = "File Explorer Compact Mode",
            Description = "Reduces vertical padding between rows in Windows 11 File Explorer for denser file lists.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "UseCompactMode",
                    EnabledValue = "1",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-hide-explorer-ads",
            Name = "Hide OneDrive Sync Ads in Explorer",
            Description = "Disables promotional OneDrive and cloud sync banners inside File Explorer.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "ShowSyncProviderNotifications",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-transfer-more-details",
            Name = "Always Show Detailed File Transfer Graph",
            Description = "Expands the File Explorer copy/move dialog by default to show transfer speed graphs and throughput.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\OperationStatusManager",
                    ValueName = "EnthusiastMode",
                    EnabledValue = "1",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-hide-explorer-gallery",
            Name = "Hide Gallery in File Explorer Sidebar (Win11)",
            Description = "Removes the Windows 11 Pictures Gallery item from File Explorer's navigation pane.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}",
                    ValueName = "System.IsPinnedToNameSpaceTree",
                    EnabledValue = "0",
                    DeleteSubKeyTreeWhenDisabled = @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}"
                }
            ]
        },
        new()
        {
            Id = "pers-remove-shortcut-suffix",
            Name = "Remove '- Shortcut' Suffix on New Shortcuts",
            Description = "Stops Windows from appending ' - Shortcut' to newly created desktop or folder shortcuts.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\NamingTemplates",
                    ValueName = "ShortcutNameTemplate",
                    ValueKind = RegistryDataKind.String,
                    EnabledValue = "%s.lnk",
                    DeleteValueWhenDisabled = true
                }
            ]
        },
        new()
        {
            Id = "pers-hide-recent-items",
            Name = "Hide Recent & Frequent Items in Quick Access",
            Description = "Hides recently opened files and frequently used folders from Explorer Home and Jump Lists.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer",
                    ValueName = "ShowFrequent",
                    EnabledValue = "0",
                    DisabledValue = "1"
                },
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer",
                    ValueName = "ShowRecent",
                    EnabledValue = "0",
                    DisabledValue = "1"
                },
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "Start_TrackDocs",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-disable-explorer-infotips",
            Name = "Disable Explorer Hover Pop-Up Tooltips",
            Description = "Hides floating pop-up file info tips when hovering over files and folders in File Explorer.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "ShowInfoTip",
                    EnabledValue = "0",
                    DisabledValue = "1"
                }
            ]
        },
        new()
        {
            Id = "pers-raise-context-menu-limit",
            Name = "Keep Context Menu Verbs When >15 Files Selected",
            Description = "Raises MultipleInvokePromptMinimum to 100 so Open/Edit/Print options stay visible for bulk file selections.",
            Group = PersonalizeGroup.ExplorerAndContextMenu,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer",
                    ValueName = "MultipleInvokePromptMinimum",
                    EnabledValue = "100",
                    DeleteValueWhenDisabled = true
                }
            ]
        },

        // ==================== 4. USABILITY & QUALITY-OF-LIFE ====================
        new()
        {
            Id = "pers-disable-sticky-keys",
            Name = "Disable Sticky Keys Popup (5x Shift)",
            Description = "Prevents the Sticky Keys prompt from interrupting games or typing when Shift is pressed 5 times.",
            Group = PersonalizeGroup.UsabilityAndQol,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Control Panel\Accessibility\StickyKeys",
                    ValueName = "Flags",
                    ValueKind = RegistryDataKind.String,
                    EnabledValue = "506",
                    DisabledValue = "510"
                }
            ]
        },
        new()
        {
            Id = "pers-verbose-boot",
            Name = "Verbose Boot & Shutdown Status",
            Description = "Displays detailed Windows service startup and shutdown status messages instead of a generic spinner.",
            Group = PersonalizeGroup.UsabilityAndQol,
            RequiresReboot = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.LocalMachine,
                    SubKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    ValueName = "VerboseStatus",
                    EnabledValue = "1",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-disable-bing-search",
            Name = "Disable Bing Web Search in Start Menu",
            Description = "Keeps Start Menu search fast and strictly local without Bing web results or search box suggestions.",
            Group = PersonalizeGroup.UsabilityAndQol,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Policies\Microsoft\Windows\Explorer",
                    ValueName = "DisableSearchBoxSuggestions",
                    EnabledValue = "1",
                    DeleteValueWhenDisabled = true
                },
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Search",
                    ValueName = "BingSearchEnabled",
                    EnabledValue = "0",
                    DeleteValueWhenDisabled = true
                }
            ]
        },
        new()
        {
            Id = "pers-disable-aero-shake",
            Name = "Disable Aero Shake Window Minimize",
            Description = "Stops dragging/shaking a window from minimizing all other open desktop windows.",
            Group = PersonalizeGroup.UsabilityAndQol,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    ValueName = "DisallowShaking",
                    EnabledValue = "1",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = "pers-no-call-volume-ducking",
            Name = "Do Not Lower System Volume During Calls",
            Description = "Sets Windows Communications audio preference to 'Do nothing' so Discord/Teams calls don't mute background audio.",
            Group = PersonalizeGroup.UsabilityAndQol,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Multimedia\Audio",
                    ValueName = "UserDuckingPreference",
                    EnabledValue = "3",
                    DisabledValue = "2"
                }
            ]
        },
        new()
        {
            Id = "pers-disable-low-disk-warning",
            Name = "Disable Low Disk Space Warning Notifications",
            Description = "Suppresses repeated Windows 'Low Disk Space' notification popups on nearly full volumes.",
            Group = PersonalizeGroup.UsabilityAndQol,
            RequiresExplorerRestart = true,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.CurrentUser,
                    SubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer",
                    ValueName = "NoLowDiskSpaceChecks",
                    EnabledValue = "1",
                    DeleteValueWhenDisabled = true
                }
            ]
        },
        new()
        {
            Id = "pers-enable-win11-sudo",
            Name = "Enable Native Windows 11 'sudo' (Inline)",
            Description = "Activates Windows 11 24H2+ built-in sudo in inline terminal mode (Enabled = 3).",
            Group = PersonalizeGroup.UsabilityAndQol,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.LocalMachine,
                    SubKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Sudo",
                    ValueName = "Enabled",
                    EnabledValue = "3",
                    DisabledValue = "0"
                }
            ]
        },
        new()
        {
            Id = BatteryPowerModeOptionId,
            Name = "Power & Battery Mode (Default <-> Best Performance)",
            Description = "Switches Windows Power Mode (Battery & Plugged In) between Windows Default (Balanced) and Best Performance.",
            Group = PersonalizeGroup.UsabilityAndQol,
            Entries =
            [
                new()
                {
                    Hive = RegistryRootHive.LocalMachine,
                    SubKeyPath = @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes",
                    ValueName = "ActiveOverlayDcPowerScheme",
                    ValueKind = RegistryDataKind.String,
                    EnabledValue = PowerOverlayGuids.BestPerformanceString,
                    DisabledValue = PowerOverlayGuids.DefaultBalancedString
                },
                new()
                {
                    Hive = RegistryRootHive.LocalMachine,
                    SubKeyPath = @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes",
                    ValueName = "ActiveOverlayAcPowerScheme",
                    ValueKind = RegistryDataKind.String,
                    EnabledValue = PowerOverlayGuids.BestPerformanceString,
                    DisabledValue = PowerOverlayGuids.DefaultBalancedString
                }
            ]
        }
    ];
}
