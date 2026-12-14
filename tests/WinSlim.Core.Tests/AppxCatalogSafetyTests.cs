using System.Text;
using WinSlim.Core.Models;
using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;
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

    [Fact]
    public async Task RemovePackagesAsync_ShouldReportFailureOnNonZeroExit_AndEscapeApostrophes()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));
        var runner = new FailingAppxRunner();
        var service = new AppxManagerService(runner, log);

        var pkg = AppxManagerService.ClassifyPackage(
            "Vendor.O'App",
            "Vendor.O'App_1.0.0.0_x64__abc",
            "CN=Vendor",
            "1.0.0.0",
            isProvisioned: false);

        var results = await service.RemovePackagesAsync([pkg]);

        Assert.Single(results);
        Assert.False(results[0].Succeeded);
        Assert.Contains("Removal failed", results[0].Message);
        Assert.Contains("'Vendor.O''App'", runner.LastDecodedScript);
    }

    [Theory]
    [InlineData("Microsoft.Copilot")]
    [InlineData("MSTeams")]
    [InlineData("Microsoft.OutlookForWindows")]
    [InlineData("Microsoft.Windows.DevHome")]
    [InlineData("Microsoft.StartExperiencesApp")]
    [InlineData("Microsoft.WidgetsPlatformRuntime")]
    [InlineData("MicrosoftWindows.CrossDevice")]
    public void Modern24H2Bloatware_ShouldBeClassifiedAsSafeToRemove(string packageName)
    {
        var item = AppxManagerService.ClassifyPackage(
            packageName,
            $"{packageName}_1.0.0.0_x64__8wekyb3d8bbwe",
            "CN=Microsoft Corporation",
            "1.0.0.0",
            isProvisioned: true,
            packageFamilyName: $"{packageName}_8wekyb3d8bbwe");

        Assert.False(item.IsProtected);
        Assert.Equal(AppxSafetyClassification.SafeToRemove, item.Classification);
    }

    [Fact]
    public async Task RemovePackages_ShouldWriteDeprovisionedGuard_AndReinstallShouldClearIt()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));
        var reg = new InMemoryRegistryAccessor();
        var runner = new RecordingAppxRunner();
        var service = new AppxManagerService(runner, log, reg);

        const string familyName = "Microsoft.Copilot_8wekyb3d8bbwe";
        var pkg = AppxManagerService.ClassifyPackage(
            "Microsoft.Copilot",
            "Microsoft.Copilot_1.0.0.0_x64__8wekyb3d8bbwe",
            "CN=Microsoft Corporation",
            "1.0.0.0",
            isProvisioned: true,
            packageFamilyName: familyName);

        var removeRes = await service.RemovePackagesAsync([pkg], removeProvisioned: true);
        Assert.Single(removeRes);
        Assert.True(removeRes[0].Succeeded);
        Assert.Contains("AppxAllUserStore\\Deprovisioned", runner.LastDecodedScript);
        Assert.Contains(familyName, runner.LastDecodedScript);

        // Simulasikan key Deprovisioned tertulis di Registry, lalu pastikan ReinstallViaWingetAsync menghapusnya
        reg.Seed(RegistryRootHive.LocalMachine, $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Deprovisioned\{familyName}", "", RegistryDataKind.String, "");
        var reinstallRes = await service.ReinstallViaWingetAsync(pkg);
        Assert.True(reinstallRes.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Deprovisioned\{familyName}", ""));
    }

    [Fact]
    public async Task RemovePackagesAsync_ShouldCleanCliXmlErrorAndWingetShouldCleanAnsi()
    {
        using var temp = new TempDirectoryScope();
        var log = new LogService(new PortablePaths(temp.Path));

        const string cliXml =
            "#< CLIXML\r\n<Objs Version=\"1.1.0.1\" xmlns=\"http://schemas.microsoft.com/powershell/2004/04\">" +
            "<Obj S=\"progress\" RefId=\"0\"><MS><S N=\"Activity\">Removing</S></MS></Obj>" +
            "<S S=\"Error\">Remove-AppxPackage : Deployment failed with HRESULT: 0x80073CFA_x000D__x000A_</S></Objs>";

        var cliXmlService = new AppxManagerService(new FixedOutputRunner(1, string.Empty, cliXml), log);
        var pkg = AppxManagerService.ClassifyPackage(
            "Microsoft.BingNews",
            "Microsoft.BingNews_1.0.0.0_x64__8wekyb3d8bbwe",
            "CN=Microsoft",
            "1.0.0.0",
            isProvisioned: false);

        var remRes = await cliXmlService.RemovePackagesAsync([pkg]);
        Assert.Single(remRes);
        Assert.False(remRes[0].Succeeded);
        Assert.Equal("Remove-AppxPackage : Deployment failed with HRESULT: 0x80073CFA", remRes[0].Message);

        var wingetService = new AppxManagerService(
            new FixedOutputRunner(-1978335212, "\x1B[?25l  -\r  \\\rNo applicable installer found\x1B[0m", string.Empty),
            log);
        var wingetRes = await wingetService.ReinstallViaWingetAsync(pkg);
        Assert.False(wingetRes.Succeeded);
        Assert.Equal("No applicable installer found", wingetRes.Message);
    }

    private sealed class FixedOutputRunner(int exitCode, string stdout, string stderr) : IProcessRunner
    {
        public Task<ProcessExecutionResult> RunAsync(string fileName, string arguments, TimeSpan? timeout = null, CancellationToken ct = default)
            => Task.FromResult(new ProcessExecutionResult(exitCode, stdout, stderr, false));
    }

    private sealed class RecordingAppxRunner : IProcessRunner
    {
        public string LastDecodedScript { get; private set; } = string.Empty;

        public Task<ProcessExecutionResult> RunAsync(string fileName, string arguments, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            var idx = arguments.IndexOf("-EncodedCommand ", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var b64 = arguments[(idx + "-EncodedCommand ".Length)..].Trim();
                LastDecodedScript = Encoding.Unicode.GetString(Convert.FromBase64String(b64));
            }

            return Task.FromResult(new ProcessExecutionResult(0, string.Empty, string.Empty, false));
        }
    }

    private sealed class FailingAppxRunner : IProcessRunner
    {
        public string LastDecodedScript { get; private set; } = string.Empty;

        public Task<ProcessExecutionResult> RunAsync(string fileName, string arguments, TimeSpan? timeout = null, CancellationToken ct = default)
        {
            var idx = arguments.IndexOf("-EncodedCommand ", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                var b64 = arguments[(idx + "-EncodedCommand ".Length)..].Trim();
                LastDecodedScript = Encoding.Unicode.GetString(Convert.FromBase64String(b64));
            }

            return Task.FromResult(new ProcessExecutionResult(1, string.Empty, "Removal failed", false));
        }
    }
}
