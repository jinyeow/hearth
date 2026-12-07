using Hearth.Tests.Support;

namespace Hearth.Tests;

public class ForceTests
{
    private const string EditedTarget = "*.log\n*.bak\n";

    [Fact]
    [Trait("AC", "AC7")]
    public void ApplyForce_OnConflictOrUnmanagedTarget_MakesTheRepoWinAndBacksUpOnlyWhenAsked()
    {
        using Sandbox forced = ArrangeConflict();
        using Sandbox backedUp = ArrangeConflict();
        using Sandbox unmanaged = new();
        unmanaged.WriteStandardFixture();
        File.WriteAllText(Path.Combine(unmanaged.Home, ".gitignore"), EditedTarget);
        Assert.Equal(3, unmanaged.Run("apply", "--repo", unmanaged.Repo).ExitCode);
        Assert.Equal(3, unmanaged.ReadStateEntryCount());

        RunResult force = forced.Run("apply", "--force", "--repo", forced.Repo);
        RunResult forceBackup = backedUp.Run("apply", "--force", "--backup", "--repo", backedUp.Repo);
        RunResult forceUnmanaged = unmanaged.Run("apply", "--force", "--repo", unmanaged.Repo);

        Assert.Equal(0, force.ExitCode);
        AssertTargetMatchesSource(forced);
        Assert.False(Directory.Exists(Path.Combine(forced.State, "backups")));
        Assert.Equal(0, forceBackup.ExitCode);
        AssertTargetMatchesSource(backedUp);
        string backup = Assert.Single(Directory.EnumerateFiles(Path.Combine(backedUp.State, "backups"), "*", SearchOption.AllDirectories));
        Assert.Equal(EditedTarget, File.ReadAllText(backup));
        Assert.Equal(0, forceUnmanaged.ExitCode);
        AssertTargetMatchesSource(unmanaged);
        Assert.Equal(4, unmanaged.ReadStateEntryCount());
        forced.AssertNoLinks();
        backedUp.AssertNoLinks();
        unmanaged.AssertNoLinks();
    }

    [Fact]
    public void ApplyForce_OnEditedTargetOfRemovedPlacement_DeletesIt()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "git", "gitignore"));
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "git": [],
                "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ],
              },
            }
            """);
        string target = Path.Combine(sandbox.Home, ".gitignore");
        File.WriteAllText(target, EditedTarget);

        RunResult apply = sandbox.Run("apply", "--force", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.False(File.Exists(target));
        Assert.Equal(3, sandbox.ReadStateEntryCount());
    }

    [Fact]
    public void ApplyBackup_WithoutForce_BacksUpEachReplacedOrDeletedTarget()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));

        RunResult apply = sandbox.Run("apply", "--backup", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        string[] backups = Directory.EnumerateFiles(Path.Combine(sandbox.State, "backups"), "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(["*.log\n", "vim.o.number = true\n"], backups);
    }

    [Fact]
    public void ApplyBackup_WhenADeletedTargetIsADanglingLink_DeletesItWithoutABackup()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "This case uses a dangling Linux symlink.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "options.lua"));
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "lua", "options.lua");
        File.Delete(target);
        File.CreateSymbolicLink(target, Path.Combine(sandbox.Root, "missing.lua"));

        RunResult apply = sandbox.Run("apply", "--backup", "--repo", sandbox.Repo);

        Assert.Equal(string.Empty, apply.Error);
        Assert.Equal(0, apply.ExitCode);
        Assert.Null(new FileInfo(target).LinkTarget);
        string backup = Assert.Single(Directory.EnumerateFiles(Path.Combine(sandbox.State, "backups"), "*", SearchOption.AllDirectories));
        Assert.Equal("*.log\n", File.ReadAllText(backup));
    }

    [Fact]
    public void ApplyBackup_OnWindows_KeepsACopyOfADevicePathTarget()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Device paths exist only on Windows.");
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "git": [ { "source": "git/gitignore", "target": "\\\\?\\{home}\\.gitignore" } ] } }
            """);
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");

        RunResult apply = sandbox.Run("apply", "--backup", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal("*.log\n*.tmp\n", File.ReadAllText(Path.Combine(sandbox.Home, ".gitignore")));
        string backup = Assert.Single(Directory.EnumerateFiles(Path.Combine(sandbox.State, "backups"), "*", SearchOption.AllDirectories));
        Assert.Equal("*.log\n", File.ReadAllText(backup));
    }

    private static Sandbox ArrangeConflict()
    {
        Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n*.tmp\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), EditedTarget);
        return sandbox;
    }

    private static void AssertTargetMatchesSource(Sandbox sandbox)
    {
        Assert.Equal(
            File.ReadAllBytes(Path.Combine(sandbox.Repo, "git", "gitignore")),
            File.ReadAllBytes(Path.Combine(sandbox.Home, ".gitignore")));
    }
}
