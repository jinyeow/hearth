using System.Runtime.Versioning;
using System.Text.Json;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class CaptureTests
{
    private const string SharedContent = "*.tmp\n";

    private const string SharedHash = "cd626bd30aa3875cc7c01d50050e4f88e84d4691457209871f27494ffd5f4ab4";

    private const string EditedHash = "0f1940279fd6c4e0f712112cd5e3be8a14c3187bcc2a99217e4d51e46827da7a";

    [Fact]
    [Trait("AC", "Capture-AC1")]
    public void Capture_WithADriftedTarget_CopiesItToTheSource()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string source = Path.Combine(sandbox.Repo, "nvim", "init.lua");
        string target = Path.Combine(sandbox.Home, ".config", "nvim", "init.lua");
        File.WriteAllText(target, "require('edited')\n");

        RunResult capture = sandbox.Run("capture", "--repo", sandbox.Repo);
        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, capture.ExitCode);
        Assert.Equal(
            $"captured {Sandbox.HomePath(".config", "nvim", "init.lua")} into nvim/init.lua (module neovim)\nCapture: 1 captured.\n",
            capture.Output.ReplaceLineEndings("\n"));
        Assert.Equal("require('edited')\n", File.ReadAllText(source));
        Assert.Equal(EditedHash, RecordedHash(sandbox, target));
        Assert.Equal("require('edited')\n", File.ReadAllText(Path.Combine(sandbox.State, "content", EditedHash)));
        Assert.Equal(0, plan.ExitCode);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 4 unchanged.",
            Sandbox.LastLine(plan.Output));
    }

    [Fact]
    [Trait("AC", "Capture-AC2")]
    [UnsupportedOSPlatform("windows")]
    public void Capture_OnLinux_GivesTheSourceTheTargetMode()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Unix file modes apply on Linux.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string source = Path.Combine(sandbox.Repo, "git", "gitignore");
        string target = Path.Combine(sandbox.Home, ".gitignore");
        UnixFileMode executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
        File.SetUnixFileMode(source, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        File.WriteAllText(target, "*.log\n*.bak\n");
        File.SetUnixFileMode(target, executable);

        RunResult capture = sandbox.Run("capture", "--repo", sandbox.Repo);

        Assert.Equal(0, capture.ExitCode);
        Assert.Equal(executable, File.GetUnixFileMode(source));
        Assert.Equal("*.log\n*.bak\n", File.ReadAllText(source));
    }

    [Fact]
    [Trait("AC", "Capture-AC3")]
    public void Capture_WithOneDriftedFileUnderAFolderPlacement_ChangesOnlyThatSourceFile()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        Dictionary<string, byte[]> before = sandbox.SnapshotRepo();
        string keymaps = Path.Combine("nvim", "lua", "keymaps.lua");
        File.WriteAllText(Path.Combine(sandbox.Home, ".config", "nvim", "lua", "keymaps.lua"), "-- edited keymaps\n");

        RunResult capture = sandbox.Run("capture", "--repo", sandbox.Repo);

        Assert.Equal(0, capture.ExitCode);
        Dictionary<string, byte[]> after = sandbox.SnapshotRepo();
        Assert.Equal("-- edited keymaps\n", File.ReadAllText(Path.Combine(sandbox.Repo, keymaps)));
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        Assert.All(before.Where(file => file.Key != keymaps), file => Assert.Equal(file.Value, after[file.Key]));
    }

    [Fact]
    [Trait("AC", "Capture-AC6")]
    public void Capture_WithAModuleName_CapturesOnlyThatModule()
    {
        using Sandbox named = new();
        using Sandbox all = new();
        foreach (Sandbox sandbox in new[] { named, all })
        {
            sandbox.ApplyStandardFixture();
            File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.bak\n");
            File.WriteAllText(Path.Combine(sandbox.Home, ".config", "nvim", "init.lua"), "-- edited\n");
        }

        RunResult captureGit = named.Run("capture", "git", "--repo", named.Repo);
        RunResult captureAll = all.Run("capture", "--repo", all.Repo);

        Assert.Equal(0, captureGit.ExitCode);
        Assert.Equal("*.bak\n", File.ReadAllText(Path.Combine(named.Repo, "git", "gitignore")));
        Assert.Equal("require('options')\n", File.ReadAllText(Path.Combine(named.Repo, "nvim", "init.lua")));
        Assert.Equal(0, captureAll.ExitCode);
        Assert.Equal("*.bak\n", File.ReadAllText(Path.Combine(all.Repo, "git", "gitignore")));
        Assert.Equal("-- edited\n", File.ReadAllText(Path.Combine(all.Repo, "nvim", "init.lua")));
    }

    [Fact]
    [Trait("AC", "Capture-AC4")]
    public void Capture_WithAConflict_StopsBeforeAnyWrite()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.WriteAllText(Path.Combine(sandbox.Repo, "git", "gitignore"), "*.log\n*.repo\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.log\n*.machine\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".config", "nvim", "init.lua"), "-- edited\n");
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();
        Dictionary<string, byte[]> homeBefore = SnapshotHome(sandbox);
        byte[] stateBefore = File.ReadAllBytes(Path.Combine(sandbox.State, "state.json"));

        RunResult capture = sandbox.Run("capture", "--repo", sandbox.Repo);

        string[] lines = capture.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        Assert.Equal(3, capture.ExitCode);
        Assert.Equal("git", lines[0]);
        Assert.StartsWith($"  x conflict   {Sandbox.HomePath(".gitignore")}", lines[1], StringComparison.Ordinal);
        Assert.EndsWith("changed in the repo and on this machine", lines[1], StringComparison.Ordinal);
        Assert.Equal("Capture is blocked by 1 conflict. `hearth capture --force` makes this machine win.", lines[^1]);
        Assert.Equal(3, lines.Length);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(homeBefore, SnapshotHome(sandbox));
        Assert.Equal(stateBefore, File.ReadAllBytes(Path.Combine(sandbox.State, "state.json")));
    }

    [Theory]
    [Trait("AC", "Capture-AC5")]
    [Trait("AC", "Capture-AC10")]
    [InlineData("--force")]
    [InlineData("-f")]
    public void Capture_WithForceAndAConflict_MakesThisMachineWin(string force)
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.WriteAllText(Path.Combine(sandbox.Repo, "git", "gitignore"), "*.log\n*.repo\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.log\n*.machine\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".config", "nvim", "init.lua"), "-- edited\n");

        RunResult capture = sandbox.Run("capture", force, "--repo", sandbox.Repo);
        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        string[] lines = capture.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        Assert.Equal(0, capture.ExitCode);
        Assert.Equal(
            [
                $"captured {Sandbox.HomePath(".gitignore")} into git/gitignore (module git)",
                $"captured {Sandbox.HomePath(".config", "nvim", "init.lua")} into nvim/init.lua (module neovim)",
                "Capture: 2 captured.",
            ],
            lines);
        Assert.Equal("*.log\n*.machine\n", File.ReadAllText(Path.Combine(sandbox.Repo, "git", "gitignore")));
        Assert.Equal("-- edited\n", File.ReadAllText(Path.Combine(sandbox.Repo, "nvim", "init.lua")));
        Assert.Equal(0, plan.ExitCode);
    }

    [Fact]
    [Trait("AC", "Capture-AC5")]
    public void Capture_WithForceAndAConflictWhosePlacementWasRemoved_LeavesTheRepoAlone()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "keymaps.lua"));
        File.WriteAllText(Path.Combine(sandbox.Home, ".config", "nvim", "lua", "keymaps.lua"), "-- edited after removal\n");
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();

        RunResult capture = sandbox.Run("capture", "--force", "--repo", sandbox.Repo);

        Assert.Equal(0, capture.ExitCode);
        Assert.Equal("Capture: 0 captured.\n", capture.Output.ReplaceLineEndings("\n"));
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
    }

    [Fact]
    [Trait("AC", "Capture-AC7")]
    public void Capture_WithNoDrift_LeavesEveryOtherPlanEntryAlone()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.Delete(Path.Combine(sandbox.Home, ".gitignore"));
        File.WriteAllText(Path.Combine(sandbox.Repo, "nvim", "init.lua"), "-- changed in the repo\n");
        File.Delete(Path.Combine(sandbox.Repo, "nvim", "lua", "keymaps.lua"));
        File.WriteAllText(Path.Combine(sandbox.Home, ".config", "nvim", "lua", "keymaps.lua"), "-- edited after removal\n");
        sandbox.WriteRepoFile("extra/extra.conf", "repo\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".extra.conf"), "machine\n");
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "git": [ { "source": "git/gitignore", "target": "{home}/.gitignore" } ],
                "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ],
                "extra": [ { "source": "extra/extra.conf", "target": "{home}/.extra.conf" } ],
              },
            }
            """);
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();
        Dictionary<string, byte[]> homeBefore = SnapshotHome(sandbox);

        RunResult capture = sandbox.Run("capture", "--repo", sandbox.Repo);

        Assert.Equal(0, capture.ExitCode);
        Assert.Equal("Capture: 0 captured.\n", capture.Output.ReplaceLineEndings("\n"));
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(homeBefore, SnapshotHome(sandbox));
    }

    [Theory]
    [Trait("AC", "Capture-AC11")]
    [InlineData("git/gitignore", false)]
    [InlineData("git/alias", false)]
    [InlineData("git/gitignore", true)]
    public void Capture_WithTwoTargetsHoldingDifferentContentForOneRepoFile_StopsBeforeAnyWrite(string secondSource, bool force)
    {
        using Sandbox sandbox = new();
        WriteTwoTargetsForOneRepoFile(sandbox, secondSource);
        File.WriteAllText(Path.Combine(sandbox.Home, ".a"), "*.log\n*.a\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".b"), "*.log\n*.b\n");
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();
        Dictionary<string, byte[]> homeBefore = SnapshotHome(sandbox);
        byte[] stateBefore = File.ReadAllBytes(Path.Combine(sandbox.State, "state.json"));

        RunResult capture = force
            ? sandbox.Run("capture", "--force", "--repo", sandbox.Repo)
            : sandbox.Run("capture", "--repo", sandbox.Repo);

        Assert.Equal(3, capture.ExitCode);
        Assert.Equal(
            $"Capture is blocked: {Sandbox.HomePath(".a")} and {Sandbox.HomePath(".b")} hold different content for git/gitignore.",
            Sandbox.LastLine(capture.Output));
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(homeBefore, SnapshotHome(sandbox));
        Assert.Equal(stateBefore, File.ReadAllBytes(Path.Combine(sandbox.State, "state.json")));
    }

    [Fact]
    [Trait("AC", "Capture-AC11")]
    public void Capture_WithTwoTargetsHoldingTheSameContentForOneRepoFile_CapturesIt()
    {
        using Sandbox sandbox = new();
        WriteTwoTargetsForOneRepoFile(sandbox, "git/alias");
        File.WriteAllText(Path.Combine(sandbox.Home, ".a"), "*.log\n*.both\n");
        File.WriteAllText(Path.Combine(sandbox.Home, ".b"), "*.log\n*.both\n");

        RunResult capture = sandbox.Run("capture", "--repo", sandbox.Repo);

        Assert.Equal(0, capture.ExitCode);
        Assert.Equal("Capture: 2 captured.", Sandbox.LastLine(capture.Output));
        Assert.Equal("*.log\n*.both\n", File.ReadAllText(Path.Combine(sandbox.Repo, "git", "gitignore")));
        Assert.Equal("gitignore", new FileInfo(Path.Combine(sandbox.Repo, "git", "alias")).LinkTarget);
    }

    [Fact]
    [Trait("AC", "Capture-AC9")]
    public void Capture_WhileAnotherRunHoldsTheStateLock_FailsAndWritesNothing()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.bak\n");
        Dictionary<string, byte[]> repoBefore = sandbox.SnapshotRepo();
        byte[] stateBefore = File.ReadAllBytes(Path.Combine(sandbox.State, "state.json"));
        string lockPath = Path.Combine(sandbox.State, "hearth.lock");
        using FileStream held = new(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        RunResult capture = sandbox.Run("capture", "--repo", sandbox.Repo);

        Assert.Equal(1, capture.ExitCode);
        Assert.Contains($"could not take the lock {lockPath}.", capture.Error, StringComparison.Ordinal);
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        Assert.Equal(stateBefore, File.ReadAllBytes(Path.Combine(sandbox.State, "state.json")));
        Assert.Equal("*.bak\n", File.ReadAllText(Path.Combine(sandbox.Home, ".gitignore")));
    }

    [Theory]
    [Trait("AC", "Capture-AC10")]
    [InlineData("Usage: hearth <plan|apply|import|capture|prune-backups> ", "capture", "--backup")]
    [InlineData("Usage: hearth <plan|apply|import|capture|prune-backups> ")]
    public void Capture_InTheUsageText_IsListedAndRejectsBackup(string expectedError, params string[] args)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.CurrentDirectory = sandbox.Repo;

        RunResult result = sandbox.Run(args);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(expectedError, result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.State));
    }

    [Fact]
    [Trait("AC", "Capture-AC8")]
    public void Plan_WhenSourceAndTargetBothChangedToTheSameBytes_ListsItUnchanged()
    {
        using Sandbox sandbox = new();
        (string source, string target) = ChangeBothToSharedContent(sandbox);

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, plan.ExitCode);
        Assert.Equal(
            "Plan: 0 to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, 4 unchanged.",
            Sandbox.LastLine(plan.Output));
        Assert.Equal(SharedContent, File.ReadAllText(source));
        Assert.Equal(SharedContent, File.ReadAllText(target));
    }

    [Theory]
    [Trait("AC", "Capture-AC8")]
    [InlineData("apply")]
    [InlineData("import")]
    [InlineData("capture")]
    public void Verb_WhenSourceAndTargetBothChangedToTheSameBytes_RecordsTheSharedHash(string verb)
    {
        using Sandbox sandbox = new();
        (string source, string target) = ChangeBothToSharedContent(sandbox);

        RunResult run = sandbox.Run(verb, "--repo", sandbox.Repo);

        Assert.Equal(0, run.ExitCode);
        Assert.Equal(SharedHash, RecordedHash(sandbox, target));
        Assert.Equal(SharedContent, File.ReadAllText(source));
        Assert.Equal(SharedContent, File.ReadAllText(target));
    }

    private static (string Source, string Target) ChangeBothToSharedContent(Sandbox sandbox)
    {
        sandbox.ApplyStandardFixture();
        string source = Path.Combine(sandbox.Repo, "git", "gitignore");
        string target = Path.Combine(sandbox.Home, ".gitignore");
        File.WriteAllText(source, SharedContent);
        File.WriteAllText(target, SharedContent);
        return (source, target);
    }

    private static void WriteTwoTargetsForOneRepoFile(Sandbox sandbox, string secondSource)
    {
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "git", "alias"), "gitignore");
        sandbox.WriteManifest($$"""
            { "version": 1, "modules": { "git": [
              { "source": "git/gitignore", "target": "{home}/.a" },
              { "source": "{{secondSource}}", "target": "{home}/.b" } ] } }
            """);
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
    }

    private static Dictionary<string, byte[]> SnapshotHome(Sandbox sandbox)
    {
        return Directory.EnumerateFiles(sandbox.Home, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(sandbox.Home, path), File.ReadAllBytes);
    }

    private static string RecordedHash(Sandbox sandbox, string target)
    {
        using JsonDocument state = JsonDocument.Parse(File.ReadAllText(Path.Combine(sandbox.State, "state.json")));
        return state.RootElement.GetProperty("entries").EnumerateArray()
            .Single(entry => entry.GetProperty("target").GetString() == target)
            .GetProperty("sha256").GetString()!;
    }
}
