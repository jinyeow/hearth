using Hearth.Tests.Support;

namespace Hearth.Tests;

public class PruneBackupsTests
{
    private static readonly string[] SixBackups =
    [
        "20261201T080000000Z",
        "20261202T080000000Z",
        "20261203T080000000Z",
        "20261204T080000000Z",
        "20261205T080000000Z",
        "20261206T080000000Z",
    ];

    [Fact]
    public void PruneBackups_WithKeep_KeepsTheNewestFoldersAndDeletesTheOlderOnes()
    {
        using Sandbox sandbox = new();
        string backups = WriteBackups(sandbox, SixBackups);

        RunResult prune = sandbox.Run("prune-backups", "--keep", "2");

        Assert.Equal(0, prune.ExitCode);
        Assert.Equal(["20261205T080000000Z", "20261206T080000000Z"], BackupNames(backups));
        Assert.Contains("deleted 20261201T080000000Z", prune.Output, StringComparison.Ordinal);
        Assert.Equal("Prune: 4 deleted, 2 kept.", Sandbox.LastLine(prune.Output));
    }

    [Fact]
    public void PruneBackups_WithoutKeep_KeepsTheNewestFive()
    {
        using Sandbox sandbox = new();
        string backups = WriteBackups(sandbox, SixBackups);

        RunResult prune = sandbox.Run("prune-backups");

        Assert.Equal(0, prune.ExitCode);
        Assert.Equal(SixBackups[1..], BackupNames(backups));
    }

    [Fact]
    public void PruneBackups_WithKeepZero_DeletesEveryBackup()
    {
        using Sandbox sandbox = new();
        string backups = WriteBackups(sandbox, SixBackups);

        RunResult prune = sandbox.Run("prune-backups", "--keep", "0");

        Assert.Equal(0, prune.ExitCode);
        Assert.Empty(BackupNames(backups));
    }

    [Fact]
    public void PruneBackups_WithAFolderHearthDidNotName_LeavesItAlone()
    {
        using Sandbox sandbox = new();
        string backups = WriteBackups(sandbox, [.. SixBackups[..2], "keep-me"]);

        RunResult prune = sandbox.Run("prune-backups", "--keep", "0");

        Assert.Equal(0, prune.ExitCode);
        Assert.Equal(["keep-me"], BackupNames(backups));
    }

    [Fact]
    public void PruneBackups_WithNoBackupsFolder_SucceedsAndWritesNothing()
    {
        using Sandbox sandbox = new();

        RunResult prune = sandbox.Run("prune-backups");

        Assert.Equal(0, prune.ExitCode);
        Assert.Equal("Prune: 0 deleted, 0 kept.", Sandbox.LastLine(prune.Output));
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.State));
    }

    [Fact]
    public void PruneBackups_AfterApplyBackup_DeletesTheFolderApplyWrote()
    {
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        File.WriteAllText(Path.Combine(sandbox.Repo, "git", "gitignore"), "*.tmp\n");
        Assert.Equal(0, sandbox.Run("apply", "--backup", "--repo", sandbox.Repo).ExitCode);
        string backups = Path.Combine(sandbox.State, "backups");
        Assert.Single(BackupNames(backups));

        RunResult prune = sandbox.Run("prune-backups", "--keep", "0");

        Assert.Equal(0, prune.ExitCode);
        Assert.Empty(BackupNames(backups));
    }

    [Theory]
    [InlineData("--keep", "-1")]
    [InlineData("--keep", "two")]
    [InlineData("--keep", "1.5")]
    [InlineData("--keep", "+3")]
    [InlineData("--keep", "")]
    [InlineData("--keep", "99999999999")]
    [InlineData("--keep")]
    public void PruneBackups_WithAKeepValueThatIsNotAWholeNumber_FailsWithUsageError(params string[] keep)
    {
        using Sandbox sandbox = new();
        string backups = WriteBackups(sandbox, SixBackups);

        RunResult prune = sandbox.Run(["prune-backups", .. keep]);

        Assert.Equal(1, prune.ExitCode);
        Assert.StartsWith("error: --keep needs a whole number of 0 or more.", prune.Error, StringComparison.Ordinal);
        Assert.Contains("Usage: hearth", prune.Error, StringComparison.Ordinal);
        Assert.Equal(SixBackups, BackupNames(backups));
    }

    [Theory]
    [InlineData("--keep applies only to 'hearth prune-backups'.", "apply", "--keep", "2")]
    [InlineData("'hearth prune-backups' takes no module names.", "prune-backups", "git")]
    [InlineData("'hearth prune-backups' takes no --repo.", "prune-backups", "--repo", ".")]
    [InlineData("--backup applies only to 'hearth apply'.", "prune-backups", "--backup")]
    public void Run_WithKeepOrPruneBackupsMisused_FailsAndDeletesNothing(string expectedError, params string[] args)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.CurrentDirectory = sandbox.Repo;
        string backups = WriteBackups(sandbox, SixBackups);

        RunResult result = sandbox.Run(args);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(expectedError, result.Error, StringComparison.Ordinal);
        Assert.Equal(SixBackups, BackupNames(backups));
    }

    [Fact]
    public void PruneBackups_WhileAnotherRunHoldsTheStateLock_FailsAndDeletesNothing()
    {
        using Sandbox sandbox = new();
        string backups = WriteBackups(sandbox, SixBackups);
        string lockPath = Path.Combine(sandbox.State, "hearth.lock");
        using FileStream held = new(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        RunResult prune = sandbox.Run("prune-backups", "--keep", "0");

        Assert.Equal(1, prune.ExitCode);
        Assert.Contains($"could not take the lock {lockPath}.", prune.Error, StringComparison.Ordinal);
        Assert.Equal(SixBackups, BackupNames(backups));
    }

    [Fact]
    public void PruneBackups_WhenTheBackupsFolderIsALink_FailsAndLeavesTheLinkTargetAlone()
    {
        using Sandbox sandbox = new();
        string outside = Path.Combine(sandbox.Root, "outside");
        foreach (string name in SixBackups)
        {
            Directory.CreateDirectory(Path.Combine(outside, name));
        }

        string backups = Path.Combine(sandbox.State, "backups");
        Directory.CreateSymbolicLink(backups, outside);

        RunResult prune = sandbox.Run("prune-backups", "--keep", "0");

        Assert.Equal(1, prune.ExitCode);
        Assert.Contains($"{backups} is a link", prune.Error, StringComparison.Ordinal);
        Assert.Equal(SixBackups, BackupNames(outside));
    }

    private static string WriteBackups(Sandbox sandbox, IEnumerable<string> names)
    {
        string backups = Path.Combine(sandbox.State, "backups");
        foreach (string name in names)
        {
            string file = Path.Combine(backups, name, "home", ".gitignore");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "*.log\n");
        }

        return backups;
    }

    private static string[] BackupNames(string backups)
    {
        return Directory.EnumerateDirectories(backups).Select(path => Path.GetFileName(path)!).Order(StringComparer.Ordinal).ToArray();
    }
}
