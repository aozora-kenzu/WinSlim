using WinSlim.Core.Models;
using WinSlim.Core.Services;
using Xunit;

namespace WinSlim.Core.Tests;

// Memvalidasi integritas katalog tweak, preset bawaan, dan aturan safety guardrail
public sealed class TweakCatalogValidationTests
{
    [Fact]
    public void Catalog_ShouldHaveAtLeast30UniqueValidTweaksAcrossAllCategories()
    {
        var all = TweakCatalog.GetAll();
        Assert.True(all.Count >= 30, $"Expected at least 30 tweaks, got {all.Count}.");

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
                        break;
                    case TweakOperationKind.Service:
                        Assert.False(string.IsNullOrWhiteSpace(op.ServiceName));
                        break;
                    case TweakOperationKind.ScheduledTask:
                        Assert.False(string.IsNullOrWhiteSpace(op.TaskPath));
                        Assert.StartsWith("\\", op.TaskPath);
                        break;
                    case TweakOperationKind.PowerPlan:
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
        Assert.Equal(3, presets.Count);

        foreach (var preset in presets)
        {
            Assert.NotEmpty(preset.TweakIds);
            foreach (var id in preset.TweakIds)
            {
                var tweak = TweakCatalog.GetById(id);
                Assert.NotNull(tweak);
                Assert.NotEqual(RiskLevel.Advanced, tweak!.Risk);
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
}
