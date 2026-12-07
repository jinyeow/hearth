using Hearth.Tests.Support;

namespace Hearth.Tests;

public class VersionTests
{
    [Fact]
    public void Run_WithVersionOnItsOwn_PrintsTheDefaultVersion()
    {
        using Sandbox sandbox = new();

        RunResult result = sandbox.Run("--version");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal($"hearth 0.0.0-dev{Environment.NewLine}", result.Output);
        Assert.Empty(result.Error);
    }

    [Theory]
    [InlineData("plan", "--version")]
    [InlineData("--version", "plan")]
    [InlineData("--version", "--repo", ".")]
    [InlineData("plan", "--repo", ".", "--version")]
    public void Run_WithVersionAndOtherArguments_FailsWithUsageError(params string[] args)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.CurrentDirectory = sandbox.Repo;

        RunResult result = sandbox.Run(args);

        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith("error: --version takes no other arguments. Usage: hearth", result.Error, StringComparison.Ordinal);
        Assert.Empty(result.Output);
    }
}
