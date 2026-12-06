using Hearth.Tests.Support;

namespace Hearth.Tests;

public class RepoSwitchTests
{
    [Fact]
    public void Apply_FromAnotherRepo_WarnsOnceAndRecordsTheNewRepo()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string otherRepo = Path.Combine(sandbox.Root, "other");
        Directory.CreateDirectory(Path.Combine(otherRepo, "git"));
        File.WriteAllText(Path.Combine(otherRepo, "git", "gitignore"), "*.log\n");
        File.WriteAllText(Path.Combine(otherRepo, "hearth.jsonc"), """
            { "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ] } }
            """);

        RunResult apply = sandbox.Run("apply", "--repo", otherRepo);
        RunResult plan = sandbox.Run("plan", "--repo", otherRepo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(
            $"warning: the State was written from the repo {sandbox.Repo}. This run uses {otherRepo}.",
            apply.Error.TrimEnd());
        Assert.Equal(0, plan.ExitCode);
        Assert.Empty(plan.Error);
    }
}
