using Hearth.Tests.Support;

namespace Hearth.Tests;

public class StateErrorTests
{
    [Theory]
    [InlineData("{ \"version\": 1, ", "invalid State file")]
    [InlineData("null", "the State file must have 'version' 1 and an 'entries' list.")]
    [InlineData("{ \"version\": 2, \"repo\": \"r\", \"entries\": [] }", "the State file must have 'version' 1 and an 'entries' list.")]
    [InlineData("{ \"version\": 1, \"repo\": \"r\" }", "the State file must have 'version' 1 and an 'entries' list.")]
    [InlineData("{ \"version\": 1, \"repo\": \"r\", \"entries\": [ null ] }", "each entry needs 'target', 'targetRoot', 'module', 'source' and 'sha256'.")]
    [InlineData("{ \"version\": 1, \"repo\": \"r\", \"entries\": [ { \"targetRoot\": \"/t\", \"module\": \"git\", \"source\": \"git/gitignore\", \"sha256\": \"00\" } ] }", "each entry needs 'target', 'targetRoot', 'module', 'source' and 'sha256'.")]
    [InlineData("{ \"version\": 1, \"repo\": \"r\", \"entries\": [ { \"target\": \"/t\", \"module\": \"git\", \"source\": \"git/gitignore\", \"sha256\": \"00\" } ] }", "each entry needs 'target', 'targetRoot', 'module', 'source' and 'sha256'.")]
    [InlineData("{ \"version\": 1, \"repo\": \"r\", \"entries\": [ { \"target\": \"/t\", \"targetRoot\": \"/t\", \"source\": \"git/gitignore\", \"sha256\": \"00\" } ] }", "each entry needs 'target', 'targetRoot', 'module', 'source' and 'sha256'.")]
    [InlineData("{ \"version\": 1, \"repo\": \"r\", \"entries\": [ { \"target\": \"/t\", \"targetRoot\": \"/t\", \"module\": \"git\", \"sha256\": \"00\" } ] }", "each entry needs 'target', 'targetRoot', 'module', 'source' and 'sha256'.")]
    [InlineData("{ \"version\": 1, \"repo\": \"r\", \"entries\": [ { \"target\": \"/t\", \"targetRoot\": \"/t\", \"module\": \"git\", \"source\": \"git/gitignore\" } ] }", "each entry needs 'target', 'targetRoot', 'module', 'source' and 'sha256'.")]
    public void Plan_WithInvalidStateFile_FailsNamingTheStateFile(string stateFile, string expectedError)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string statePath = Path.Combine(sandbox.State, "state.json");
        File.WriteAllText(statePath, stateFile);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith($"error: {statePath}: ", result.Error, StringComparison.Ordinal);
        Assert.Contains(expectedError, result.Error, StringComparison.Ordinal);
    }
}
