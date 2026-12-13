using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian mesin TweakEngine menggunakan in-memory fakes (Scan, Partial, DryRun, Apply, Revert)
public sealed class TweakEngineTests
{
    [Fact]
    public async Task ScanApplyAndRevert_ShouldTransitionStatusDeterministically()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();
        var proc = new FakeProcessRunner();

        // Seed state awal Windows default
        reg.Seed(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", RegistryDataKind.DWord, "1");
        svc.Seed("DiagTrack", ServiceStartupMode.Automatic, isRunning: true);
        svc.Seed("dmwappushservice", ServiceStartupMode.Manual, isRunning: false);
        tasks.Seed(@"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser", enabled: true);
        tasks.Seed(@"\Microsoft\Windows\Application Experience\ProgramDataUpdater", enabled: true);

        var engine = new TweakEngine(reg, svc, tasks, proc, storage, log);

        var telemetryTweak = TweakCatalog.GetById("privacy-telemetry-min")!;
        var svcTweak = TweakCatalog.GetById("svc-disable-diagtrack")!;
        var taskTweak = TweakCatalog.GetById("task-disable-telemetry-compat")!;
        var powerTweak = TweakCatalog.GetById("perf-high-performance-plan")!;
        var batch = new[] { telemetryTweak, svcTweak, taskTweak, powerTweak };

        // 1. Sebelum apply: semua berstatus Default
        Assert.Equal(TweakStatus.Default, (await engine.ScanTweakAsync(telemetryTweak)).Status);
        Assert.Equal(TweakStatus.Default, (await engine.ScanTweakAsync(svcTweak)).Status);
        Assert.Equal(TweakStatus.Default, (await engine.ScanTweakAsync(taskTweak)).Status);
        Assert.Equal(TweakStatus.Default, (await engine.ScanTweakAsync(powerTweak)).Status);

        // 2. Dry-Run preview harus mendeteksi seluruh perubahan yang belum diterapkan
        var preview = await engine.BuildDryRunPreviewAsync(batch);
        Assert.True(preview.PendingChangesCount >= 6);

        // 3. Apply batch dengan auto-backup
        var applyResult = await engine.ApplyTweaksAsync(batch, createAutoBackup: true);
        Assert.True(applyResult.Succeeded);
        Assert.NotNull(applyResult.BackupSnapshotId);

        // Verifikasi state berubah menjadi Applied
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(telemetryTweak)).Status);
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(svcTweak)).Status);
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(taskTweak)).Status);
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(powerTweak)).Status);
        Assert.False(svc.GetServiceState("DiagTrack").IsRunning);
        Assert.Equal("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", proc.ActivePowerSchemeGuid);

        // 4. Revert batch harus menghapus value policy yang awalnya tidak ada dan memulihkan default
        var revertResult = await engine.RevertTweaksAsync(batch);
        Assert.True(revertResult.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry"));
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled").Value);
        Assert.Equal(ServiceStartupMode.Automatic, svc.GetServiceState("DiagTrack").StartupMode);
        Assert.True((await tasks.GetTaskStateAsync(@"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser")).IsEnabled);
        Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", proc.ActivePowerSchemeGuid);
    }

    [Fact]
    public async Task ScanTweak_ShouldDetectPartialStatus_WhenOnlySubsetOfOperationsMatch()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();
        var proc = new FakeProcessRunner();

        // Hanya 1 dari 2 operasi registry yang sudah sesuai
        reg.Seed(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", RegistryDataKind.DWord, "0");
        reg.Seed(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", RegistryDataKind.DWord, "1");

        var engine = new TweakEngine(reg, svc, tasks, proc, storage, log);
        var result = await engine.ScanTweakAsync(TweakCatalog.GetById("privacy-telemetry-min")!);

        Assert.Equal(TweakStatus.Partial, result.Status);
        Assert.Equal(1, result.MatchedOperations);
        Assert.Equal(2, result.TotalOperations);
    }
}
