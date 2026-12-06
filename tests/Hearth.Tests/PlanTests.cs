using Hearth.Tests.Support;

namespace Hearth.Tests;

public class PlanTests
{
    [Fact]
    [Trait("AC", "AC1")]
    public void Plan_OnEmptyMachine_ListsOneAddPerFileUnderItsModule()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(2, result.ExitCode);
        string[] expected =
        [
            "git",
            "  + add        " + Sandbox.HomePath(".gitignore"),
            "neovim",
            "  + add        " + Sandbox.HomePath(".config", "nvim", "init.lua"),
            "  + add        " + Sandbox.HomePath(".config", "nvim", "lua", "keymaps.lua"),
            "  + add        " + Sandbox.HomePath(".config", "nvim", "lua", "options.lua"),
            string.Empty,
            "Plan: 4 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 0 unchanged.",
        ];
        string[] lines = result.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        Assert.Equal(expected, lines[^expected.Length..]);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
    }
}
