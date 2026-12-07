using System.Diagnostics;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class LinkReplacementTests
{
    [Fact]
    [Trait("AC", "AC10")]
    public void ImportThenApply_OverWindowsJunction_ReplacesItWithCopies()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Junctions exist only on Windows.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        Directory.CreateDirectory(Path.GetDirectoryName(nvimTarget)!);
        CreateJunction(nvimTarget, Path.Combine(sandbox.Repo, "nvim"));
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult import = sandbox.Run("import", "neovim", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, import.ExitCode);
        Assert.Equal(0, apply.ExitCode);
        Assert.False(new DirectoryInfo(nvimTarget).Attributes.HasFlag(FileAttributes.ReparsePoint));
        AssertCopies(sandbox, repoBefore);
        sandbox.AssertNoLinks();
    }

    [Fact]
    [Trait("AC", "AC10")]
    public void Apply_OverAReadOnlyWindowsJunction_ReplacesItAndLeavesTheTargetAttributes()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Junctions exist only on Windows.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        string linkTarget = Path.Combine(sandbox.Repo, "nvim");
        Directory.CreateDirectory(Path.GetDirectoryName(nvimTarget)!);
        CreateJunction(nvimTarget, linkTarget);
        try
        {
            File.SetAttributes(linkTarget, File.GetAttributes(linkTarget) | FileAttributes.ReadOnly);
            File.SetAttributes(nvimTarget, File.GetAttributes(nvimTarget) | FileAttributes.ReadOnly);
            FileAttributes linkTargetBefore = File.GetAttributes(linkTarget);
            Assert.True(File.GetAttributes(nvimTarget).HasFlag(FileAttributes.ReadOnly), $"junction attributes: {File.GetAttributes(nvimTarget)}");
            Assert.True(linkTargetBefore.HasFlag(FileAttributes.ReadOnly), $"junction target attributes: {linkTargetBefore}");
            Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

            RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

            Assert.Equal(string.Empty, apply.Error);
            Assert.Equal(0, apply.ExitCode);
            Assert.False(new DirectoryInfo(nvimTarget).Attributes.HasFlag(FileAttributes.ReparsePoint));
            Assert.Equal(linkTargetBefore, File.GetAttributes(linkTarget));
            AssertCopies(sandbox, repoBefore);
        }
        finally
        {
            RemoveLeftoverJunction(nvimTarget);
            File.SetAttributes(linkTarget, File.GetAttributes(linkTarget) & ~FileAttributes.ReadOnly);
        }
    }

    [Fact]
    [Trait("AC", "AC11")]
    public void ImportThenApply_OverLinuxSymlinks_ReplacesThemWithCopies()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case covers Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        string gitTarget = Path.Combine(sandbox.Home, ".gitignore");
        Directory.CreateDirectory(Path.GetDirectoryName(nvimTarget)!);
        Directory.CreateSymbolicLink(nvimTarget, Path.Combine(sandbox.Repo, "nvim"));
        File.CreateSymbolicLink(gitTarget, Path.Combine(sandbox.Repo, "git", "gitignore"));
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult import = sandbox.Run("import", "neovim", "git", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, import.ExitCode);
        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new DirectoryInfo(nvimTarget).LinkTarget);
        Assert.Null(new FileInfo(gitTarget).LinkTarget);
        AssertCopies(sandbox, repoBefore);
    }

    [Fact]
    public void ImportThenApply_OverLinksBelowTheTargetFolder_ReplacesThemWithCopies()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        Directory.CreateDirectory(nvimTarget);
        Directory.CreateSymbolicLink(Path.Combine(nvimTarget, "lua"), Path.Combine(sandbox.Repo, "nvim", "lua"));
        File.CreateSymbolicLink(Path.Combine(nvimTarget, "init.lua"), Path.Combine(sandbox.Repo, "nvim", "init.lua"));
        File.Copy(Path.Combine(sandbox.Repo, "git", "gitignore"), Path.Combine(sandbox.Home, ".gitignore"));
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult import = sandbox.Run("import", "--repo", sandbox.Repo);
        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, import.ExitCode);
        Assert.Equal(
            "Plan: 0 to add, 3 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 1 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(0, apply.ExitCode);
        AssertCopies(sandbox, repoBefore);
    }

    [Fact]
    public void Apply_WhenTargetFolderLinksOutsideTheRepo_ReplacesEveryTargetUnderItWithACopy()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string otherFolder = Path.Combine(sandbox.Root, "other", "nvim");
        Directory.CreateDirectory(otherFolder);
        File.WriteAllText(Path.Combine(otherFolder, "init.lua"), "-- old checkout\n");
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        Directory.CreateDirectory(Path.GetDirectoryName(nvimTarget)!);
        Directory.CreateSymbolicLink(nvimTarget, otherFolder);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new DirectoryInfo(nvimTarget).LinkTarget);
        Assert.Equal(File.ReadAllText(Path.Combine(sandbox.Repo, "nvim", "init.lua")), File.ReadAllText(Path.Combine(nvimTarget, "init.lua")));
        Assert.Equal("-- old checkout\n", File.ReadAllText(Path.Combine(otherFolder, "init.lua")));
        Assert.Equal(4, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_WhenAFolderAboveAFilePlacementIsALink_ReplacesTheLinkWithACopy()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        Directory.CreateDirectory(Path.GetDirectoryName(nvimTarget)!);
        Directory.CreateSymbolicLink(nvimTarget, Path.Combine(sandbox.Repo, "nvim"));
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [ { "source": "nvim/init.lua", "target": "{home}/.config/nvim/init.lua" } ],
              },
            }
            """);
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(
            "Plan: 0 to add, 1 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 0 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new DirectoryInfo(nvimTarget).LinkTarget);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(File.ReadAllBytes(Path.Combine(sandbox.Repo, "nvim", "init.lua")), File.ReadAllBytes(Path.Combine(nvimTarget, "init.lua")));
        Assert.Equal(1, sandbox.ReadStateEntryCount());
    }

    [Theory]
    [InlineData("plan")]
    [InlineData("import")]
    [InlineData("apply", "--force")]
    public void Run_WhenAFolderAboveTheTargetRootOutsideHomeIsALink_StopsAndNamesTheLink(params string[] command)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string linkedFolder = Path.Combine(sandbox.Root, "outside", "nvim");
        Directory.CreateDirectory(Path.GetDirectoryName(linkedFolder)!);
        Directory.CreateSymbolicLink(linkedFolder, Path.Combine(sandbox.Repo, "nvim"));
        sandbox.WriteManifest($$"""
            {
              "version": 1,
              "modules": {
                "neovim": [ { "source": "nvim/init.lua", "target": "{{linkedFolder}}/init.lua" } ],
              },
            }
            """);
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult run = sandbox.Run([.. command, "--repo", sandbox.Repo]);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains($"the folder {linkedFolder} is a link outside the home folder", run.Error, StringComparison.Ordinal);
        Assert.Equal(Path.Combine(sandbox.Repo, "nvim"), new DirectoryInfo(linkedFolder).LinkTarget);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.False(File.Exists(Path.Combine(sandbox.State, "state.json")));
    }

    [Fact]
    public void Apply_WhenTwoNestedLinkedFoldersSitAboveTheTargetRoot_ReplacesTheOuterLink()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string realConfig = Path.Combine(sandbox.Root, "real-config");
        string realNvim = Path.Combine(sandbox.Root, "real-nvim");
        Directory.CreateDirectory(realConfig);
        Directory.CreateDirectory(Path.Combine(realNvim, "lua"));
        File.WriteAllText(Path.Combine(realNvim, "lua", "old.lua"), "-- old\n");
        string configLink = Path.Combine(sandbox.Home, ".config");
        Directory.CreateSymbolicLink(configLink, realConfig);
        Directory.CreateSymbolicLink(Path.Combine(realConfig, "nvim"), realNvim);
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [ { "source": "nvim/lua", "target": "{home}/.config/nvim/lua" } ],
              },
            }
            """);
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(string.Empty, apply.Error);
        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new DirectoryInfo(configLink).LinkTarget);
        Assert.Equal(realNvim, new DirectoryInfo(Path.Combine(realConfig, "nvim")).LinkTarget);
        Assert.Equal(["old.lua"], Directory.EnumerateFiles(Path.Combine(realNvim, "lua")).Select(Path.GetFileName));
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(File.ReadAllBytes(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua")), File.ReadAllBytes(Path.Combine(configLink, "nvim", "lua", "options.lua")));
        sandbox.AssertNoLinks();
    }

    [Fact]
    public void Apply_WhenAFolderAboveADirectoryPlacementInsideHomeIsALink_ReplacesTheLinkWithCopies()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string realConfig = Path.Combine(sandbox.Root, "real-config");
        Directory.CreateDirectory(Path.Combine(realConfig, "nvim"));
        File.WriteAllText(Path.Combine(realConfig, "nvim", "init.lua"), "-- old\n");
        string configLink = Path.Combine(sandbox.Home, ".config");
        Directory.CreateSymbolicLink(configLink, realConfig);
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(
            "Plan: 1 to add, 3 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 0 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new DirectoryInfo(configLink).LinkTarget);
        Assert.Equal("-- old\n", File.ReadAllText(Path.Combine(realConfig, "nvim", "init.lua")));
        AssertCopies(sandbox, repoBefore);
    }

    [Fact]
    public void Apply_WhenTheTargetRootIsTheHomeFolderUnderALinkedFolder_WritesWithoutAnError()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string realParent = Path.Combine(sandbox.Root, "real-parent");
        Directory.CreateDirectory(Path.Combine(realParent, "home"));
        string linkedParent = Path.Combine(sandbox.Root, "linked-parent");
        Directory.CreateSymbolicLink(linkedParent, realParent);
        sandbox.SetEnvironmentVariable("HEARTH_HOME", Path.Combine(linkedParent, "home"));
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [ { "source": "nvim", "target": "{home}" } ],
              },
            }
            """);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(string.Empty, apply.Error);
        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(realParent, new DirectoryInfo(linkedParent).LinkTarget);
        Assert.Equal(File.ReadAllBytes(Path.Combine(sandbox.Repo, "nvim", "init.lua")), File.ReadAllBytes(Path.Combine(realParent, "home", "init.lua")));
    }

    [Fact]
    public void Apply_WhenATargetOutsideHomeEndsWithASeparatorAndIsALink_ReplacesTheLinkWithCopies()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string linkedFolder = Path.Combine(sandbox.Root, "outside", "nvim");
        Directory.CreateDirectory(Path.GetDirectoryName(linkedFolder)!);
        Directory.CreateSymbolicLink(linkedFolder, Path.Combine(sandbox.Repo, "nvim"));
        sandbox.WriteManifest($$"""
            {
              "version": 1,
              "modules": {
                "neovim": [ { "source": "nvim", "target": "{{linkedFolder}}/" } ],
              },
            }
            """);
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult apply = sandbox.Run("apply", "--force", "--repo", sandbox.Repo);

        Assert.Equal(string.Empty, apply.Error);
        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new DirectoryInfo(linkedFolder).LinkTarget);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(File.ReadAllBytes(Path.Combine(sandbox.Repo, "nvim", "init.lua")), File.ReadAllBytes(Path.Combine(linkedFolder, "init.lua")));
    }

    [Fact]
    public void Apply_AfterLinkedFolderLeavesTheManifest_DropsItFromStateAndTouchesNothing()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        Directory.Delete(nvimTarget, recursive: true);
        Directory.CreateSymbolicLink(nvimTarget, Path.Combine(sandbox.Repo, "nvim"));
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ],
              },
            }
            """);
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);
        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Contains("  - delete     " + Sandbox.HomePath(".config", "nvim", "init.lua"), plan.Output, StringComparison.Ordinal);
        Assert.Contains("removed from the repo; under a linked folder, so apply only drops it from State", plan.Output, StringComparison.Ordinal);
        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(Path.Combine(sandbox.Repo, "nvim"), new DirectoryInfo(nvimTarget).LinkTarget);
        Assert.Equal(1, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Plan_AfterLinkedFolderLeavesTheManifestAndAFileChanges_NotesTheConflictIsUnderALinkedFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        Directory.Delete(nvimTarget, recursive: true);
        Directory.CreateSymbolicLink(nvimTarget, Path.Combine(sandbox.Repo, "nvim"));
        sandbox.WriteManifest("""{ "version": 1, "modules": {} }""");
        File.AppendAllText(Path.Combine(sandbox.Repo, "nvim", "init.lua"), "vim.o.wrap = false\n");

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(3, plan.ExitCode);
        Assert.Contains("  x conflict   " + Sandbox.HomePath(".config", "nvim", "init.lua"), plan.Output, StringComparison.Ordinal);
        Assert.Contains(
            "changed in the repo and on this machine; under a linked folder, so `hearth apply --force` only drops it from State",
            plan.Output,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_AfterFilePlacementUnderLinkedFolderLeavesTheManifest_KeepsTheRepoFile()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string nvimTarget = Path.Combine(sandbox.Home, ".config", "nvim");
        Directory.CreateDirectory(nvimTarget);
        File.Copy(Path.Combine(sandbox.Repo, "nvim", "init.lua"), Path.Combine(nvimTarget, "init.lua"));
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [ { "source": "nvim/init.lua", "target": "{home}/.config/nvim/init.lua" } ],
              },
            }
            """);
        Assert.Equal(0, sandbox.Run("import", "--repo", sandbox.Repo).ExitCode);
        Assert.Equal(1, sandbox.ReadStateEntryCount());
        Directory.Delete(nvimTarget, recursive: true);
        Directory.CreateSymbolicLink(nvimTarget, Path.Combine(sandbox.Repo, "nvim"));
        sandbox.WriteManifest("""{ "version": 1, "modules": {} }""");
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(0, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_WhenTheHomeFolderIsALink_StillDeletesAStaleTarget()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        string realHome = Path.Combine(sandbox.Root, "real-home");
        Directory.CreateDirectory(realHome);
        Directory.Delete(sandbox.Home);
        Directory.CreateSymbolicLink(sandbox.Home, realHome);
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(File.Exists(Path.Combine(realHome, ".config", "nvim", "lua", "options.lua")));
        Assert.Equal(3, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void Apply_AfterPlacementOutsideHomeUnderLinkedFolderLeavesTheManifest_KeepsTheRepoFile()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses Linux symlinks.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string linkedFolder = Path.Combine(sandbox.Root, "outside", "nvim");
        Directory.CreateDirectory(linkedFolder);
        File.Copy(Path.Combine(sandbox.Repo, "nvim", "init.lua"), Path.Combine(linkedFolder, "init.lua"));
        sandbox.WriteManifest($$"""
            {
              "version": 1,
              "modules": {
                "neovim": [ { "source": "nvim/init.lua", "target": "{{linkedFolder}}/init.lua" } ],
              },
            }
            """);
        Assert.Equal(0, sandbox.Run("import", "--repo", sandbox.Repo).ExitCode);
        Assert.Equal(1, sandbox.ReadStateEntryCount());
        Directory.Delete(linkedFolder, recursive: true);
        Directory.CreateSymbolicLink(linkedFolder, Path.Combine(sandbox.Repo, "nvim"));
        sandbox.WriteManifest("""{ "version": 1, "modules": {} }""");
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(0, sandbox.ReadStateEntryCount());
    }

    private static void AssertCopies(Sandbox sandbox, Dictionary<string, byte[]> repoBefore)
    {
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        foreach ((string source, string target) in sandbox.StandardFixtureFiles())
        {
            Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(target));
        }

        sandbox.AssertNoLinks();
    }

    private static void RemoveLeftoverJunction(string path)
    {
        DirectoryInfo folder = new(path);
        if (folder.Exists && folder.LinkTarget is not null)
        {
            folder.Attributes &= ~FileAttributes.ReadOnly;
            folder.Delete();
        }
    }

    private static void CreateJunction(string link, string target)
    {
        using Process process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"mklink /J failed: {process.StandardError.ReadToEnd()}");
    }
}
