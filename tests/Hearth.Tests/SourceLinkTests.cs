using Hearth.Tests.Support;

namespace Hearth.Tests;

public class SourceLinkTests
{
    private const string Secret = "secret\n";

    public static TheoryData<string> Verbs => ["plan", "apply", "import"];

    [Theory]
    [MemberData(nameof(Verbs))]
    public void Verb_WithSourceFileLinkedOutsideTheRepo_FailsAndWritesNothing(string verb)
    {
        using Sandbox sandbox = new();
        string secret = WriteOutsideFile(sandbox, "secret/key");
        Directory.CreateDirectory(Path.Combine(sandbox.Repo, "cfg"));
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "cfg", "key"), secret);
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "keys": [ { "source": "cfg/key", "target": "{home}/.key" } ] } }
            """);

        RunResult result = sandbox.Run(verb, "--repo", sandbox.Repo);

        AssertRejected(sandbox, result, Path.Combine(sandbox.Repo, "cfg", "key"));
    }

    [Theory]
    [MemberData(nameof(Verbs))]
    public void Verb_WithSourceUnderAFolderLinkedOutsideTheRepo_FailsAndWritesNothing(string verb)
    {
        using Sandbox sandbox = new();
        string secret = WriteOutsideFile(sandbox, "secret/key");
        Directory.CreateSymbolicLink(Path.Combine(sandbox.Repo, "cfg"), Path.GetDirectoryName(secret)!);
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "keys": [ { "source": "cfg/key", "target": "{home}/.key" } ] } }
            """);

        RunResult result = sandbox.Run(verb, "--repo", sandbox.Repo);

        AssertRejected(sandbox, result, Path.Combine(sandbox.Repo, "cfg", "key"));
    }

    [Theory]
    [MemberData(nameof(Verbs))]
    public void Verb_WithFileInAFolderSourceLinkedOutsideTheRepo_FailsAndWritesNothing(string verb)
    {
        using Sandbox sandbox = new();
        string secret = WriteOutsideFile(sandbox, "secret/key");
        sandbox.WriteRepoFile("nvim/init.lua", "-- init\n");
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "nvim", "key"), secret);
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ] } }
            """);

        RunResult result = sandbox.Run(verb, "--repo", sandbox.Repo);

        AssertRejected(sandbox, result, Path.Combine(sandbox.Repo, "nvim", "key"));
    }

    [Theory]
    [MemberData(nameof(Verbs))]
    public void Verb_WithSubfolderOfAFolderSourceLinkedOutsideTheRepo_FailsAndWritesNothing(string verb)
    {
        using Sandbox sandbox = new();
        string secret = WriteOutsideFile(sandbox, "secret/key");
        sandbox.WriteRepoFile("nvim/init.lua", "-- init\n");
        Directory.CreateSymbolicLink(Path.Combine(sandbox.Repo, "nvim", "ext"), Path.GetDirectoryName(secret)!);
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ] } }
            """);

        RunResult result = sandbox.Run(verb, "--repo", sandbox.Repo);

        AssertRejected(sandbox, result, Path.Combine(sandbox.Repo, "nvim", "ext", "key"));
    }

    [Fact]
    public void Apply_WithSourceLinkedInsideTheRepo_CopiesTheLinkedFile()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "git", "alias"), Path.Combine(sandbox.Repo, "git", "gitignore"));
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "git": [ { "source": "git/alias", "target": "{home}/.gitignore" } ] } }
            """);

        RunResult result = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("*.log\n", File.ReadAllText(Path.Combine(sandbox.Home, ".gitignore")));
    }

    [Fact]
    public void Apply_WithRepoReachedThroughALink_CopiesTheSources()
    {
        using Sandbox sandbox = new();
        sandbox.WriteStandardFixture();
        string repoLink = Path.Combine(sandbox.Root, "repo-link");
        Directory.CreateSymbolicLink(repoLink, sandbox.Repo);

        RunResult result = sandbox.Run("apply", "--repo", repoLink);

        Assert.Equal(0, result.ExitCode);
        foreach ((string source, string target) in sandbox.StandardFixtureFiles())
        {
            Assert.Equal(File.ReadAllText(source), File.ReadAllText(target));
        }
    }

    private static string WriteOutsideFile(Sandbox sandbox, string relativePath)
    {
        string path = Path.Combine(sandbox.Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Secret);
        return path;
    }

    private static void AssertRejected(Sandbox sandbox, RunResult result, string sourceFile)
    {
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(Path.Combine(sandbox.Repo, "hearth.jsonc"), result.Error, StringComparison.Ordinal);
        Assert.Contains($"the source {sourceFile} resolves through a link to ", result.Error, StringComparison.Ordinal);
        Assert.Contains("which is outside the repo", result.Error, StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(sandbox.Home));
        Assert.DoesNotContain(
            Directory.EnumerateFiles(sandbox.State, "*", SearchOption.AllDirectories),
            file => File.ReadAllText(file) == Secret);
    }
}
