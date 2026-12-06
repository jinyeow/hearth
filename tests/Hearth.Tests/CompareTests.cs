using Hearth.Tests.Support;

namespace Hearth.Tests;

public class CompareTests
{
    [Fact]
    [Trait("AC", "AC3")]
    public void Plan_AfterSourceEdit_ListsModifyAndApplyCopiesIt()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");

        RunResult firstPlan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);
        RunResult secondPlan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(2, firstPlan.ExitCode);
        Assert.Contains("  ~ modify     " + Sandbox.HomePath(".gitignore"), firstPlan.Output, StringComparison.Ordinal);
        Assert.Equal(
            "Plan: 0 to add, 1 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 3 unchanged.",
            Sandbox.LastLine(firstPlan.Output));
        Assert.Equal(0, apply.ExitCode);
        Assert.Equal("*.log\n*.tmp\n", File.ReadAllText(Path.Combine(sandbox.Home, ".gitignore")));
        sandbox.AssertNoLinks();
        Assert.Equal(0, secondPlan.ExitCode);
    }

    [Fact]
    [Trait("AC", "AC5")]
    public void Plan_AfterTargetEdit_ListsDriftAndApplyKeepsIt()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "init.lua");
        File.WriteAllText(target, "-- edited here\n");

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, plan.ExitCode);
        Assert.Contains(
            "  * drift      " + Sandbox.HomePath(".config", "nvim", "init.lua") + "  edited on this machine; apply keeps it",
            plan.Output,
            StringComparison.Ordinal);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 1 drift, 0 conflict, 3 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(0, apply.ExitCode);
        Assert.Equal("-- edited here\n", File.ReadAllText(target));
        sandbox.AssertNoLinks();
    }

    [Fact]
    [Trait("AC", "AC6")]
    public void Apply_WhenSourceAndTargetBothChanged_ReportsConflictAndWritesNothing()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.log\n*.bak\n");
        sandbox.WriteRepoFile("nvim/lua/keymaps.lua", "-- new keymaps\n");
        Dictionary<string, byte[]> before = sandbox.StandardFixtureFiles()
            .ToDictionary(file => file.Target, file => File.ReadAllBytes(file.Target));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(3, apply.ExitCode);
        Assert.Contains(
            "  x conflict   " + Sandbox.HomePath(".gitignore"),
            apply.Output,
            StringComparison.Ordinal);
        Assert.Equal(
            "Apply is blocked by 1 conflict. `hearth apply --force` makes the repo win.",
            Sandbox.LastLine(apply.Output));
        foreach ((string target, byte[] bytes) in before)
        {
            Assert.Equal(bytes, File.ReadAllBytes(target));
        }

        sandbox.AssertNoLinks();
    }

    [Fact]
    public void Plan_WhenSourceAndTargetBothChanged_ExitsThree()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.log\n*.bak\n");

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(3, plan.ExitCode);
        Assert.Contains("  x conflict   " + Sandbox.HomePath(".gitignore"), plan.Output, StringComparison.Ordinal);
    }
}
