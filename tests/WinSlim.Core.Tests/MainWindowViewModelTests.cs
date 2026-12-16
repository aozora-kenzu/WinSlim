using WinSlim.App.ViewModels;
using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Pengujian unit MainWindowViewModel untuk safety guardrail Advanced, auto-backup Services & Tasks, dan persistensi settings
public sealed class MainWindowViewModelTests
{
    private static (
        MainWindowViewModel ViewModel,
        PortableStorageService Storage,
        InMemoryRegistryAccessor Registry,
        InMemoryServiceAccessor Services,
        InMemoryScheduledTaskAccessor Tasks)
        CreateViewModel(string baseDir)
    {
        var paths = new PortablePaths(baseDir);
        var storage = new PortableStorageService(paths);
        var log = new LogService(paths);
        var reg = new InMemoryRegistryAccessor();
        var svc = new InMemoryServiceAccessor();
        var tasks = new InMemoryScheduledTaskAccessor();
        var proc = new FakeProcessRunner();

        var engine = new TweakEngine(reg, svc, tasks, proc, storage, log);
        var backup = new BackupRestoreService(storage, engine, log);
        var restorePoint = new WindowsRestorePointService(proc, log);
        var appx = new AppxManagerService(proc, log, reg);
        var defender = new WindowsDefenderService(proc, reg, svc, engine, log);
        var personalize = new PersonalizeService(reg, log, storage);
        var sysInfo = new SystemInfoService();
        var updater = new GitHubUpdateService(new HttpClient(), log);

        var vm = new MainWindowViewModel(
            storage,
            log,
            engine,
            backup,
            restorePoint,
            appx,
            defender,
            personalize,
            sysInfo,
            updater,
            svc,
            tasks);

        return (vm, storage, reg, svc, tasks);
    }

    [Fact]
    public void AllowAdvancedTweaks_ShouldBlockSelectionWhenOff_AndAutoDeselectWhenTurnedOff()
    {
        using var temp = new TempDirectoryScope();
        var (vm, _, _, _, _) = CreateViewModel(temp.Path);
        using var _ = vm;

        var advancedRow = vm.FilteredTweaks.First(r => r.Risk == RiskLevel.Advanced);
        Assert.False(vm.AllowAdvancedTweaks);

        advancedRow.IsSelected = true;
        Assert.False(advancedRow.IsSelected);
        Assert.Equal(0, vm.SelectedTweaksCount);

        vm.AllowAdvancedTweaks = true;
        advancedRow.IsSelected = true;
        Assert.True(advancedRow.IsSelected);
        Assert.Equal(1, vm.SelectedTweaksCount);

        vm.AllowAdvancedTweaks = false;
        Assert.False(advancedRow.IsSelected);
        Assert.Equal(0, vm.SelectedTweaksCount);
    }

    [Fact]
    public async Task ServicesAndTasks_ShouldEnforceAdvancedGuardrail_AndCaptureAutoBackupSnapshots()
    {
        using var temp = new TempDirectoryScope();
        var (vm, storage, _, svc, tasks) = CreateViewModel(temp.Path);
        using var _ = vm;

        svc.Seed("DiagTrack", ServiceStartupMode.Automatic, isRunning: true);
        svc.Seed("Spooler", ServiceStartupMode.Automatic, isRunning: true);
        const string ceipPath = @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator";
        tasks.Seed(ceipPath, enabled: true);

        await vm.ScanServicesAndTasksCommand.ExecuteAsync(null);
        Assert.Equal(21, vm.FilteredServices.Count);
        Assert.Equal(12, vm.FilteredTasks.Count);

        // 1. Service Advanced (Spooler) wajib ditolak jika AllowAdvancedTweaks belum aktif
        var spoolerRow = vm.FilteredServices.Single(s => s.ServiceName == "Spooler");
        Assert.Equal(RiskLevel.Advanced, spoolerRow.Risk);
        await vm.SetServiceDisabledCommand.ExecuteAsync(spoolerRow);
        Assert.Equal(ServiceStartupMode.Automatic, svc.GetServiceState("Spooler").StartupMode);
        Assert.False(vm.IsConfirmModalOpen);
        Assert.Empty(storage.ListSnapshots());

        // 2. Jika AllowAdvancedTweaks aktif, tetap wajib melewati modal konfirmasi eksplisit sebelum diterapkan
        vm.AllowAdvancedTweaks = true;
        await vm.SetServiceDisabledCommand.ExecuteAsync(spoolerRow);
        Assert.True(vm.IsConfirmModalOpen);
        Assert.NotNull(vm.ActiveConfirmModal);
        Assert.True(vm.ActiveConfirmModal!.IsDanger);
        Assert.Equal(ServiceStartupMode.Automatic, svc.GetServiceState("Spooler").StartupMode);

        await vm.AcceptConfirmModalCommand.ExecuteAsync(null);
        Assert.Equal(ServiceStartupMode.Disabled, svc.GetServiceState("Spooler").StartupMode);
        Assert.Single(storage.ListSnapshots());

        // 3. Service & Task Safe langsung membuat snapshot auto-backup sebelum mengubah sistem
        var diagRow = vm.FilteredServices.Single(s => s.ServiceName == "DiagTrack");
        await vm.SetServiceDisabledCommand.ExecuteAsync(diagRow);
        Assert.Equal(ServiceStartupMode.Disabled, svc.GetServiceState("DiagTrack").StartupMode);
        Assert.Equal(2, storage.ListSnapshots().Count);

        var ceipRow = vm.FilteredTasks.Single(t => t.TaskPath == ceipPath);
        await vm.ToggleScheduledTaskCommand.ExecuteAsync(ceipRow);
        Assert.False((await tasks.GetTaskStateAsync(ceipPath)).IsEnabled);
        Assert.Equal(3, storage.ListSnapshots().Count);
        Assert.Equal(3, vm.Overview.BackupCount);
    }

    [Fact]
    public void SavingUiSettings_ShouldPreserveSavedPowerSchemeAliases()
    {
        using var temp = new TempDirectoryScope();
        var paths = new PortablePaths(temp.Path);
        var storage = new PortableStorageService(paths);
        var seeded = storage.LoadSettings();
        seeded.PowerSchemeAliases["8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"] = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        storage.SaveSettings(seeded);

        var (vm, _, _, _, _) = CreateViewModel(temp.Path);
        using var _ = vm;

        vm.ToggleSidebarCommand.Execute(null);

        var reloaded = storage.LoadSettings();
        Assert.True(reloaded.IsSidebarCollapsed);
        Assert.Equal(
            "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            reloaded.PowerSchemeAliases["8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"]);
    }
}
