using ECCSELECTION.Tests.Helpers;
using ECCSELECTION.Web.Models;
using ECCSELECTION.Web.Models.Enums;
using ECCSELECTION.Web.Services;
using ECCSELECTION.Web.Services.Interfaces;
using ECCSELECTION.Web.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace ECCSELECTION.Tests.Services;

public sealed class PresetServiceTests
{
    private sealed class StubRecommendationService(WizardResultViewModel result) : IRecommendationService
    {
        public Task<WizardResultViewModel> RecommendAsync(WizardRequestViewModel request, CancellationToken cancellationToken = default) =>
            Task.FromResult(result);

        public WizardResultViewModel Recommend(WizardRequestViewModel request, IEnumerable<EccComponent> components) =>
            result;
    }

    [Fact]
    public async Task SaveGetAndDeletePresetAsync_CrudLifecycleWorksAsExpected()
    {
        using var dbScope = new TestDbContextScope();
        var service = new PresetService(
            dbScope.Context,
            new StubRecommendationService(new WizardResultViewModel()),
            NullLogger<PresetService>.Instance);

        var saved = await service.SavePresetAsync(new SavePresetRequest
        {
            Name = "Dotnet MVC Baseline",
            Description = "Core MVC preset",
            WizardRequest = new WizardRequestViewModel
            {
                ProjectType = "Web",
                ProjectLifecycle = "Greenfield",
                ArchStyle = "MVC",
                TechStacks = ["dotnet", "sqlite", "dotnet"],
                SdlcRoles = ["SA", "PG_BE"]
            },
            SelectedComponentPaths =
            [
                "builtin/dotnet-mvc/agents/dotnet-mvc-architect.md",
                "builtin/dotnet-mvc/rules/efcore-sqlite-discipline.md",
                "builtin/dotnet-mvc/agents/dotnet-mvc-architect.md"
            ]
        });

        Assert.True(saved.Id > 0);
        Assert.Equal("Dotnet MVC Baseline", saved.Name);
        Assert.Equal(2, saved.SelectedComponentPaths.Count);
        Assert.Equal(2, saved.TechStacks.Count);

        var list = await service.GetPresetsAsync();
        var single = Assert.Single(list);
        Assert.Equal(saved.Id, single.Id);

        var fetched = await service.GetPresetByIdAsync(saved.Id);
        Assert.NotNull(fetched);
        Assert.Equal("Core MVC preset", fetched!.Description);

        var deleted = await service.DeletePresetAsync(saved.Id);
        Assert.True(deleted);
        Assert.False(await service.DeletePresetAsync(saved.Id));
        Assert.Null(await service.GetPresetByIdAsync(saved.Id));
    }

    [Fact]
    public async Task CompareWithRecommendationAsync_ComputesInBothOnlyInPresetOnlyInLatestAndInactiveFlag()
    {
        using var dbScope = new TestDbContextScope();
        dbScope.Context.EccComponents.AddRange(
            new EccComponent
            {
                Id = 1,
                ComponentType = ComponentType.Agent,
                Name = "dotnet-mvc-architect",
                Path = "builtin/dotnet-mvc/agents/dotnet-mvc-architect.md",
                Sha = "sha-1",
                SummaryZh = "架構代理",
                IsActive = true
            },
            new EccComponent
            {
                Id = 2,
                ComponentType = ComponentType.Rule,
                Name = "deprecated-rule",
                Path = "rules/common/deprecated-rule.md",
                Sha = "sha-2",
                SummaryZh = "已停用規則",
                IsActive = false
            });
        await dbScope.Context.SaveChangesAsync();

        var latestRecommendation = new WizardResultViewModel
        {
            Suites =
            [
                new HarnessSuiteViewModel
                {
                    SuiteId = "suite-1",
                    LeadAgent = new RecommendedComponentItem
                    {
                        ComponentId = 1,
                        ComponentType = ComponentType.Agent,
                        Name = "dotnet-mvc-architect",
                        Path = "builtin/dotnet-mvc/agents/dotnet-mvc-architect.md",
                        Score = 95,
                        SummaryZh = "架構代理"
                    },
                    PairedSkills =
                    [
                        new RecommendedComponentItem
                        {
                            ComponentId = 3,
                            ComponentType = ComponentType.Skill,
                            Name = "aspnet-mvc-antiforgery",
                            Path = "builtin/dotnet-mvc/skills/aspnet-mvc-antiforgery/SKILL.md",
                            Score = 88,
                            SummaryZh = "Antiforgery 技能"
                        }
                    ]
                }
            ]
        };

        var service = new PresetService(
            dbScope.Context,
            new StubRecommendationService(latestRecommendation),
            NullLogger<PresetService>.Instance);

        var saved = await service.SavePresetAsync(new SavePresetRequest
        {
            Name = "Diff Check Preset",
            WizardRequest = new WizardRequestViewModel
            {
                ProjectType = "Web",
                ArchStyle = "MVC",
                TechStacks = ["dotnet"],
                SdlcRoles = ["SA", "PG_BE"]
            },
            SelectedComponentPaths =
            [
                "builtin/dotnet-mvc/agents/dotnet-mvc-architect.md",
                "rules/common/deprecated-rule.md",
                "skills/removed-from-db/SKILL.md"
            ]
        });

        var diff = await service.CompareWithRecommendationAsync(saved.Id);

        Assert.NotNull(diff);
        var inBoth = Assert.Single(diff!.InBoth);
        Assert.Equal("builtin/dotnet-mvc/agents/dotnet-mvc-architect.md", inBoth.Path);
        Assert.True(inBoth.IsActive);

        var onlyInLatest = Assert.Single(diff.OnlyInLatest);
        Assert.Equal("builtin/dotnet-mvc/skills/aspnet-mvc-antiforgery/SKILL.md", onlyInLatest.Path);

        Assert.Equal(2, diff.OnlyInPreset.Count);
        var inactiveItem = Assert.Single(diff.OnlyInPreset, i => i.Path == "rules/common/deprecated-rule.md");
        Assert.False(inactiveItem.IsActive);
        Assert.Contains("已下架", inactiveItem.PresetStatusNote, StringComparison.Ordinal);

        var removedItem = Assert.Single(diff.OnlyInPreset, i => i.Path == "skills/removed-from-db/SKILL.md");
        Assert.False(removedItem.IsActive);
    }
}
