using ECCSELECTION.Web.Services;

namespace ECCSELECTION.Tests.Services;

public sealed class BundleLintServiceTests
{
    private readonly BundleLintService _service = new();

    [Fact]
    public void ValidateBundleEntries_WithValidClaudeSettingsSkillFrontmatterAndHooks_PassesWithZeroErrorsAndWarnings()
    {
        var entries = new Dictionary<string, string>
        {
            [".claude/settings.json"] = """
                {
                  "permissions": {
                    "allow": ["Bash(dotnet test *)"],
                    "deny": ["Read(.env*)"]
                  }
                }
                """,
            [".claude/skills/tdd-workflow/SKILL.md"] = """
                ---
                name: tdd-workflow
                description: Enforce red-green-refactor TDD discipline.
                ---

                # TDD Workflow
                """,
            [".githooks/pre-commit"] = "#!/usr/bin/env sh\necho ok\n",
            ["scripts/install-hooks.ps1"] = "git config core.hooksPath .githooks\n",
            ["scripts/install-hooks.sh"] = "#!/usr/bin/env sh\ngit config core.hooksPath .githooks\n"
        };

        var report = _service.ValidateBundleEntries(entries);

        Assert.True(report.Passed);
        Assert.Empty(report.Errors);
        Assert.Empty(report.Warnings);
        Assert.Equal(4, report.CheckedEntries);
    }

    [Fact]
    public void ValidateBundleEntries_WhenClaudeSettingsMissingPermissionsDeny_FailsWithError()
    {
        var entries = new Dictionary<string, string>
        {
            [".claude/settings.json"] = """
                {
                  "permissions": {
                    "allow": ["Bash(dotnet test *)"]
                  }
                }
                """
        };

        var report = _service.ValidateBundleEntries(entries);

        Assert.False(report.Passed);
        Assert.Contains(report.Errors, e => e.Contains("permissions.deny", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateBundleEntries_WhenClaudeSettingsInvalidJson_FailsWithError()
    {
        var entries = new Dictionary<string, string>
        {
            [".claude/settings.json"] = "{ invalid json "
        };

        var report = _service.ValidateBundleEntries(entries);

        Assert.False(report.Passed);
        Assert.Contains(report.Errors, e => e.Contains("JSON", StringComparison.Ordinal));
    }

    [Fact]
    public void ValidateBundleEntries_WhenSkillMissingFrontmatterOrFields_ReportsWarnings()
    {
        var entries = new Dictionary<string, string>
        {
            [".claude/skills/no-frontmatter/SKILL.md"] = "# No Frontmatter Skill\nBody",
            [".claude/skills/missing-desc/SKILL.md"] = """
                ---
                name: missing-desc
                ---

                # Missing Description
                """
        };

        var report = _service.ValidateBundleEntries(entries);

        Assert.True(report.Passed);
        Assert.Empty(report.Errors);
        Assert.Equal(2, report.Warnings.Count);
        Assert.Contains(report.Warnings, w => w.Contains("no-frontmatter", StringComparison.Ordinal));
        Assert.Contains(report.Warnings, w => w.Contains("description", StringComparison.Ordinal));
    }
}
