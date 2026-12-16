using WinSlim.Core.Models;
using WinSlim.Core.Services;
using WinSlim.Core.Services.Abstractions;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian mesin TweakEngine menggunakan in-memory fakes (Scan, Partial, NotApplicable, DryRun, Apply, Revert, PowerPlan)
public sealed class TweakEngineTests
{
    private sealed class FallbackPowerPlanRunner : IProcessRunner
    {
        public string ActiveScheme { get; private set; } = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public bool FailExactDuplicate { get; init; }
        public string GeneratedSchemeGuid { get; init; } = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        public string ActiveSchemeLabel { get; set; } = "High performance";
        public int DuplicateInvocations { get; private set; }
        private bool _targetRegistered;

        public Task<ProcessExecutionResult> RunAsync(
            string fileName,
            string arguments,
            TimeSpan? timeout = null,
            CancellationToken ct = default)
        {
            if (arguments.Contains("/GETACTIVESCHEME", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new ProcessExecutionResult(0, $"Power Scheme GUID: {ActiveScheme}  ({ActiveSchemeLabel})", string.Empty, false));
            }

            if (arguments.StartsWith("/SETACTIVE ", StringComparison.OrdinalIgnoreCase))
            {
                var requested = arguments["/SETACTIVE ".Length..].Trim();
                if ((_targetRegistered && (!FailExactDuplicate || string.Equals(requested, GeneratedSchemeGuid, StringComparison.OrdinalIgnoreCase)))
                    || string.Equals(requested, "381b4222-f694-41f0-9685-ff5bb260df2e", StringComparison.OrdinalIgnoreCase))
                {
                    ActiveScheme = requested;
                    return Task.FromResult(new ProcessExecutionResult(0, string.Empty, string.Empty, false));
                }

                return Task.FromResult(new ProcessExecutionResult(1, string.Empty, "Scheme not found", false));
            }

            if (arguments.StartsWith("/DUPLICATESCHEME ", StringComparison.OrdinalIgnoreCase))
            {
                DuplicateInvocations++;
                var parts = arguments["/DUPLICATESCHEME ".Length..].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2)
                {
                    if (FailExactDuplicate)
                    {
                        return Task.FromResult(new ProcessExecutionResult(1, string.Empty, "Duplicate exact failed", false));
                    }

                    _targetRegistered = true;
                    return Task.FromResult(new ProcessExecutionResult(0, $"Power Scheme GUID: {parts[1]}", string.Empty, false));
                }

                _targetRegistered = true;
                return Task.FromResult(new ProcessExecutionResult(0, $"Power Scheme GUID: {GeneratedSchemeGuid}  ({ActiveSchemeLabel})", string.Empty, false));
            }

            return Task.FromResult(new ProcessExecutionResult(0, string.Empty, string.Empty, false));
        }
    }

    private sealed class ThrowingServiceAccessor : IServiceAccessor
    {
        public ServiceStateSnapshot GetServiceState(string serviceName) =>
            new(true, ServiceStartupMode.Automatic, true, "Running", serviceName);

        public void SetStartupMode(string serviceName, ServiceStartupMode startupMode) =>
            throw new InvalidOperationException("Access denied.");

        public void StopService(string serviceName, TimeSpan timeout) { }
        public void StartService(string serviceName, TimeSpan timeout) { }
    }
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

    [Fact]
    public async Task NetworkThrottlingIndex_ShouldRoundTripUnsignedDWordAndLegacySignedSnapshot()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        reg.Seed(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", RegistryDataKind.DWord, "10");

        var engine = new TweakEngine(reg, new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), new FakeProcessRunner(), storage, log);
        var netTweak = TweakCatalog.GetById("net-disable-throttling-index")!;

        var applyRes = await engine.ApplyTweaksAsync([netTweak], createAutoBackup: true);
        Assert.True(applyRes.Succeeded);
        Assert.Equal("4294967295", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex").Value);
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(netTweak)).Status);

        var snap = storage.LoadSnapshot(applyRes.BackupSnapshotId!)!;
        var restoreRes = await engine.RestoreSnapshotAsync(snap);
        Assert.True(restoreRes.Succeeded);
        Assert.Equal("10", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex").Value);

        // Pastikan snapshot lama yang tersimpan sebagai signed "-1" juga pulih tanpa OverflowException
        var legacySnap = new BackupSnapshot
        {
            Id = "legacy-signed",
            RegistryEntries =
            [
                new RegistrySnapshotEntry
                {
                    Hive = RegistryRootHive.LocalMachine,
                    SubKeyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile",
                    ValueName = "NetworkThrottlingIndex",
                    Existed = true,
                    ValueKind = RegistryDataKind.DWord,
                    OriginalValue = "-1"
                }
            ]
        };
        var legacyRestore = await engine.RestoreSnapshotAsync(legacySnap);
        Assert.True(legacyRestore.Succeeded);
        Assert.Equal("4294967295", reg.ReadValue(RegistryRootHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex").Value);
    }

    [Fact]
    public async Task ClassicContextMenu_RevertAndSnapshotRestore_ShouldDeleteSubKeyTree()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var engine = new TweakEngine(reg, new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), new FakeProcessRunner(), storage, log);

        var ctxTweak = TweakCatalog.GetById("ui-classic-context-menu")!;
        const string inprocPath = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32";

        var applyRes = await engine.ApplyTweaksAsync([ctxTweak], createAutoBackup: true);
        Assert.True(applyRes.Succeeded);
        Assert.True(reg.Contains(RegistryRootHive.CurrentUser, inprocPath, ""));

        var revertRes = await engine.RevertTweaksAsync([ctxTweak]);
        Assert.True(revertRes.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.CurrentUser, inprocPath, ""));

        // Ulangi apply lalu pulihkan lewat snapshot
        await engine.ApplyTweaksAsync([ctxTweak], createAutoBackup: false);
        Assert.True(reg.Contains(RegistryRootHive.CurrentUser, inprocPath, ""));
        var snap = storage.LoadSnapshot(applyRes.BackupSnapshotId!)!;
        var restoreRes = await engine.RestoreSnapshotAsync(snap);
        Assert.True(restoreRes.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.CurrentUser, inprocPath, ""));
    }

    [Fact]
    public async Task ScanTweak_ShouldReportNotApplicableWhenAllTargetsMissing_AndNotInflatePartial()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();

        var engine = new TweakEngine(new InMemoryRegistryAccessor(), svc, tasks, new FakeProcessRunner(), storage, log);

        // Semua service/task tidak ada -> NotApplicable
        var svcTweak = TweakCatalog.GetById("svc-disable-diagtrack")!;
        var taskTweak = TweakCatalog.GetById("task-disable-telemetry-compat")!;
        Assert.Equal(TweakStatus.NotApplicable, (await engine.ScanTweakAsync(svcTweak)).Status);
        Assert.Equal(TweakStatus.NotApplicable, (await engine.ScanTweakAsync(taskTweak)).Status);

        // Satu ada dalam kondisi Default, satu lagi tidak terpasang -> tetap Default (bukan Partial/Applied)
        svc.Seed("DiagTrack", ServiceStartupMode.Automatic, isRunning: true);
        var scanOne = await engine.ScanTweakAsync(svcTweak);
        Assert.Equal(TweakStatus.Default, scanOne.Status);
    }

    [Theory]
    [InlineData(false, "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")]
    [InlineData(true, "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")]
    public async Task PowerPlanActivation_ShouldFallbackToDuplicateSchemeWhenSetActiveFails(bool failExactDuplicate, string expectedActive)
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var runner = new FallbackPowerPlanRunner { FailExactDuplicate = failExactDuplicate };
        var engine = new TweakEngine(new InMemoryRegistryAccessor(), new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), runner, storage, log);

        var powerTweak = TweakCatalog.GetById("perf-high-performance-plan")!;
        runner.ActiveSchemeLabel = "Kinerja tinggi"; // Pastikan tetap akurat pada OS Windows non-Inggris
        var res = await engine.ApplyTweaksAsync([powerTweak], createAutoBackup: false);

        Assert.True(res.Succeeded);
        Assert.Equal(expectedActive, runner.ActiveScheme);
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(powerTweak)).Status);

        var dryRunAfterApply = await engine.BuildDryRunPreviewAsync([powerTweak]);
        Assert.Equal(0, dryRunAfterApply.PendingChangesCount);

        if (failExactDuplicate)
        {
            var dupCountAfterFirstApply = runner.DuplicateInvocations;
            // Instance baru harus memuat alias GUID dari settings.json dan menggunakan ulang tanpa menduplikasi lagi
            var reloadedEngine = new TweakEngine(new InMemoryRegistryAccessor(), new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), runner, storage, log);
            Assert.Equal(TweakStatus.Applied, (await reloadedEngine.ScanTweakAsync(powerTweak)).Status);

            await reloadedEngine.RevertTweaksAsync([powerTweak]);
            Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", runner.ActiveScheme);

            var reapplyRes = await reloadedEngine.ApplyTweaksAsync([powerTweak], createAutoBackup: false);
            Assert.True(reapplyRes.Succeeded);
            Assert.Equal(expectedActive, runner.ActiveScheme);
            Assert.Equal(dupCountAfterFirstApply, runner.DuplicateInvocations);
        }
    }

    [Fact]
    public async Task DirectServiceAndTaskChanges_ShouldCaptureSnapshotsAndRestoreDeterministically()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();
        svc.Seed("DiagTrack", ServiceStartupMode.Automatic, isRunning: true);
        tasks.Seed(@"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", enabled: true);

        var engine = new TweakEngine(new InMemoryRegistryAccessor(), svc, tasks, new FakeProcessRunner(), storage, log);

        var svcSnapId = await engine.SetServiceStartupWithBackupAsync("DiagTrack", ServiceStartupMode.Disabled, stopIfDisabled: true, createAutoBackup: true);
        Assert.NotNull(svcSnapId);
        Assert.Equal(ServiceStartupMode.Disabled, svc.GetServiceState("DiagTrack").StartupMode);
        Assert.False(svc.GetServiceState("DiagTrack").IsRunning);

        var taskPath = @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator";
        var taskSnapId = await engine.SetScheduledTaskEnabledWithBackupAsync(taskPath, "CEIP Consolidator", enabled: false, createAutoBackup: true);
        Assert.NotNull(taskSnapId);
        Assert.False((await tasks.GetTaskStateAsync(taskPath)).IsEnabled);

        var restoreSvc = await engine.RestoreSnapshotAsync(storage.LoadSnapshot(svcSnapId!)!);
        Assert.True(restoreSvc.Succeeded);
        Assert.Equal(ServiceStartupMode.Automatic, svc.GetServiceState("DiagTrack").StartupMode);
        Assert.True(svc.GetServiceState("DiagTrack").IsRunning);

        var restoreTask = await engine.RestoreSnapshotAsync(storage.LoadSnapshot(taskSnapId!)!);
        Assert.True(restoreTask.Succeeded);
        Assert.True((await tasks.GetTaskStateAsync(taskPath)).IsEnabled);
    }

    [Fact]
    public async Task ApplyTweaksAsync_ShouldNotSetRequiresRebootOnFailure_AndShouldPropagateCancellation()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var engine = new TweakEngine(
            new InMemoryRegistryAccessor(),
            new ThrowingServiceAccessor(),
            new InMemoryScheduledTaskAccessor(),
            new FakeProcessRunner(),
            storage,
            log);

        var rebootSvcTweak = new TweakDefinition
        {
            Id = "test-reboot-fail",
            Name = "Test Reboot Fail",
            Description = "Test",
            Category = TweakCategory.Services,
            Risk = RiskLevel.Safe,
            RequiresReboot = true,
            RequiresExplorerRestart = true,
            Operations = [TweakOperation.Service("DiagTrack", ServiceStartupMode.Disabled, ServiceStartupMode.Automatic)]
        };

        var failRes = await engine.ApplyTweaksAsync([rebootSvcTweak], createAutoBackup: false);
        Assert.False(failRes.Succeeded);
        Assert.False(failRes.RequiresReboot);
        Assert.False(failRes.RequiresExplorerRestart);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            engine.ApplyTweaksAsync([rebootSvcTweak], createAutoBackup: false, ct: cts.Token));
    }

    [Fact]
    public async Task MsiSafeMode_ApplyRevertAndSnapshotRestore_ShouldManageBothSafeBootSubKeysCleanly()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var engine = new TweakEngine(reg, new InMemoryServiceAccessor(), new InMemoryScheduledTaskAccessor(), new FakeProcessRunner(), storage, log);

        var msiTweak = TweakCatalog.GetById("sec-enable-msi-safe-mode")!;
        const string minimalKey = @"SYSTEM\CurrentControlSet\Control\SafeBoot\Minimal\MSIServer";
        const string networkKey = @"SYSTEM\CurrentControlSet\Control\SafeBoot\Network\MSIServer";

        var applyRes = await engine.ApplyTweaksAsync([msiTweak], createAutoBackup: true);
        Assert.True(applyRes.Succeeded);
        Assert.Equal("Service", reg.ReadValue(RegistryRootHive.LocalMachine, minimalKey, "").Value);
        Assert.Equal("Service", reg.ReadValue(RegistryRootHive.LocalMachine, networkKey, "").Value);
        Assert.Equal(TweakStatus.Applied, (await engine.ScanTweakAsync(msiTweak)).Status);

        var revertRes = await engine.RevertTweaksAsync([msiTweak]);
        Assert.True(revertRes.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, minimalKey, ""));
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, networkKey, ""));

        await engine.ApplyTweaksAsync([msiTweak], createAutoBackup: false);
        var snap = storage.LoadSnapshot(applyRes.BackupSnapshotId!)!;
        var restoreRes = await engine.RestoreSnapshotAsync(snap);
        Assert.True(restoreRes.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, minimalKey, ""));
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, networkKey, ""));
    }
}
