using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Memvalidasi integritas katalog tweak, preset bawaan, dan aturan safety guardrail
public sealed class TweakCatalogValidationTests
{
    [Fact]
    public void Catalog_ShouldHaveAtLeast70UniqueValidTweaksAcrossAllCategories()
    {
        var all = TweakCatalog.GetAll();
        Assert.True(all.Count >= 70, $"Expected at least 70 tweaks, got {all.Count}.");

        var distinctIds = all.Select(t => t.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Assert.Equal(all.Count, distinctIds);

        foreach (var category in Enum.GetValues<TweakCategory>())
        {
            Assert.Contains(all, t => t.Category == category);
        }

        foreach (var tweak in all)
        {
            Assert.False(string.IsNullOrWhiteSpace(tweak.Id));
            Assert.False(string.IsNullOrWhiteSpace(tweak.Name));
            Assert.False(string.IsNullOrWhiteSpace(tweak.Description));
            Assert.NotEmpty(tweak.Operations);

            foreach (var op in tweak.Operations)
            {
                switch (op.Kind)
                {
                    case TweakOperationKind.Registry:
                        Assert.False(string.IsNullOrWhiteSpace(op.SubKeyPath));
                        Assert.NotNull(op.ApplyValue);
                        Assert.True(
                            op.DeleteValueOnRevert
                            || !string.IsNullOrWhiteSpace(op.DeleteSubKeyTreeOnRevert)
                            || !string.Equals(op.ApplyValue, op.DefaultValue, StringComparison.OrdinalIgnoreCase),
                            $"Registry operation '{op.SubKeyPath}\\{op.ValueName}' in tweak '{tweak.Id}' is a no-op on revert.");
                        break;
                    case TweakOperationKind.Service:
                        Assert.False(string.IsNullOrWhiteSpace(op.ServiceName));
                        break;
                    case TweakOperationKind.ScheduledTask:
                        Assert.False(string.IsNullOrWhiteSpace(op.TaskPath));
                        Assert.StartsWith("\\", op.TaskPath);
                        break;
                    case TweakOperationKind.PowerPlan:
                    case TweakOperationKind.PowerOverlay:
                        Assert.True(Guid.TryParse(op.PowerSchemeGuid, out _));
                        Assert.True(Guid.TryParse(op.DefaultPowerSchemeGuid, out _));
                        break;
                }
            }
        }
    }

    [Fact]
    public void BuiltInPresets_ShouldReferenceOnlyExistingTweaks_AndExcludeAdvancedTweaks()
    {
        var presets = TweakCatalog.GetBuiltInPresets();
        Assert.Equal(4, presets.Count);

        foreach (var preset in presets)
        {
            Assert.NotEmpty(preset.TweakIds);
            Assert.Equal(preset.TweakIds.Count, preset.TweakIds.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            foreach (var id in preset.TweakIds)
            {
                var tweak = TweakCatalog.GetById(id);
                Assert.NotNull(tweak);
                Assert.NotEqual(RiskLevel.Advanced, tweak!.Risk);
                if (preset.Id is "preset-safe" or "preset-developer")
                {
                    Assert.Equal(RiskLevel.Safe, tweak.Risk);
                }
            }
        }
    }

    [Fact]
    public void Catalog_ShouldNeverDisableDefenderOrFirewallServices()
    {
        var forbiddenServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "WinDefend",
            "mpssvc",
            "wuauserv",
            "SecurityHealthService",
            "WdNisSvc"
        };

        var serviceTargets = TweakCatalog.GetAll()
            .SelectMany(t => t.Operations)
            .Where(o => o.Kind == TweakOperationKind.Service)
            .Select(o => o.ServiceName);

        foreach (var svc in serviceTargets)
        {
            Assert.DoesNotContain(svc, forbiddenServices);
        }
    }

    [Fact]
    public void Catalog_ShouldIsolateDefenderDisablePolicyFromGeneralCatalog()
    {
        Assert.Null(TweakCatalog.GetById("defender-disable-policy"));

        var forbiddenValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DisableAntiSpyware",
            "DisableRealtimeMonitoring"
        };

        var regValues = TweakCatalog.GetAll()
            .SelectMany(t => t.Operations)
            .Where(o => o.Kind == TweakOperationKind.Registry)
            .Select(o => o.ValueName);

        foreach (var valName in regValues)
        {
            Assert.DoesNotContain(valName, forbiddenValues);
        }

        var isolated = TweakCatalog.GetDefenderDisablePolicyTweak();
        Assert.NotNull(isolated);
        Assert.Equal("defender-disable-policy", isolated.Id);
        Assert.Equal(RiskLevel.Advanced, isolated.Risk);
        Assert.NotEmpty(isolated.Operations);

        var msiSafeMode = TweakCatalog.GetById("sec-enable-msi-safe-mode");
        Assert.NotNull(msiSafeMode);
        Assert.Equal(2, msiSafeMode!.Operations.Count);
        Assert.All(msiSafeMode.Operations, op => Assert.False(string.IsNullOrWhiteSpace(op.DeleteSubKeyTreeOnRevert)));
    }

    [Fact]
    public void DeveloperPreset_ShouldPreserveDeveloperCriticalServicesAndWorkflows()
    {
        var devPreset = TweakCatalog.GetBuiltInPresets()
            .FirstOrDefault(p => p.Id == "preset-developer");

        Assert.NotNull(devPreset);
        Assert.Equal(RiskLevel.Safe, devPreset!.Risk);

        string[] requiredDeveloperTweaks =
        [
            "perf-enable-developer-mode",
            "perf-powershell-remotesigned",
            "perf-enable-long-paths",
            "perf-enable-linked-connections",
            "ui-enable-win11-sudo",
            "ui-classic-context-menu",
            "ui-end-task-taskbar",
            "privacy-disable-thirdparty-telemetry",
            "perf-disable-wu-auto-reboot"
        ];
        foreach (var id in requiredDeveloperTweaks)
        {
            Assert.Contains(id, devPreset.TweakIds, StringComparer.OrdinalIgnoreCase);
        }

        string[] mustNotDisableTweaks =
        [
            "svc-disable-wer",
            "svc-disable-diagnostics-tracking",
            "svc-disable-insider-event-collector",
            "svc-disable-wsearch",
            "svc-disable-sysmain",
            "svc-disable-xbox",
            "task-disable-feedback-wer",
            "perf-background-apps-off",
            "perf-faster-shutdown",
            "perf-crash-control-minidump",
            "net-disable-llmnr",
            "privacy-location-tracking",
            "ui-taskbar-clutter"
        ];
        foreach (var id in mustNotDisableTweaks)
        {
            Assert.DoesNotContain(id, devPreset.TweakIds, StringComparer.OrdinalIgnoreCase);
        }

        var preservedServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "WerSvc",
            "diagnosticshub.standardcollector.service",
            "wercplsupport",
            "Wecsvc",
            "WSearch",
            "SysMain"
        };

        var disabledServicesInDevPreset = devPreset.TweakIds
            .Select(TweakCatalog.GetById)
            .Where(t => t is not null)
            .SelectMany(t => t!.Operations)
            .Where(op => op.Kind == TweakOperationKind.Service)
            .Select(op => op.ServiceName);

        foreach (var svc in disabledServicesInDevPreset)
        {
            Assert.DoesNotContain(svc, preservedServices);
        }
    }
}
