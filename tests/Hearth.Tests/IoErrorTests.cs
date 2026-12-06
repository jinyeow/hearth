using Hearth.Tests.Support;

namespace Hearth.Tests;

public class IoErrorTests
{
    [Fact]
    public void Apply_WhenATargetFolderIsAFile_FailsWithAnError()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "{home}/blocker/.gitignore" } ] } }
            """);
        File.WriteAllText(Path.Combine(sandbox.Home, "blocker"), "a file\n");

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(1, apply.ExitCode);
        Assert.StartsWith("error: ", apply.Error, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(sandbox.Home, "blocker"), apply.Error, StringComparison.Ordinal);
    }
}
