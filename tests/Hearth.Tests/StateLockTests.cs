using System.Runtime.Versioning;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class StateLockTests
{
    [Theory]
    [InlineData("apply")]
    [InlineData("import")]
    public void Run_WhileAnotherRunHoldsTheStateLock_FailsAndWritesNothing(string verb)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        Directory.CreateDirectory(sandbox.State);
        string lockPath = Path.Combine(sandbox.State, "hearth.lock");
        using FileStream held = new(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        RunResult run = sandbox.Run(verb, "--repo", sandbox.Repo);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains($"could not take the lock {lockPath}. Another hearth run may hold it", run.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
        Assert.False(File.Exists(Path.Combine(sandbox.State, "state.json")));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Apply_WithAnExistingWiderLock_MakesTheLockPrivate()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Unix file modes apply on Linux.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        Directory.CreateDirectory(sandbox.State);
        string lockPath = Path.Combine(sandbox.State, "hearth.lock");
        File.WriteAllText(lockPath, string.Empty);
        File.SetUnixFileMode(lockPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(lockPath));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Apply_WhenTheLockIsALink_FailsAndLeavesTheLinkTargetAlone()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Unix file modes apply on Linux.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        Directory.CreateDirectory(sandbox.State);
        string tool = Path.Combine(sandbox.Root, "tool");
        UnixFileMode executable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
        File.WriteAllText(tool, "#!/bin/sh\n");
        File.SetUnixFileMode(tool, executable);
        string lockPath = Path.Combine(sandbox.State, "hearth.lock");
        File.CreateSymbolicLink(lockPath, tool);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(1, apply.ExitCode);
        Assert.Contains($"{lockPath} is a link", apply.Error, StringComparison.Ordinal);
        Assert.Equal(executable, File.GetUnixFileMode(tool));
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
    }
}
