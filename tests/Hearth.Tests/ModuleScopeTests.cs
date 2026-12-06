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
    public void Apply_WithModuleName_DoesNotReadTargetsOfOtherModules()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses a dangling Linux symlink as a target that cannot be read.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string unreadable = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.Delete(unreadable);
        File.CreateSymbolicLink(unreadable, Path.Combine(sandbox.Root, "missing.lua"));
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");

        RunResult apply = sandbox.Run("apply", "git", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal("*.log\n*.tmp\n", File.ReadAllText(Path.Combine(sandbox.Home, ".gitignore")));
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
