using Hearth.Tests.Support;

namespace Hearth.Tests;

public class ManifestErrorTests
{
    public static TheoryData<string> Verbs => ["plan", "apply", "import"];

    [Theory]
    [Trait("AC", "AC13")]
    [MemberData(nameof(Verbs))]
    public void Verb_WithUnknownTokenInTarget_FailsNamingManifestAndPlacement(string verb)
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest("""
            {
              // one placement whose target uses a token hearth does not know
              "version": 1,
              "modules": {
                "git": [
                  { "source": "git/gitignore", "target": "{bogus}/.gitignore" },
                ],
              },
            }
            """);

        RunResult result = sandbox.Run(verb, "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(Path.Combine(sandbox.Repo, "hearth.jsonc"), result.Error, StringComparison.Ordinal);
        Assert.Contains("git/gitignore", result.Error, StringComparison.Ordinal);
        Assert.Contains("{bogus}", result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.State));
    }

    [Theory]
    [Trait("AC", "AC13")]
    [MemberData(nameof(Verbs))]
    public void Verb_WithMissingSource_FailsNamingManifestAndPlacement(string verb)
    {
        using Sandbox sandbox = new();
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "git": [
                  { "source": "git/missing", "target": "{home}/.gitignore" },
                ],
              },
            }
            """);

        RunResult result = sandbox.Run(verb, "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(Path.Combine(sandbox.Repo, "hearth.jsonc"), result.Error, StringComparison.Ordinal);
        Assert.Contains("git/missing", result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.State));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Plan_WithSourceOutsideTheRepo_FailsNamingManifestAndSource(bool rooted)
    {
        using Sandbox sandbox = new();
        File.WriteAllText(Path.Combine(sandbox.Root, "secret.txt"), "secret\n");
        string source = rooted ? Path.Combine(sandbox.Root, "secret.txt").Replace('\\', '/') : "../secret.txt";
        sandbox.WriteManifest($$"""
            { "version": 1, "modules": { "git": [ { "source": "{{source}}", "target": "{home}/.secret" } ] } }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(Path.Combine(sandbox.Repo, "hearth.jsonc"), result.Error, StringComparison.Ordinal);
        Assert.Contains($"the source '{source}' is outside the repo", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_WithTwoPlacementsForOneTarget_FailsNamingBoth()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        sandbox.WriteRepoFile("other/init.lua", "-- other\n");
        sandbox.WriteManifest("""
            {
              "version": 1,
              "modules": {
                "neovim": [
                  { "source": "nvim", "target": "{home}/.config/nvim" },
                  { "source": "other/init.lua", "target": "{home}/.config/nvim/init.lua" },
                ],
              },
            }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(Path.Combine(sandbox.Repo, "hearth.jsonc"), result.Error, StringComparison.Ordinal);
        Assert.Contains("modules.neovim[0] (source 'nvim')", result.Error, StringComparison.Ordinal);
        Assert.Contains("modules.neovim[1] (source 'other/init.lua')", result.Error, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(sandbox.Home, ".config", "nvim", "init.lua"), result.Error, StringComparison.Ordinal);
    }
}
