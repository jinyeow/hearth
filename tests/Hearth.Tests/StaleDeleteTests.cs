using Hearth.Tests.Support;

namespace Hearth.Tests;

public class StaleDeleteTests
{
    [Fact]
    [Trait("AC", "AC4")]
    public void Apply_AfterSourceFileRemoved_DeletesItsTargetAndKeepsUserFiles()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string userFile = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "mine.lua");
        File.WriteAllText(userFile, "-- mine\n");

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(2, plan.ExitCode);
        Assert.Contains(
            "  - delete     " + Sandbox.HomePath(".config", "nvim", "lua", "options.lua") + "  removed from the repo",
            plan.Output,
            StringComparison.Ordinal);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 1 to delete, 0 unmanaged, 0 drift, 0 conflict, 3 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(0, apply.ExitCode);
        Assert.False(File.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua")));
        Assert.Equal("-- mine\n", File.ReadAllText(userFile));
        Assert.Equal(3, sandbox.ReadStateEntryCount());
        sandbox.AssertNoLinks();
    }

    [Fact]
    public void Apply_WhenAStaleTargetIsADanglingLink_DeletesTheLinkAndDropsTheEntry()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses a dangling Linux symlink.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.Delete(target);
        File.CreateSymbolicLink(target, Path.Combine(sandbox.Root, "missing.lua"));

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(string.Empty, plan.Error);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 1 to delete, 0 unmanaged, 0 drift, 0 conflict, 3 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(string.Empty, apply.Error);
        Assert.Equal(0, apply.ExitCode);
        Assert.False(Path.Exists(target) || new FileInfo(target).LinkTarget is not null);
        Assert.Equal(3, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_WhenAStaleTargetIsAReadableLinkThroughALinkedFolder_ReportsConflictAndKeepsTheLink()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses a relative Linux symlink.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string deep = Path.Combine(sandbox.Root, "deep", "a");
        Directory.CreateDirectory(Path.Combine(deep, "real"));
        Directory.CreateDirectory(Path.Combine(deep, "other"));
        File.WriteAllText(Path.Combine(deep, "other", "content"), "-- edited here\n");
        Directory.CreateSymbolicLink(Path.Combine(sandbox.Root, "linked"), Path.Combine("deep", "a", "real"));
        File.CreateSymbolicLink(Path.Combine(deep, "real", "options.lua"), Path.Combine("..", "other", "content"));
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.Delete(target);
        File.CreateSymbolicLink(target, Path.Combine(sandbox.Root, "linked", "options.lua"));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(3, apply.ExitCode);
        Assert.Contains(
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 1 conflict, 3 unchanged.",
            apply.Output);
        Assert.Equal("-- edited here\n", File.ReadAllText(target));
        Assert.Equal(4, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_AfterSourceFileRemovedAndTargetEdited_ReportsConflictAndKeepsTarget()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.WriteAllText(target, "-- edited here\n");

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(3, apply.ExitCode);
        Assert.Contains("  x conflict   " + Sandbox.HomePath(".config", "nvim", "lua", "options.lua"), apply.Output, StringComparison.Ordinal);
        Assert.Equal("-- edited here\n", File.ReadAllText(target));
        Assert.Equal(4, sandbox.ReadStateEntryCount());
    }
}
