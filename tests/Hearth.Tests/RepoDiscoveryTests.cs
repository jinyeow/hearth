using Hearth.Tests.Support;

namespace Hearth.Tests;

public class RepoDiscoveryTests
{
    [Fact]
    [Trait("AC", "AC14")]
    public void Plan_WithNoRepoOptionVariableOrManifest_FailsNamingAllThreeWays()
    {
        using Sandbox sandbox = new();

        RunResult result = sandbox.Run("plan");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("--repo", result.Error, StringComparison.Ordinal);
        Assert.Contains("HEARTH_REPO", result.Error, StringComparison.Ordinal);
        Assert.Contains("hearth.jsonc", result.Error, StringComparison.Ordinal);
        Assert.Contains(sandbox.CurrentDirectory, result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_WithRepoVariable_UsesThatRepoOverTheCurrentFolder()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.SetEnvironmentVariable("HEARTH_REPO", sandbox.Repo);

        RunResult result = sandbox.Run("plan");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains($"Repo:  {sandbox.Repo}  (hearth.jsonc)", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_WithRepoOptionAndVariable_PrefersTheOption()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.SetEnvironmentVariable("HEARTH_REPO", sandbox.Home);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(2, result.ExitCode);
    }

    [Fact]
    public void Plan_FromFolderBelowRepo_FindsTheManifestUpward()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.CurrentDirectory = Path.Combine(sandbox.Repo, "nvim", "lua");

        RunResult result = sandbox.Run("plan");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains($"Repo:  {sandbox.Repo}  (hearth.jsonc)", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_WithRelativeRepoOption_ResolvesItFromTheCurrentFolder()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.CurrentDirectory = sandbox.Root;

        RunResult result = sandbox.Run("plan", "--repo", "repo");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains($"Repo:  {sandbox.Repo}  (hearth.jsonc)", result.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--repo")]
    [InlineData("HEARTH_REPO")]
    public void Plan_WithRepoThatHasNoManifest_FailsNamingWhereTheRepoCameFrom(string origin)
    {
        using Sandbox sandbox = new();
        string[] args = ["plan"];
        if (origin == "--repo")
        {
            args = ["plan", "--repo", sandbox.Home];
        }
        else
        {
            sandbox.SetEnvironmentVariable("HEARTH_REPO", sandbox.Home);
        }

        RunResult result = sandbox.Run(args);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"The repo given by {origin} has no hearth.jsonc: {Path.Combine(sandbox.Home, "hearth.jsonc")}", result.Error, StringComparison.Ordinal);
    }
}
