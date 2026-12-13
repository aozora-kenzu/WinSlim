using WinSlim.Core.Models;
using WinSlim.Core.Services.Abstractions;

namespace WinSlim.Core.Services;

// Layanan live toggle kustomisasi visual, Taskbar, File Explorer, dan Quality-of-Life Windows 10/11
public sealed class PersonalizeService
{
    private readonly IRegistryAccessor _registry;
    private readonly LogService _log;

    private static readonly IReadOnlyList<PersonalizeOptionDefinition> Catalog = BuildCatalog();
    private static readonly IReadOnlyDictionary<string, PersonalizeOptionDefinition> CatalogMap =
        Catalog.ToDictionary(o => o.Id, StringComparer.OrdinalIgnoreCase);

    public PersonalizeService(IRegistryAccessor registry, LogService log)
    {
        _registry = registry;
        _log = log;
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

    public PersonalizeChangeResult SetOptionEnabled(PersonalizeOptionDefinition option, bool enabled)
    {
        try
        {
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

    public PersonalizeChangeResult ResetAllToDefaults()
    {
        var errors = new List<string>();
        foreach (var option in Catalog)
        {
            var res = SetOptionEnabled(option, false);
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
        }
    ];
}
