using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Memastikan paket sistem kritis selalu terlindungi dan tidak dapat dihapus oleh batch action
public sealed class AppxCatalogSafetyTests
{
    [Theory]
    [InlineData("Microsoft.WindowsStore")]
    [InlineData("Microsoft.DesktopAppInstaller")]
    [InlineData("Microsoft.WindowsTerminal")]
    [InlineData("Microsoft.VCLibs.140.00.UWPDesktop")]
    [InlineData("Microsoft.UI.Xaml.2.8")]
    [InlineData("Microsoft.NET.Native.Runtime.2.2")]
    [InlineData("Microsoft.WindowsAppRuntime.1.5")]
    [InlineData("Microsoft.SecHealthUI")]
    [InlineData("Microsoft.StorePurchaseApp")]
    [InlineData("Microsoft.VP9VideoExtensions")]
    [InlineData("Microsoft.WebMediaExtensions")]
    public void CriticalSystemPackages_MustAlwaysBeProtected(string packageName)
    {
        Assert.True(AppxManagerService.IsProtectedPackage(packageName));

        var item = AppxManagerService.ClassifyPackage(
            packageName,
            $"{packageName}_1.0.0.0_x64__8wekyb3d8bbwe",
            "CN=Microsoft Corporation",
            "1.0.0.0",
            isProvisioned: true);

        Assert.True(item.IsProtected);
        Assert.Equal(AppxSafetyClassification.Protected, item.Classification);
    }

    [Fact]
    public async Task RemovePackagesAsync_MustBlockProtectedPackagesWithoutCallingPowerShell()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var log = new LogService(paths);
        var proc = new FakeProcessRunner();
        var service = new AppxManagerService(proc, log);

        var storePkg = AppxManagerService.ClassifyPackage(
            "Microsoft.WindowsStore",
            "Microsoft.WindowsStore_22401_x64__8wekyb3d8bbwe",
            "CN=Microsoft Corporation",
            "22401.0",
            isProvisioned: true);

        var results = await service.RemovePackagesAsync([storePkg]);

        Assert.Single(results);
        Assert.False(results[0].Succeeded);
        Assert.Contains("protected", results[0].Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(proc.Invocations);
    }

    [Fact]
    public void KnownBloatware_ShouldBeClassifiedAsSafeToRemove()
    {
        var item = AppxManagerService.ClassifyPackage(
            "Microsoft.BingNews",
            "Microsoft.BingNews_4.55_x64__8wekyb3d8bbwe",
            "CN=Microsoft Corporation",
            "4.55.0",
            isProvisioned: true);

        Assert.False(item.IsProtected);
        Assert.Equal(AppxSafetyClassification.SafeToRemove, item.Classification);
        Assert.Equal("Microsoft News", item.DisplayName);
        Assert.NotNull(item.WingetId);
    }
}
