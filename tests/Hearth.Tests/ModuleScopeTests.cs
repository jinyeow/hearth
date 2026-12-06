using Hearth.Tests.Support;

namespace Hearth.Tests;

public class ModuleScopeTests
{
    [Fact]
    public void Plan_WithModuleName_ListsOnlyThatModule()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();

        RunResult result = sandbox.Run("plan", "git", "--repo", sandbox.Repo);

        Assert.Equal(2, result.ExitCode);
        Assert.DoesNotContain("neovim", result.Output, StringComparison.Ordinal);
        Assert.Equal(
            "Plan: 1 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 0 unchanged.",
            Sandbox.LastLine(result.Output));
    }

    [Fact]
    public void Plan_WithUnknownModule_FailsAndNamesTheDeclaredModules()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();

        RunResult result = sandbox.Run("plan", "zsh", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("no module named 'zsh'. The Manifest declares: git, neovim.", result.Error, StringComparison.Ordinal);
    }
}
