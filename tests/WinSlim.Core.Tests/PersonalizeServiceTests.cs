using WinSlim.Core.Models;
using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian katalog dan live toggle PersonalizeService (Dark Theme, Classic Context Menu, Taskbar, Reset)
public sealed class PersonalizeServiceTests
{
    [Fact]
    public void Catalog_ShouldCoverAllFourPersonalizeGroupsWithUniqueIds()
    {
        var all = PersonalizeService.GetAllOptions();
        Assert.Equal(37, all.Count);
        Assert.Equal(all.Count, all.Select(o => o.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var group in Enum.GetValues<PersonalizeGroup>())
        {
            Assert.Contains(all, o => o.Group == group);
        }
    }

    [Fact]
    public void DarkThemeToggle_ShouldWriteAppsAndSystemKeysAndRevertCleanly()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));
        var reg = new InMemoryRegistryAccessor();
        var service = new PersonalizeService(reg, log);

        var darkTheme = PersonalizeService.GetById("pers-dark-theme")!;
        Assert.False(service.IsOptionEnabled(darkTheme));

        var enableRes = service.SetOptionEnabled(darkTheme, true);
        Assert.True(enableRes.Succeeded);
        Assert.True(service.IsOptionEnabled(darkTheme));
        Assert.Equal("0", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme").Value);
        Assert.Equal("0", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme").Value);

        var disableRes = service.SetOptionEnabled(darkTheme, false);
        Assert.True(disableRes.Succeeded);
        Assert.False(service.IsOptionEnabled(darkTheme));
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme").Value);
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme").Value);
    }

    [Fact]
    public void ClassicContextMenuToggle_ShouldCreateAndDeleteSubKeyTreeCleanly()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));
        var reg = new InMemoryRegistryAccessor();
        var service = new PersonalizeService(reg, log);

        var classicMenu = PersonalizeService.GetById("pers-classic-context-menu")!;
        Assert.False(service.IsOptionEnabled(classicMenu));

        var onRes = service.SetOptionEnabled(classicMenu, true);
        Assert.True(onRes.Succeeded);
        Assert.True(onRes.RequiresExplorerRestart);
        Assert.True(service.IsOptionEnabled(classicMenu));

        var offRes = service.SetOptionEnabled(classicMenu, false);
        Assert.True(offRes.Succeeded);
        Assert.False(service.IsOptionEnabled(classicMenu));
        Assert.False(reg.Contains(RegistryRootHive.CurrentUser, @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", ""));
    }

    [Fact]
    public void ResetAllToDefaults_ShouldDisableAllActivePersonalizeOptions()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));
        var reg = new InMemoryRegistryAccessor();
        var service = new PersonalizeService(reg, log);

        foreach (var opt in PersonalizeService.GetAllOptions())
        {
            Assert.True(service.SetOptionEnabled(opt, true).Succeeded);
        }

        Assert.All(service.ScanAll(), s => Assert.True(s.IsEnabled));

        var resetRes = service.ResetAllToDefaults();
        Assert.True(resetRes.Succeeded);
        Assert.All(service.ScanAll(), s => Assert.False(s.IsEnabled));
    }

    [Fact]
    public void SetOptionEnabledAndReset_WithAutoBackup_ShouldSaveDeterministicSnapshots()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var service = new PersonalizeService(reg, log, storage);

        var classicMenu = PersonalizeService.GetById("pers-classic-context-menu")!;
        var enableRes = service.SetOptionEnabled(classicMenu, true, createAutoBackup: true);
        Assert.True(enableRes.Succeeded);

        var snapshotsAfterEnable = storage.ListSnapshots();
        Assert.Single(snapshotsAfterEnable);
        Assert.NotEmpty(snapshotsAfterEnable[0].RegistryEntries);
        Assert.Equal(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", snapshotsAfterEnable[0].RegistryEntries[0].DeleteSubKeyTreeOnRestore);

        var resetRes = service.ResetAllToDefaults(createAutoBackup: true);
        Assert.True(resetRes.Succeeded);
        Assert.Equal(2, storage.ListSnapshots().Count);
    }

    [Fact]
    public async Task AdaptedAtlasPersonalizeOptions_ShouldToggleAndRevertCleanly()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));
        var reg = new InMemoryRegistryAccessor();
        var service = new PersonalizeService(reg, log);

        var gallery = PersonalizeService.GetById("pers-hide-explorer-gallery")!;
        Assert.True(service.SetOptionEnabled(gallery, true).Succeeded);
        Assert.Equal("0", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree").Value);
        Assert.True(service.SetOptionEnabled(gallery, false).Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.CurrentUser, @"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree"));

        var shortcutSuffix = PersonalizeService.GetById("pers-remove-shortcut-suffix")!;
        Assert.True(service.SetOptionEnabled(shortcutSuffix, true).Succeeded);
        Assert.Equal("%s.lnk", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\NamingTemplates", "ShortcutNameTemplate").Value);
        Assert.True(service.SetOptionEnabled(shortcutSuffix, false).Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\NamingTemplates", "ShortcutNameTemplate"));

        var recent = PersonalizeService.GetById("pers-hide-recent-items")!;
        Assert.True(service.SetOptionEnabled(recent, true).Succeeded);
        Assert.True(service.IsOptionEnabled(recent));
        Assert.True(service.SetOptionEnabled(recent, false).Succeeded);
        Assert.False(service.IsOptionEnabled(recent));
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowRecent").Value);

        var spotlight = PersonalizeService.GetById("pers-hide-desktop-spotlight")!;
        Assert.True(service.SetOptionEnabled(spotlight, true).Succeeded);
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}").Value);
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}").Value);

        var engine = new TweakEngine(reg, new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), new FakeProcessRunner(), new PortableStorageService(new PortablePaths(temp.Path)), log);
        var catalogSpotlight = TweakCatalog.GetById("ui-hide-desktop-spotlight")!;
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(catalogSpotlight)).Status);

        Assert.True(service.SetOptionEnabled(spotlight, false).Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}"));
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", "{2cc5ca98-6485-489a-920e-b3e88a6ccce3}"));
        Assert.Equal(TweakStatus.Default, (await engine.ScanTweakAsync(catalogSpotlight)).Status);

        var menuLimit = PersonalizeService.GetById("pers-raise-context-menu-limit")!;
        Assert.True(service.SetOptionEnabled(menuLimit, true).Succeeded);
        Assert.Equal("100", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer", "MultipleInvokePromptMinimum").Value);
        Assert.True(service.SetOptionEnabled(menuLimit, false).Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer", "MultipleInvokePromptMinimum"));

        var sudo = PersonalizeService.GetById("pers-enable-win11-sudo")!;
        Assert.True(service.SetOptionEnabled(sudo, true).Succeeded);
        Assert.Equal("3", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Sudo", "Enabled").Value);
        Assert.True(service.SetOptionEnabled(sudo, false).Succeeded);
        Assert.Equal("0", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Sudo", "Enabled").Value);
    }

    [Fact]
    public async Task BatteryPowerModeSwitcher_ShouldToggleDefaultAndBestPerformance_AndSyncWithGamingPreset()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));
        var reg = new InMemoryRegistryAccessor();
        var overlay = new InMemoryPowerOverlayAccessor();
        var storage = new PortableStorageService(new PortablePaths(temp.Path));
        var personalize = new PersonalizeService(reg, log, storage, overlay);
        var engine = new TweakEngine(reg, new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), new FakeProcessRunner(), storage, log, overlay);

        var powerModeOpt = PersonalizeService.GetById(PersonalizeService.BatteryPowerModeOptionId)!;
        var catalogTweak = TweakCatalog.GetById("perf-battery-best-performance")!;
        var gamingPreset = TweakCatalog.GetBuiltInPresets().First(p => p.Id == "preset-gaming");

        Assert.Contains("perf-battery-best-performance", gamingPreset.TweakIds, StringComparer.OrdinalIgnoreCase);
        Assert.False(personalize.IsOptionEnabled(powerModeOpt));

        // 1. Toggle di Personalize -> Best Performance
        Assert.True(personalize.SetOptionEnabled(powerModeOpt, true).Succeeded);
        Assert.True(personalize.IsOptionEnabled(powerModeOpt));
        Assert.Equal(PowerOverlayGuids.BestPerformance, overlay.ActiveOverlay);
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(catalogTweak)).Status);

        // 2. Toggle di Personalize -> Default (mengikuti Windows Default / Balanced)
        Assert.True(personalize.SetOptionEnabled(powerModeOpt, false).Succeeded);
        Assert.False(personalize.IsOptionEnabled(powerModeOpt));
        Assert.Equal(PowerOverlayGuids.DefaultBalanced, overlay.ActiveOverlay);
        Assert.Equal(TweakStatus.Default, (await engine.ScanTweakAsync(catalogTweak)).Status);

        // 3. Apply lewat Preset/TweakEngine -> Personalize otomatis ikut tersinkron
        var applyRes = await engine.ApplyTweaksAsync([catalogTweak], createAutoBackup: true);
        Assert.True(applyRes.Succeeded);
        Assert.True(personalize.IsOptionEnabled(powerModeOpt));
        Assert.Equal(PowerOverlayGuids.BestPerformance, overlay.ActiveOverlay);

        // 4. Restore snapshot -> PowerOverlay kembali ke Default tanpa menyentuh HKLM PowerSchemes
        var snap = storage.LoadSnapshot(applyRes.BackupSnapshotId!)!;
        var restoreRes = await engine.RestoreSnapshotAsync(snap);
        Assert.True(restoreRes.Succeeded);
        Assert.False(personalize.IsOptionEnabled(powerModeOpt));
        Assert.Equal(PowerOverlayGuids.DefaultBalanced, overlay.ActiveOverlay);

        // 5. Apply lalu Revert langsung lewat TweakEngine
        Assert.True((await engine.ApplyTweaksAsync([catalogTweak], createAutoBackup: false)).Succeeded);
        Assert.True(personalize.IsOptionEnabled(powerModeOpt));
        var revertRes = await engine.RevertTweaksAsync([catalogTweak]);
        Assert.True(revertRes.Succeeded);
        Assert.False(personalize.IsOptionEnabled(powerModeOpt));
        Assert.Equal(PowerOverlayGuids.DefaultBalanced, overlay.ActiveOverlay);
    }
}
