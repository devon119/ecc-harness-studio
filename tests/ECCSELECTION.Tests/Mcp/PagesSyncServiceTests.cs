using System.IO.Compression;
using ECCSELECTION.Mcp.Options;
using ECCSELECTION.Mcp.Security;
using ECCSELECTION.Mcp.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace ECCSELECTION.Tests.Mcp;

public sealed class PagesSyncServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public PagesSyncServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"ecc-pages-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
        File.WriteAllText(Path.Combine(_tempRoot, "ECCSELECTION.slnx"), "<Solution />");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task SyncAndPublishAsync_DryRunTrue_NeverCommitsOrPushesAndAlwaysCleansWorktree()
    {
        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: "M downloads/eccselection-full.zip");
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(dryRun: true);

        Assert.True(result.Success);
        Assert.True(result.DryRun);
        Assert.False(result.Pushed);
        Assert.Equal("gh-pages", result.TargetBranch);
        Assert.Equal("1111111111111111111111111111111111111111", result.MainCommitSha);
        Assert.True(result.ZipSizeBytes > 0);
        Assert.Equal(["downloads/eccselection-full.zip", "css/icon3d.css"], result.UpdatedFiles);

        Assert.DoesNotContain(runner.GitInvocations, args => args.Contains("commit"));
        Assert.DoesNotContain(runner.GitInvocations, args => args.Contains("push"));
        Assert.Contains(runner.GitInvocations, args => args is ["worktree", "remove", "--force", _]);
    }

    [Fact]
    public async Task SyncAndPublishAsync_WorktreeHeadNotGhPages_AbortsWithoutPushAndCleansWorktree()
    {
        var runner = new FakeGitRunner(worktreeBranch: "main", porcelainStatus: "M downloads/eccselection-full.zip");
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(dryRun: false);

        Assert.False(result.Success);
        Assert.False(result.Pushed);
        Assert.Contains("Branch lock failed", result.ErrorMessage);
        Assert.DoesNotContain(runner.GitInvocations, args => args.Contains("commit"));
        Assert.DoesNotContain(runner.GitInvocations, args => args.Contains("push"));
        Assert.Contains(runner.GitInvocations, args => args is ["worktree", "remove", "--force", _]);
    }

    [Fact]
    public async Task SyncAndPublishAsync_DryRunFalseWithChanges_CommitsAndPushesExplicitGhPagesRefspec()
    {
        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: "M downloads/eccselection-full.zip");
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(
            dryRun: false,
            commitMessage: "chore(gh-pages): sync bundle from main");

        Assert.True(result.Success);
        Assert.False(result.DryRun);
        Assert.True(result.Pushed);
        Assert.Equal("2222222222222222222222222222222222222222", result.GhPagesCommitSha);

        Assert.Contains(runner.GitInvocations, args => args is ["add", "downloads/eccselection-full.zip", "css/icon3d.css"]);
        Assert.Contains(runner.GitInvocations, args => args is ["commit", "-m", "chore(gh-pages): sync bundle from main"]);
        Assert.Contains(runner.GitInvocations, args => args is ["push", "origin", "gh-pages:gh-pages"]);
        Assert.Contains(runner.GitInvocations, args => args is ["worktree", "remove", "--force", _]);
    }

    [Fact]
    public async Task SyncAndPublishAsync_InvalidCommitMessage_ThrowsArgumentExceptionBeforeGitCalls()
    {
        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: string.Empty);
        PagesSyncService service = CreateService(runner);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.SyncAndPublishAsync(dryRun: false, commitMessage: "line1\nline2"));

        Assert.Empty(runner.GitInvocations);
    }

    [Fact]
    public async Task SyncAndPublishAsync_MissingMainBranch_ReturnsFailureWithoutCreatingWorktree()
    {
        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: string.Empty, mainBranchExists: false);
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(dryRun: false);

        Assert.False(result.Success);
        Assert.False(result.Pushed);
        Assert.Contains("main", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(runner.GitInvocations, args => args is ["worktree", "add", _, _]);
    }

    [Fact]
    public async Task SyncAndPublishAsync_MissingGhPagesBranch_ReturnsFailureWithoutCreatingWorktree()
    {
        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: string.Empty, ghPagesBranchExists: false);
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(dryRun: false);

        Assert.False(result.Success);
        Assert.False(result.Pushed);
        Assert.Contains("gh-pages", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(runner.GitInvocations, args => args is ["worktree", "add", _, _]);
    }

    [Fact]
    public async Task SyncAndPublishAsync_DryRunFalseWithEmptyPorcelainStatus_SkipsCommitAndPush()
    {
        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: string.Empty);
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(dryRun: false);

        Assert.True(result.Success);
        Assert.False(result.DryRun);
        Assert.False(result.Pushed);
        Assert.DoesNotContain(runner.GitInvocations, args => args.Contains("commit"));
        Assert.DoesNotContain(runner.GitInvocations, args => args.Contains("push"));
        Assert.Contains(runner.GitInvocations, args => args is ["worktree", "remove", "--force", _]);
    }

    [Fact]
    public async Task SyncAndPublishAsync_BuiltInEccDriftWithDryRunTrue_ReportsDifferencesWithoutWritingDisk()
    {
        WriteWorkspaceFile(
            "src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/agents/dotnet-mvc-architect.md",
            "# Architect Latest");
        WriteWorkspaceFile(
            "src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/skills/aspnet-mvc-antiforgery/SKILL.md",
            "---\nname: aspnet-mvc-antiforgery\ndescription: Enforce antiforgery tokens.\n---\n# Skill");

        WriteWorkspaceFile(
            "docs/builtin-ecc/dotnet-mvc/agents/dotnet-mvc-architect.md",
            "# Architect Outdated");
        WriteWorkspaceFile(
            "docs/builtin-ecc/obsolete/old-rule.md",
            "# Obsolete");

        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: string.Empty);
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(dryRun: true);

        Assert.True(result.Success);
        Assert.True(result.DryRun);
        Assert.Contains(
            result.Warnings,
            w => w.Contains("BuiltInEcc drift in docs/builtin-ecc/", StringComparison.Ordinal) &&
                 w.Contains("1 missing", StringComparison.Ordinal) &&
                 w.Contains("1 modified", StringComparison.Ordinal) &&
                 w.Contains("1 extra", StringComparison.Ordinal));
        Assert.Contains("builtin-ecc/dotnet-mvc/agents/dotnet-mvc-architect.md", result.UpdatedFiles);
        Assert.Contains("builtin-ecc/dotnet-mvc/skills/aspnet-mvc-antiforgery/SKILL.md", result.UpdatedFiles);

        Assert.Equal(
            "# Architect Outdated",
            File.ReadAllText(Path.Combine(_tempRoot, "docs/builtin-ecc/dotnet-mvc/agents/dotnet-mvc-architect.md")));
        Assert.False(File.Exists(Path.Combine(
            _tempRoot,
            "docs/builtin-ecc/dotnet-mvc/skills/aspnet-mvc-antiforgery/SKILL.md")));
        Assert.True(File.Exists(Path.Combine(_tempRoot, "docs/builtin-ecc/obsolete/old-rule.md")));
    }

    [Fact]
    public async Task SyncAndPublishAsync_BuiltInEccSkillMissingFrontmatter_ReportsWarning()
    {
        WriteWorkspaceFile(
            "src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/skills/valid-skill/SKILL.md",
            "---\nname: valid-skill\ndescription: Valid skill description.\n---\n# Valid");
        WriteWorkspaceFile(
            "src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/skills/missing-frontmatter/SKILL.md",
            "# Missing Frontmatter");
        WriteWorkspaceFile(
            "src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/skills/missing-description/SKILL.md",
            "---\nname: only-name\n---\n# Missing Description");

        var runner = new FakeGitRunner(worktreeBranch: "gh-pages", porcelainStatus: string.Empty);
        PagesSyncService service = CreateService(runner);

        PagesSyncResult result = await service.SyncAndPublishAsync(dryRun: true);

        Assert.True(result.Success);
        Assert.Contains(
            result.Warnings,
            w => w.Contains("dotnet-mvc/skills/missing-frontmatter/SKILL.md", StringComparison.Ordinal) &&
                 w.Contains("YAML frontmatter", StringComparison.Ordinal));
        Assert.Contains(
            result.Warnings,
            w => w.Contains("dotnet-mvc/skills/missing-description/SKILL.md", StringComparison.Ordinal) &&
                 w.Contains("YAML frontmatter", StringComparison.Ordinal));
        Assert.DoesNotContain(
            result.Warnings,
            w => w.Contains("valid-skill/SKILL.md", StringComparison.Ordinal));
    }

    private void WriteWorkspaceFile(string relativePath, string content)
    {
        string fullPath = Path.Combine(_tempRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(fullPath, content);
    }

    private PagesSyncService CreateService(IProcessRunner runner)
    {
        var options = new McpWorkspaceOptions(_tempRoot);
        var guard = new WorkspaceGuard();
        var catalogExportService = new CatalogExportService(
            options,
            guard,
            NullLogger<CatalogExportService>.Instance);

        return new PagesSyncService(
            options,
            guard,
            runner,
            catalogExportService,
            NullLogger<PagesSyncService>.Instance);
    }

    private sealed class FakeGitRunner(
        string worktreeBranch,
        string porcelainStatus,
        bool mainBranchExists = true,
        bool ghPagesBranchExists = true) : IProcessRunner
    {
        public List<string[]> GitInvocations { get; } = [];

        public Task<ProcessResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            string[] args = [.. arguments];
            GitInvocations.Add(args);

            if (args is ["rev-parse", "--verify", "main"])
            {
                return Task.FromResult(mainBranchExists
                    ? new ProcessResult(0, "1111111111111111111111111111111111111111", string.Empty, false, 10)
                    : new ProcessResult(128, string.Empty, "fatal: Needed a single revision", false, 10));
            }

            if (args is ["rev-parse", "--verify", "gh-pages"])
            {
                return Task.FromResult(ghPagesBranchExists
                    ? new ProcessResult(0, "2222222222222222222222222222222222222222", string.Empty, false, 10)
                    : new ProcessResult(128, string.Empty, "fatal: Needed a single revision", false, 10));
            }

            if (args.Length == 4 && args[0] == "archive" && args[2].StartsWith("--output=", StringComparison.Ordinal))
            {
                string outputZip = args[2]["--output=".Length..];
                CreateSampleRawZip(outputZip);
                return Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, false, 20));
            }

            if (args is ["worktree", "add", _, "gh-pages"])
            {
                Directory.CreateDirectory(args[2]);
                return Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, false, 15));
            }

            if (args is ["rev-parse", "--abbrev-ref", "HEAD"])
            {
                return Task.FromResult(new ProcessResult(0, worktreeBranch, string.Empty, false, 5));
            }

            if (args is ["show", "main:src/ECCSELECTION.Web/wwwroot/css/icon3d.css"])
            {
                return Task.FromResult(new ProcessResult(0, ".ecc-icon-3d { color: #38bdf8; }", string.Empty, false, 5));
            }

            if (args is ["status", "--porcelain"])
            {
                return Task.FromResult(new ProcessResult(0, porcelainStatus, string.Empty, false, 5));
            }

            if (args is ["rev-parse", "HEAD"])
            {
                return Task.FromResult(new ProcessResult(0, "2222222222222222222222222222222222222222", string.Empty, false, 5));
            }

            return Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, false, 5));
        }

        private static void CreateSampleRawZip(string outputZipPath)
        {
            using FileStream stream = File.Create(outputZipPath);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

            AddEntry(archive, "ECCSELECTION.slnx", "<Solution />");
            AddEntry(archive, "src/ECCSELECTION.Web/Program.cs", "// program");
            AddEntry(archive, "docs/specs/internal.md", "# excluded");
        }

        private static void AddEntry(ZipArchive archive, string entryName, string content)
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(content);
        }
    }
}
