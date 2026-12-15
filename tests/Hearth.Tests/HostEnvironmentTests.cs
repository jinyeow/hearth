namespace Hearth.Tests;

public class HostEnvironmentTests
{
    [Fact]
    public void WithOverrides_OnWindowsWithOnlyHearthHome_PutsTheStateUnderTheLocalAppDataKnownFolder()
    {
        HostEnvironment host = CreateHost(
            HostOs.Windows,
            new() { ["HEARTH_HOME"] = Rooted("other-home") },
            new() { ["localappdata"] = Rooted("local") });

        HostEnvironment resolved = host.WithOverrides();

        Assert.Equal(Path.Combine(Rooted("local"), "hearth"), resolved.StateDirectory);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("xdg-state")]
    public void WithOverrides_OnLinuxWithOnlyHearthHome_PutsTheStateUnderTheNewHome(string? xdgStateHome)
    {
        Dictionary<string, string> variables = new() { ["HEARTH_HOME"] = Rooted("other-home") };
        if (xdgStateHome is not null)
        {
            variables["XDG_STATE_HOME"] = Rooted(xdgStateHome);
        }

        HostEnvironment resolved = CreateHost(HostOs.Linux, variables, []).WithOverrides();

        string expected = xdgStateHome is null
            ? Path.Combine(Rooted("other-home"), ".local", "state", "hearth")
            : Path.Combine(Rooted(xdgStateHome), "hearth");
        Assert.Equal(expected, resolved.StateDirectory);
    }

    [Fact]
    public void FromCurrentProcess_PicksTheStateFolderThatTheOverridesPickForTheSameHome()
    {
        HostEnvironment host = HostEnvironment.FromCurrentProcess();
        Dictionary<string, string> variables = new(host.EnvironmentVariables)
        {
            ["HEARTH_HOME"] = host.Home,
        };
        variables.Remove("HEARTH_STATE");

        HostEnvironment overridden = (host with { EnvironmentVariables = variables, StateDirectory = string.Empty }).WithOverrides();

        Assert.Equal(overridden.StateDirectory, host.StateDirectory);
    }

    private static HostEnvironment CreateHost(HostOs os, Dictionary<string, string> variables, Dictionary<string, string> knownFolders)
    {
        return new HostEnvironment(
            Os: os,
            Home: Rooted("home"),
            StateDirectory: Rooted("state"),
            CurrentDirectory: Rooted("cwd"),
            EnvironmentVariables: variables,
            KnownFolders: knownFolders,
            Output: TextWriter.Null,
            Error: TextWriter.Null);
    }

    private static string Rooted(string name)
    {
        return Path.Combine(Path.GetTempPath(), "hearth-host-tests", name);
    }
}
