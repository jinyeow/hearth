using Hearth.Tests.Support;

namespace Hearth.Tests;

public class CommandLineTests
{
    [Theory]
    [InlineData("--repo needs a path.", "plan", "--repo")]
    [InlineData("Unknown option '--dry-run'.", "plan", "--dry-run")]
    [InlineData("Usage: hearth <plan|apply|import|capture|prune-backups> [module...] [--repo <path>] [--force] [--backup] [--keep <n>] | hearth --version")]
    [InlineData("Usage: hearth <plan|apply|import|capture|prune-backups>", "deploy")]
    [InlineData("--force applies only to 'hearth apply' and 'hearth capture'.", "plan", "--force")]
    [InlineData("--backup applies only to 'hearth apply'.", "import", "--backup")]
    public void Run_WithInvalidArguments_FailsWithUsageError(string expectedError, params string[] args)
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.CurrentDirectory = sandbox.Repo;

        RunResult result = sandbox.Run(args);

        Assert.Equal(1, result.ExitCode);
        Assert.StartsWith("error: ", result.Error, StringComparison.Ordinal);
        Assert.Contains(expectedError, result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.State));
    }

    [Fact]
    public void Apply_WithShortForceOption_MakesTheRepoWin()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string gitignore = Path.Combine(sandbox.Home, ".gitignore");
        File.WriteAllText(gitignore, "*.bak\n");

        RunResult apply = sandbox.Run("apply", "-f", "--repo", sandbox.Repo);

        Assert.Equal(0, apply.ExitCode);
        Assert.Equal("*.log\n", File.ReadAllText(gitignore));
    }
}
