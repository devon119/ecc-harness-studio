using ECCSELECTION.Tests.Helpers;
using ECCSELECTION.Web.Data;
using ECCSELECTION.Web.Models.Enums;
using ECCSELECTION.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace ECCSELECTION.Tests.Data;

public class BuiltInEccSeederTests
{
    [Fact]
    public async Task SeedAsync_EmptyDatabaseExecutedTwice_SeedsRobloxDotnetMvcAndAndroidKotlinIdempotently()
    {
        using var dbScope = new TestDbContextScope();

        await BuiltInEccSeeder.SeedAsync(dbScope.Context);
        await BuiltInEccSeeder.SeedAsync(dbScope.Context);

        var allBuiltIn = await dbScope.Context.EccComponents
            .AsNoTracking()
            .ToListAsync();

        var robloxComponents = allBuiltIn.Where(c => c.Path.StartsWith("builtin/roblox/", StringComparison.Ordinal)).ToList();
        var dotnetComponents = allBuiltIn.Where(c => c.Path.StartsWith("builtin/dotnet-mvc/", StringComparison.Ordinal)).ToList();
        var androidComponents = allBuiltIn.Where(c => c.Path.StartsWith("builtin/android-kotlin/", StringComparison.Ordinal)).ToList();

        Assert.Equal(13, robloxComponents.Count);
        Assert.Equal(3, dotnetComponents.Count);
        Assert.Equal(3, androidComponents.Count);
        Assert.Equal(19, allBuiltIn.Count);

        Assert.All(allBuiltIn, component =>
        {
            Assert.True(component.IsActive);
            Assert.False(component.IsManuallyEdited);
            Assert.StartsWith("studio-builtin-v1-", component.Sha, StringComparison.Ordinal);
        });
        Assert.All(robloxComponents, component =>
            Assert.Contains("luau", component.GetTechStackTokens(), StringComparer.OrdinalIgnoreCase));
        Assert.All(dotnetComponents, component =>
            Assert.Contains("dotnet", component.GetTechStackTokens(), StringComparer.OrdinalIgnoreCase));
        Assert.All(androidComponents, component =>
            Assert.Contains("kotlin", component.GetTechStackTokens(), StringComparer.OrdinalIgnoreCase));

        Assert.Contains(robloxComponents, c => c.ComponentType == ComponentType.Agent);
        Assert.Contains(robloxComponents, c => c.ComponentType == ComponentType.Skill);
        Assert.Contains(robloxComponents, c => c.ComponentType == ComponentType.Rule);
        Assert.Contains(robloxComponents, c => c.ComponentType == ComponentType.Command);
    }

    [Fact]
    public async Task SeedAsync_WhenBuiltInComponentIsManuallyEdited_DoesNotOverwriteManualFields()
    {
        using var dbScope = new TestDbContextScope();

        await BuiltInEccSeeder.SeedAsync(dbScope.Context);

        var architect = await dbScope.Context.EccComponents
            .SingleAsync(c => c.Path == "builtin/roblox/agents/roblox-luau-architect.md");
        architect.SummaryZh = "人工自訂 Roblox 架構摘要";
        architect.TechStacks = "luau,custom";
        architect.Sha = "manual-sha-override";
        architect.IsManuallyEdited = true;
        await dbScope.Context.SaveChangesAsync();

        await BuiltInEccSeeder.SeedAsync(dbScope.Context);

        var reloaded = await dbScope.Context.EccComponents
            .AsNoTracking()
            .SingleAsync(c => c.Path == "builtin/roblox/agents/roblox-luau-architect.md");

        Assert.Equal("人工自訂 Roblox 架構摘要", reloaded.SummaryZh);
        Assert.Equal("luau,custom", reloaded.TechStacks);
        Assert.Equal("manual-sha-override", reloaded.Sha);
        Assert.True(reloaded.IsManuallyEdited);
        Assert.Equal(19, await dbScope.Context.EccComponents.CountAsync());
    }

    [Fact]
    public void BuiltInEccSkillMarkdownFiles_AllPassBundleLintService()
    {
        var repoRoot = FindRepoRoot();
        var builtInRoot = Path.Combine(repoRoot, "src", "ECCSELECTION.Web", "BuiltInEcc");
        var skillFiles = Directory.GetFiles(builtInRoot, "SKILL.md", SearchOption.AllDirectories);

        Assert.NotEmpty(skillFiles);

        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in skillFiles)
        {
            var relative = Path.GetRelativePath(builtInRoot, file).Replace('\\', '/');
            entries[$".claude/skills/{relative}"] = File.ReadAllText(file);
        }

        var lintService = new BundleLintService();
        var report = lintService.ValidateBundleEntries(entries);

        Assert.True(report.Passed);
        Assert.Empty(report.Errors);
        Assert.Empty(report.Warnings);
        Assert.Equal(skillFiles.Length, report.CheckedEntries);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ECCSELECTION.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate ECCSELECTION.slnx from test base directory.");
    }
}
