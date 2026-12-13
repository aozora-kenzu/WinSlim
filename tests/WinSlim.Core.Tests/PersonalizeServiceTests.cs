using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian katalog dan live toggle PersonalizeService (Dark Theme, Classic Context Menu, Taskbar, Reset)
public sealed class PersonalizeServiceTests
{
    [Fact]
    public void Catalog_ShouldCoverAllFourPersonalizeGroupsWithUniqueIds()
    {
        var all = PersonalizeService.GetAllOptions();
        Assert.Equal(21, all.Count);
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
}
