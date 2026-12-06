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
}
