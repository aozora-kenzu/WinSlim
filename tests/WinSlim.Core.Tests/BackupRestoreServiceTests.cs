using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian deterministik snapshot backup, restore 1-klik, dan export/import profil JSON
public sealed class BackupRestoreServiceTests
{
    [Fact]
    public async Task SnapshotRestore_ShouldDeleteNewlyCreatedValuesAndRestoreOriginalValues()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();
        var proc = new FakeProcessRunner();

        // State awal: AllowTelemetry belum ada, TailoredExperiences = 1, DiagTrack = Automatic (Running)
        reg.Seed(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", RegistryDataKind.DWord, "1");
        svc.Seed("DiagTrack", ServiceStartupMode.Automatic, isRunning: true);
        svc.Seed("dmwappushservice", ServiceStartupMode.Manual, isRunning: false);

        var engine = new TweakEngine(reg, svc, tasks, proc, storage, log);
        var backupService = new BackupRestoreService(storage, engine, log);

        var targets = new[]
        {
            TweakCatalog.GetById("privacy-telemetry-min")!,
            TweakCatalog.GetById("svc-disable-diagtrack")!
        };

        var applyRes = await engine.ApplyTweaksAsync(targets, createAutoBackup: true, backupLabel: "Before Telemetry Slim");
        Assert.True(applyRes.Succeeded);
        Assert.NotNull(applyRes.BackupSnapshotId);

        // Pastikan nilai baru benar-benar tertulis
        Assert.True(reg.Contains(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry"));
        Assert.Equal("0", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled").Value);
        Assert.Equal(ServiceStartupMode.Disabled, svc.GetServiceState("DiagTrack").StartupMode);
        Assert.False(svc.GetServiceState("DiagTrack").IsRunning);

        // Verifikasi snapshot tersimpan dengan flag Existed=false untuk AllowTelemetry
        var savedSnap = backupService.GetSnapshot(applyRes.BackupSnapshotId!);
        Assert.NotNull(savedSnap);
        var allowTelEntry = savedSnap!.RegistryEntries.Single(e => e.ValueName == "AllowTelemetry");
        Assert.False(allowTelEntry.Existed);

        // Restore dari snapshot
        var restoreRes = await backupService.RestoreSnapshotAsync(applyRes.BackupSnapshotId!);
        Assert.True(restoreRes.Succeeded);
        Assert.False(reg.Contains(RegistryRootHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry"));
        Assert.Equal("1", reg.ReadValue(RegistryRootHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled").Value);
        Assert.Equal(ServiceStartupMode.Automatic, svc.GetServiceState("DiagTrack").StartupMode);
        Assert.True(svc.GetServiceState("DiagTrack").IsRunning);
    }

    [Fact]
    public void ExportAndImportProfile_ShouldFilterUnknownIdsAndPreserveValidSelection()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var engine = new TweakEngine(
            new InMemoryRegistryAccessor(),
            new InMemoryServiceAccessor(),
            new InMemoryScheduledTaskAccessor(),
            new FakeProcessRunner(),
            storage,
            log);
        var backupService = new BackupRestoreService(storage, engine, log);

        var exportPath = backupService.ExportProfile(
            "My Workstation Profile",
            ["privacy-telemetry-min", "ui-classic-context-menu", "non-existent-tweak-id"]);

        Assert.True(File.Exists(exportPath));

        var imported = backupService.ImportProfile(exportPath);
        Assert.Equal("My Workstation Profile", imported.Name);
        Assert.Equal(2, imported.TweakIds.Count);
        Assert.Contains("privacy-telemetry-min", imported.TweakIds);
        Assert.Contains("ui-classic-context-menu", imported.TweakIds);
    }
}
