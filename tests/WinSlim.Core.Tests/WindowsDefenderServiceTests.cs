using WinSlim.Core.Models;
using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian layanan WindowsDefenderService secara terisolasi menggunakan fake runner & in-memory registry/tasks
public sealed class WindowsDefenderServiceTests
{
    private sealed class DefenderFakeRunner : IProcessRunner
    {
        public string StatusJson { get; set; } =
            """{"Available":true,"RealTimeEnabled":true,"TamperProtected":false,"AntivirusEnabled":true,"MapsReporting":2,"ScanAvgCPULoadFactor":50,"ExclusionPaths":["C:\\Dev"],"ExclusionExtensions":[".pdb"],"ExclusionProcesses":["dotnet.exe"]}""";

        public List<string> DecodedScripts { get; } = [];

        public Task<ProcessExecutionResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan? timeout = null,
            CancellationToken ct = default)
        {
            if (arguments.Contains("-EncodedCommand ", StringComparison.OrdinalIgnoreCase))
            {
                var idx = arguments.IndexOf("-EncodedCommand ", StringComparison.OrdinalIgnoreCase) + "-EncodedCommand ".Length;
                var b64 = arguments[idx..].Trim();
                var decoded = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(b64));
                DecodedScripts.Add(decoded);

                if (decoded.Contains("Get-MpComputerStatus", StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(new ProcessExecutionResult(0, StatusJson, string.Empty, false));
                }
            }

            return Task.FromResult(new ProcessExecutionResult(0, string.Empty, string.Empty, false));
        }
    }

    [Fact]
    public async Task GetStatusAsync_ShouldParseLiveMetricsAndExclusions()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var svc = new InMemoryServiceAccessor();
        svc.Seed("WinDefend", ServiceStartupMode.Automatic, isRunning: true);
        var tasks = new InMemoryScheduledTaskAccessor();
        var runner = new DefenderFakeRunner();
        var engine = new TweakEngine(reg, svc, tasks, runner, storage, log);

        var defender = new WindowsDefenderService(runner, reg, svc, engine, log);
        var status = await defender.GetStatusAsync();

        Assert.True(status.IsAvailable);
        Assert.True(status.IsServiceRunning);
        Assert.True(status.RealTimeProtectionEnabled);
        Assert.False(status.TamperProtectionEnabled);
        Assert.Equal(50, status.ScanAvgCpuLoadFactor);
        Assert.Contains(@"C:\Dev", status.ExclusionPaths);
        Assert.Contains(".pdb", status.ExclusionExtensions);
        Assert.Contains("dotnet.exe", status.ExclusionProcesses);
    }

    [Fact]
    public async Task DisableDefenderFullAsync_ShouldBlockWhenTamperProtectionIsOn()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();
        var runner = new DefenderFakeRunner
        {
            StatusJson = """{"Available":true,"RealTimeEnabled":true,"TamperProtected":true,"AntivirusEnabled":true,"MapsReporting":2,"ScanAvgCPULoadFactor":50,"ExclusionPaths":[],"ExclusionExtensions":[],"ExclusionProcesses":[]}"""
        };
        var engine = new TweakEngine(reg, svc, tasks, runner, storage, log);
        var defender = new WindowsDefenderService(runner, reg, svc, engine, log);

        var result = await defender.DisableDefenderFullAsync();

        Assert.False(result.Succeeded);
        Assert.Contains("Tamper Protection", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware"));
    }

    [Fact]
    public async Task DisableAndEnableDefenderFullAsync_ShouldApplyAndRevertPoliciesAndTasks()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();
        tasks.Seed(@"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan", enabled: true);
        tasks.Seed(@"\Microsoft\Windows\Windows Defender\Windows Defender Cache Maintenance", enabled: true);

        var runner = new DefenderFakeRunner();
        var engine = new TweakEngine(reg, svc, tasks, runner, storage, log);
        var defender = new WindowsDefenderService(runner, reg, svc, engine, log);

        var disableRes = await defender.DisableDefenderFullAsync(createAutoBackup: true);
        Assert.True(disableRes.Succeeded);
        Assert.True(disableRes.RequiresReboot);
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware").Value);
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableRealtimeMonitoring").Value);
        Assert.False((await tasks.GetTaskStateAsync(@"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan")).IsEnabled);

        var enableRes = await defender.EnableDefenderFullAsync();
        Assert.True(enableRes.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware"));
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection", "DisableRealtimeMonitoring"));
        Assert.True((await tasks.GetTaskStateAsync(@"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan")).IsEnabled);
    }

    [Fact]
    public async Task SetScanCpuLimitAsync_ShouldClampValueBetween5And50()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var runner = new DefenderFakeRunner();
        var engine = new TweakEngine(new InMemoryRegistryAccessor(), new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), runner, storage, log);
        var defender = new WindowsDefenderService(runner, new InMemoryRegistryAccessor(), new InMemoryServiceAccessor(), engine, log);

        var res = await defender.SetScanCpuLimitAsync(2);
        Assert.True(res.Succeeded);
        Assert.Contains(runner.DecodedScripts, s => s.Contains("-ScanAvgCPULoadFactor 5", StringComparison.Ordinal));
    }
}
