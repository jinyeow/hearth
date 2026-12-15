using System.Text.Json.Nodes;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class StaleDeleteTests
{
    [Fact]
    [Trait("AC", "AC4")]
    public void Apply_AfterSourceFileRemoved_DeletesItsTargetAndKeepsUserFiles()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string userFile = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "mine.lua");
        File.WriteAllText(userFile, "-- mine\n");

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(2, plan.ExitCode);
        Assert.Contains(
            "  - delete     " + Sandbox.HomePath(".config", "nvim", "lua", "options.lua") + "  removed from the repo",
            plan.Output,
            StringComparison.Ordinal);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 1 to delete, 0 unmanaged, 0 drift, 0 conflict, 3 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(0, apply.ExitCode);
        Assert.False(File.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua")));
        Assert.Equal("-- mine\n", File.ReadAllText(userFile));
        Assert.Equal(3, sandbox.ReadStateEntryCount());
        sandbox.AssertNoLinks();
    }

    [Fact]
    public void Apply_WhenAStaleTargetIsADanglingLink_DeletesTheLinkAndDropsTheEntry()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.Delete(target);
        File.CreateSymbolicLink(target, Path.Combine(sandbox.Root, "missing.lua"));

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(string.Empty, plan.Error);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 1 to delete, 0 unmanaged, 0 drift, 0 conflict, 3 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(string.Empty, apply.Error);
        Assert.Equal(0, apply.ExitCode);
        Assert.False(Path.Exists(target) || new FileInfo(target).LinkTarget is not null);
        Assert.Equal(3, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_WhenAStaleTargetIsAReadableLinkThroughALinkedFolder_ReportsConflictAndKeepsTheLink()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string deep = Path.Combine(sandbox.Root, "deep", "a");
        Directory.CreateDirectory(Path.Combine(deep, "real"));
        Directory.CreateDirectory(Path.Combine(deep, "other"));
        File.WriteAllText(Path.Combine(deep, "other", "content"), "-- edited here\n");
        Directory.CreateSymbolicLink(Path.Combine(sandbox.Root, "linked"), Path.Combine("deep", "a", "real"));
        File.CreateSymbolicLink(Path.Combine(deep, "real", "options.lua"), Path.Combine("..", "other", "content"));
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.Delete(target);
        File.CreateSymbolicLink(target, Path.Combine(sandbox.Root, "linked", "options.lua"));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(3, apply.ExitCode);
        Assert.Contains(
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 1 conflict, 3 unchanged.",
            apply.Output);
        Assert.Equal("-- edited here\n", File.ReadAllText(target));
        Assert.Equal(4, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_AfterSourceFileRemovedAndTargetEdited_ReportsConflictAndKeepsTarget()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.WriteAllText(target, "-- edited here\n");

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(3, apply.ExitCode);
        Assert.Contains("  x conflict   " + Sandbox.HomePath(".config", "nvim", "lua", "options.lua"), apply.Output, StringComparison.Ordinal);
        Assert.Equal("-- edited here\n", File.ReadAllText(target));
        Assert.Equal(4, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_AfterNestedSourceFolderRemoved_RemovesTheEmptiedFoldersUpToTheTargetRoot()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string extra = Path.Combine(sandbox.Repo, "nvim", "lua", "plugins", "extra");
        Directory.CreateDirectory(extra);
        File.WriteAllText(Path.Combine(extra, "x.lua"), "-- x\n");
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        Directory.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "plugins"), recursive: true);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua", "plugins")));
        Assert.True(File.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua")));
    }

    [Fact]
    public void Apply_AfterEverySourceFileInASubfolderRemoved_RemovesThatSubfolder()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "keymaps.lua"));
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua")));
        Assert.True(File.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "init.lua")));
    }

    [Fact]
    public void Apply_AfterStaleDeleteInAFolderThatHoldsAUserFile_KeepsTheFolder()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string mine = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "mine", "empty");
        Directory.CreateDirectory(mine);
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "keymaps.lua"));
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.True(Directory.Exists(mine));
    }

    [Fact]
    public void Apply_AfterFilePlacementRemoved_RemovesNoFolder()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string manifest = Path.Combine(sandbox.Repo, "hearth.jsonc");
        string original = File.ReadAllText(manifest);
        Directory.CreateDirectory(Path.Combine(sandbox.Repo, "tool"));
        File.WriteAllText(Path.Combine(sandbox.Repo, "tool", "config"), "x\n");
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "tool": [
                  { "source": "tool/config", "target": "{home}/.tool/deep/config" },
                ],
              },
            }
            """);
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        File.WriteAllText(manifest, original);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(File.Exists(Path.Combine(sandbox.Home, ".tool", "deep", "config")));
        Assert.True(Directory.Exists(Path.Combine(sandbox.Home, ".tool", "deep")));
    }

    [Fact]
    public void RemoveEmptyFolders_WhenTheTargetRootIsEmpty_KeepsTheTargetRoot()
    {
        using Sandbox sandbox = new();
        string root = Path.Combine(sandbox.Home, ".config", "tool");
        string deleted = Path.Combine(root, "a", "b", "f");
        Directory.CreateDirectory(Path.GetDirectoryName(deleted)!);

        TargetWriter.RemoveEmptyFolders(deleted, root, OperatingSystem.IsWindows() ? HostOs.Windows : HostOs.Linux);

        Assert.False(Directory.Exists(Path.Combine(root, "a")));
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public void Apply_AfterFolderPlacementRemovedFromTheManifest_RemovesTheEmptiedFoldersAndKeepsTheTargetRoot()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        WriteGitOnlyManifest(sandbox);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua")));
        Assert.True(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim")));
    }

    [Fact]
    public void Apply_AfterFilePlacementInsideAFolderPlacementRemoved_RemovesNoFolder()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.WriteRepoFile("extra/x.lua", "-- x\n");
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [
                  { "source": "nvim", "target": "{home}/.config/nvim" },
                  { "source": "extra/x.lua", "target": "{home}/.config/nvim/after/plugin/x.lua" },
                ],
              },
            }
            """);
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [
                  { "source": "nvim", "target": "{home}/.config/nvim" },
                ],
              },
            }
            """);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(File.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "after", "plugin", "x.lua")));
        Assert.True(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "after", "plugin")));
    }

    [Fact]
    public void Apply_WhenStaleTargetsWereAlreadyDeleted_RemovesTheEmptiedFolders()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        foreach (string name in new[] { "keymaps.lua", "options.lua" })
        {
            File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", name));
            File.Delete(Path.Combine(sandbox.Home, ".config", "nvim", "lua", name));
        }

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua")));
        Assert.Equal(2, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_WithAStateWrittenBeforeTargetRootsWereRecorded_RecordsThemForLaterStaleDeletes()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string statePath = Path.Combine(sandbox.State, "state.json");
        JsonNode state = JsonNode.Parse(File.ReadAllText(statePath))!;
        foreach (JsonNode? entry in state["entries"]!.AsArray())
        {
            entry!.AsObject().Remove("targetRoot");
        }

        File.WriteAllText(statePath, state.ToJsonString());
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        WriteGitOnlyManifest(sandbox);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua")));
        Assert.True(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim")));
    }

    [Fact]
    public void Apply_WhenAnEmptiedStaleFolderIsALink_KeepsTheLink()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string lua = Path.Combine(sandbox.Home, ".config", "nvim", "lua");
        string elsewhere = Path.Combine(sandbox.Root, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        Directory.Delete(lua, recursive: true);
        Directory.CreateSymbolicLink(lua, elsewhere);
        WriteGitOnlyManifest(sandbox);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.NotNull(new DirectoryInfo(lua).LinkTarget);
        Assert.True(Directory.Exists(elsewhere));
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative")]
    [InlineData("{root}/elsewhere")]
    public void Apply_WhenTheRecordedTargetRootDoesNotHoldTheTarget_RemovesNoFolder(string targetRoot)
    {
        using Sandbox sandbox = new();
        targetRoot = targetRoot.Replace("{root}", sandbox.Root, StringComparison.Ordinal);
        sandbox.ApplyStandardFixture();
        string statePath = Path.Combine(sandbox.State, "state.json");
        JsonNode state = JsonNode.Parse(File.ReadAllText(statePath))!;
        foreach (JsonNode? entry in state["entries"]!.AsArray())
        {
            entry!["targetRoot"] = targetRoot;
        }

        File.WriteAllText(statePath, state.ToJsonString());
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "keymaps.lua"));
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.True(Directory.Exists(Path.Combine(sandbox.Home, ".config", "nvim", "lua")));
    }

    private static void WriteGitOnlyManifest(Sandbox sandbox)
    {
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "git": [
                  { "source": "git/gitignore", "target": "{home}/.gitignore" },
                ],
              },
            }
            """);
    }
}
