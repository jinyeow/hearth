using Hearth.Tests.Support;

namespace Hearth.Tests;

public class OnlyIfParentExistsTests
{
    private const string Manifest = """
        {
          "version": 1,
          "modules": {
            "terminal": [
              { "source": "terminal/settings.json", "target": "{home}/LocalState/settings.json", "onlyIfParentExists": true },
            ],
          },
        }
        """;

    [Fact]
    public void Plan_WhenTheParentIsMissing_ListsTheTargetAsSkippedAndCreatesNothing()
    {
        using Sandbox sandbox = WriteFixture();

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, result.ExitCode);
        string[] expected =
        [
            "terminal",
            "  ? skip       " + Sandbox.HomePath("LocalState", "settings.json") + "  the parent folder does not exist",
            string.Empty,
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 1 skipped, 0 unchanged.",
        ];
        string[] lines = result.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        Assert.Equal(expected, lines[^expected.Length..]);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
    }

    [Fact]
    public void Apply_WhenTheParentIsMissing_WritesNothingAndCreatesNoFolder()
    {
        using Sandbox sandbox = WriteFixture();

        RunResult result = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
        Assert.False(File.Exists(Path.Combine(sandbox.State, "state.json")));
    }

    [Fact]
    public void Apply_WhenTheParentExists_WritesTheTarget()
    {
        using Sandbox sandbox = WriteFixture();
        Directory.CreateDirectory(Path.Combine(sandbox.Home, "LocalState"));

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(2, plan.ExitCode);
        Assert.Contains("  + add        " + Sandbox.HomePath("LocalState", "settings.json"), plan.Output, StringComparison.Ordinal);
        Assert.Equal(0, apply.ExitCode);
        Assert.Equal("{}\n", File.ReadAllText(Path.Combine(sandbox.Home, "LocalState", "settings.json")));
        Assert.Equal(1, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Plan_WithAFolderSourceWhoseTargetParentIsMissing_SkipsEveryFileUnderIt()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("nvim/init.lua", "-- init\n");
        sandbox.WriteRepoFile("nvim/lua/options.lua", "-- options\n");
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [
                  { "source": "nvim", "target": "{home}/.config/nvim", "onlyIfParentExists": true },
                ],
              },
            }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 2 skipped, 0 unchanged.", Sandbox.LastLine(result.Output));
    }

    [Fact]
    public void Plan_WithOnlyIfParentExistsFalse_CreatesTheParentOnApplyAsToday()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("terminal/settings.json", "{}\n");
        sandbox.WriteManifest(Manifest.Replace("\"onlyIfParentExists\": true", "\"onlyIfParentExists\": false", StringComparison.Ordinal));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.True(File.Exists(Path.Combine(sandbox.Home, "LocalState", "settings.json")));
    }

    private static Sandbox WriteFixture()
    {
        Sandbox sandbox = new();
        sandbox.WriteRepoFile("terminal/settings.json", "{}\n");
        sandbox.WriteManifest(Manifest);
        return sandbox;
    }
}
