using Hearth.Tests.Support;

namespace Hearth.Tests;

public class UnmanagedTests
{
    [Fact]
    [Trait("AC", "AC8")]
    public void Apply_WithExistingTargetNotInState_SkipsItAndWritesTheRest()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string gitignore = Path.Combine(sandbox.Home, ".gitignore");
        File.WriteAllText(gitignore, "*.bak\n");

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(2, plan.ExitCode);
        Assert.Contains(
            "  ! unmanaged  " + Sandbox.HomePath(".gitignore"),
            plan.Output,
            StringComparison.Ordinal);
        Assert.Contains("exists, not in State: run `hearth import git` or `hearth apply --force`", plan.Output, StringComparison.Ordinal);
        Assert.Equal(
            "Plan: 3 to add, 0 to modify, 0 to delete, 1 unmanaged, 0 drift, 0 conflict, 0 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(3, apply.ExitCode);
        Assert.Equal("*.bak\n", File.ReadAllText(gitignore));
        foreach ((string source, string target) in sandbox.StandardFixtureFiles().Where(file => file.Target != gitignore))
        {
            Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(target));
        }

        sandbox.AssertNoLinks();
    }

    [Fact]
    [Trait("AC", "AC9")]
    public void Import_ThenApply_TakesOwnershipAndConverges()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string gitignore = Path.Combine(sandbox.Home, ".gitignore");
        File.WriteAllText(gitignore, "*.bak\n");
        Assert.Equal(3, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        Dictionary<string, byte[]> before = sandbox.StandardFixtureFiles()
            .ToDictionary(file => file.Target, file => File.ReadAllBytes(file.Target));

        RunResult import = sandbox.Run("import", "git", "--repo", sandbox.Repo);
        Dictionary<string, byte[]> afterImport = sandbox.StandardFixtureFiles()
            .ToDictionary(file => file.Target, file => File.ReadAllBytes(file.Target));
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);
        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, import.ExitCode);
        Assert.Equal(before, afterImport);
        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(File.ReadAllBytes(Path.Combine(sandbox.Repo, "git", "gitignore")), File.ReadAllBytes(gitignore));
        Assert.Equal(0, plan.ExitCode);
        sandbox.AssertNoLinks();
    }
}
