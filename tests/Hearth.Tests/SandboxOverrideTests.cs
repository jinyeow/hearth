using System.Text.Json;
using Hearth.Tests.Support;

namespace Hearth.Tests;

public class SandboxOverrideTests
{
    [Fact]
    [Trait("AC", "AC15")]
    public void Apply_WithHearthHomeAndHearthState_WritesOnlyUnderThem()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string otherHome = Path.Combine(sandbox.Root, "other-home");
        string otherState = Path.Combine(sandbox.Root, "other-state");
        sandbox.SetEnvironmentVariable("HEARTH_HOME", otherHome);
        sandbox.SetEnvironmentVariable("HEARTH_STATE", otherState);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);
        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal(0, plan.ExitCode);
        foreach ((string source, string target) in sandbox.StandardFixtureFiles())
        {
            Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(Path.Combine(otherHome, Path.GetRelativePath(sandbox.Home, target))));
        }

        using JsonDocument state = JsonDocument.Parse(File.ReadAllText(Path.Combine(otherState, "state.json")));
        Assert.Equal(4, state.RootElement.GetProperty("entries").GetArrayLength());
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.State));
    }

    [Fact]
    [Trait("AC", "AC15")]
    public void Apply_OnLinuxWithOnlyHearthHome_PutsTheStateUnderIt()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The State folder follows the home folder only on Linux.");
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string otherHome = Path.Combine(sandbox.Root, "other-home");
        sandbox.SetEnvironmentVariable("HEARTH_HOME", otherHome);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.True(File.Exists(Path.Combine(otherHome, ".local", "state", "hearth", "state.json")));
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.State));
    }

    [Theory]
    [Trait("AC", "AC15")]
    [InlineData("HEARTH_HOME")]
    [InlineData("HEARTH_STATE")]
    public void Plan_WithRelativeOverride_FailsNamingTheVariable(string variable)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.SetEnvironmentVariable(variable, "relative/folder");

        RunResult plan = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, plan.ExitCode);
        Assert.Contains($"{variable} must be an absolute path, but it is 'relative/folder'.", plan.Error, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC15")]
    public void Apply_WithEmptyOverrides_UsesTheUsualFolders()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.SetEnvironmentVariable("HEARTH_HOME", string.Empty);
        sandbox.SetEnvironmentVariable("HEARTH_STATE", string.Empty);

        RunResult apply = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.True(File.Exists(Path.Combine(sandbox.Home, ".gitignore")));
        Assert.Equal(4, sandbox.ReadStateEntryCount());
    }
}
