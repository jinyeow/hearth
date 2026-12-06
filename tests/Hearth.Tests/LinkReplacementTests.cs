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

    private static void AssertCopies(Sandbox sandbox, Dictionary<string, byte[]> repoBefore)
    {
        Assert.Equal(repoBefore, sandbox.SnapshotRepo());
        foreach ((string source, string target) in sandbox.StandardFixtureFiles())
        {
            Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(target));
        }

        sandbox.AssertNoLinks();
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
