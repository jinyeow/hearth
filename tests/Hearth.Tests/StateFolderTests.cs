namespace Hearth.Tests;

public class StateFolderTests
{
    [Theory]
    [InlineData(HostOs.Windows, null, "/local/hearth")]
    [InlineData(HostOs.Windows, "/xdg-state", "/local/hearth")]
    [InlineData(HostOs.Linux, "/xdg-state", "/xdg-state/hearth")]
    [InlineData(HostOs.Linux, null, "/home/me/.local/state/hearth")]
    [InlineData(HostOs.Linux, "", "/home/me/.local/state/hearth")]
    public void Resolve_PicksTheStateFolderForTheOs(HostOs os, string? xdgStateHome, string expected)
    {
        Dictionary<string, string> variables = xdgStateHome is null ? [] : new() { ["XDG_STATE_HOME"] = xdgStateHome };

        string folder = StateFolder.Resolve(os, "/home/me", variables, "/local");

        Assert.Equal(expected.Replace('/', Path.DirectorySeparatorChar), folder.Replace('/', Path.DirectorySeparatorChar));
    }
}
