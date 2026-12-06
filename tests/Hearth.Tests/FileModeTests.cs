using System.Runtime.Versioning;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class FileModeTests
{
    private const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Apply_OnLinux_CopiesTheSourceModeAndKeepsStateFilesPrivate()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Unix file modes apply on Linux.");
        using Sandbox sandbox = new();
        sandbox.ApplyStandardFixture();
        string source = Path.Combine(sandbox.Repo, "git", "gitignore");
        UnixFileMode executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute;
        File.WriteAllText(source, "*.log\n*.tmp\n");
        File.SetUnixFileMode(source, executable);

        RunResult apply = sandbox.Run("apply", "--backup", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(executable, File.GetUnixFileMode(Path.Combine(sandbox.Home, ".gitignore")));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(sandbox.State));
        Assert.All(Directory.EnumerateFiles(sandbox.State, "*", SearchOption.AllDirectories), path => Assert.Equal(Private, File.GetUnixFileMode(path)));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Import_OnLinux_CreatesAPrivateStateFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Unix file modes apply on Linux.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.bak\n");
        Directory.Delete(sandbox.State);

        RunResult import = sandbox.Run("import", "git", "--repo", sandbox.Repo);

        Assert.Equal(0, import.ExitCode);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(sandbox.State));
        Assert.All(Directory.EnumerateFiles(sandbox.State, "*", SearchOption.AllDirectories), path => Assert.Equal(Private, File.GetUnixFileMode(path)));
    }
}
