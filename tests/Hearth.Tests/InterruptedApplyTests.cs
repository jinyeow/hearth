using Hearth.Tests.Support;

namespace Hearth.Tests;

public class InterruptedApplyTests
{
    [Fact]
    public void Apply_AfterTheStateSaveFailedBehindATargetWrite_RecordsTheWrittenTarget()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string stateFile = Path.Combine(sandbox.State, "state.json");
        Directory.CreateDirectory(stateFile);
        Assert.Equal(1, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        Directory.Delete(stateFile);

        RunResult planBefore = sandbox.Run("plan", "--repo", sandbox.Repo);
        bool planWroteState = File.Exists(stateFile);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);
        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(
            "Plan: 3 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 1 unchanged.",
            Sandbox.LastLine(planBefore.Output));
        Assert.False(planWroteState);
        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(0, plan.ExitCode);
        Assert.Equal(4, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_AfterATargetWriteFailedAndTheUserWroteTheTarget_LeavesItUnmanaged()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ] } }
            """);
        string target = Path.Combine(sandbox.Home, ".gitignore");
        Directory.CreateDirectory(target);
        Assert.Equal(1, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        Directory.Delete(target);
        File.WriteAllText(target, "*.mine\n");

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(3, apply.ExitCode);
        Assert.Equal("*.mine\n", File.ReadAllText(target));
        Assert.Equal(0, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_AfterATargetWriteFailedAndTheTargetIsADanglingLink_ReplacesTheLinkWithACopy()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses a dangling Linux symlink.");
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ] } }
            """);
        string target = Path.Combine(sandbox.Home, ".gitignore");
        Directory.CreateDirectory(target);
        Assert.Equal(1, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        Directory.Delete(target);
        File.CreateSymbolicLink(target, Path.Combine(sandbox.Root, "missing"));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(string.Empty, apply.Error);
        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new FileInfo(target).LinkTarget);
        Assert.Equal("*.log\n", File.ReadAllText(target));
        Assert.Equal(1, sandbox.ReadStateEntryCount());
    }

    [Theory]
    [InlineData("{ not json", "invalid pending write: ")]
    [InlineData("""{ "target": "/x", "module": "git", "source": "git/gitignore" }""", "a pending write needs 'target', 'module', 'source' and 'sha256'.")]
    public void Plan_WithABrokenPendingWrite_FailsNamingTheFile(string pending, string expected)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        Directory.CreateDirectory(sandbox.State);
        string pendingPath = Path.Combine(sandbox.State, "pending.json");
        File.WriteAllText(pendingPath, pending);

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, plan.ExitCode);
        Assert.Contains($"{pendingPath}: {expected}", plan.Error, StringComparison.Ordinal);
    }
}
