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

    [Theory]
    [MemberData(nameof(Verbs))]
    public void Verb_WithLinkChainThroughAFolderLinkedOutsideTheRepo_FailsAndWritesNothing(string verb)
    {
        using Sandbox sandbox = new();
        string secret = WriteOutsideFile(sandbox, "out/x");
        string outsideFolder = Path.Combine(sandbox.Root, "out", "d");
        Directory.CreateDirectory(outsideFolder);
        File.CreateSymbolicLink(Path.Combine(outsideFolder, "l2"), Path.Combine("..", "x"));
        sandbox.WriteRepoFile("cfg/x", "decoy\n");
        Directory.CreateSymbolicLink(Path.Combine(sandbox.Repo, "cfg", "sub"), outsideFolder);
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "cfg", "key"), Path.Combine("sub", "l2"));
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "keys": [ { "source": "cfg/key", "target": "{home}/.key" } ] } }
            """);

        RunResult result = sandbox.Run(verb, "--repo", sandbox.Repo);

        AssertRejected(sandbox, result, Path.Combine(sandbox.Repo, "cfg", "key"));
        Assert.Contains($"resolves through a link to {secret},", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_WithRelativeSourceLinkOutsideTheRepo_FailsAndWritesNothing()
    {
        using Sandbox sandbox = new();
        string secret = WriteOutsideFile(sandbox, "secret/key");
        string folder = Path.Combine(sandbox.Repo, "cfg");
        Directory.CreateDirectory(folder);
        File.CreateSymbolicLink(Path.Combine(folder, "key"), Path.GetRelativePath(folder, secret));
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "keys": [ { "source": "cfg/key", "target": "{home}/.key" } ] } }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        AssertRejected(sandbox, result, Path.Combine(folder, "key"));
    }

    [Fact]
    public void Apply_WithRelativeSourceLinkInsideTheRepo_CopiesTheLinkedFile()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "git", "alias"), "gitignore");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "git": [ { "source": "git/alias", "target": "{home}/.gitignore" } ] } }
            """);

        RunResult result = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("*.log\n", File.ReadAllText(Path.Combine(sandbox.Home, ".gitignore")));
    }

    [Fact]
    public void Capture_WithSourceLinkedInsideTheRepo_WritesTheLinkedFileAndKeepsTheLink()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        string alias = Path.Combine(sandbox.Repo, "git", "alias");
        File.CreateSymbolicLink(alias, "gitignore");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "git": [ { "source": "git/alias", "target": "{home}/.gitignore" } ] } }
            """);
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        File.WriteAllText(Path.Combine(sandbox.Home, ".gitignore"), "*.log\n*.bak\n");

        RunResult result = sandbox.Run("capture", "--repo", sandbox.Repo);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("gitignore", new FileInfo(alias).LinkTarget);
        Assert.Equal("*.log\n*.bak\n", File.ReadAllText(Path.Combine(sandbox.Repo, "git", "gitignore")));
    }

    [Fact]
    public void Apply_WithSubfolderOfAFolderSourceLinkedInsideTheRepo_CopiesItsFiles()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("nvim/init.lua", "-- init\n");
        sandbox.WriteRepoFile("shared/keymaps.lua", "-- keymaps\n");
        Directory.CreateSymbolicLink(Path.Combine(sandbox.Repo, "nvim", "ext"), Path.Combine("..", "shared"));
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ] } }
            """);

        RunResult result = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("-- keymaps\n", File.ReadAllText(Path.Combine(sandbox.Home, ".config", "nvim", "ext", "keymaps.lua")));
    }

    [Fact]
    public void Plan_WithLinkCycleInAFolderSource_FailsNamingTheLink()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("nvim/init.lua", "-- init\n");
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "nvim", "a"), "b");
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "nvim", "b"), "a");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ] } }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"could not resolve {Path.Combine(sandbox.Repo, "nvim", "a")}: it leads through more than 40 links.", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Plan_WithDanglingLinkInsideTheRepoInAFolderSource_ListsIt()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("nvim/init.lua", "-- init\n");
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "nvim", "dead"), "missing");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ] } }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("dead", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_WithFolderSourceLinkedToAnEmptyFolderOutsideTheRepo_FailsAndKeepsTargets()
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("nvim/init.lua", "-- init\n");
        sandbox.WriteManifest("""
            { "version": 1, "modules": { "neovim": [ { "source": "nvim", "target": "{home}/.config/nvim" } ] } }
            """);
        Assert.Equal(0, sandbox.Run("apply", "--repo", sandbox.Repo).ExitCode);
        string emptyOutside = Path.Combine(sandbox.Root, "empty");
        Directory.CreateDirectory(emptyOutside);
        Directory.Delete(Path.Combine(sandbox.Repo, "nvim"), recursive: true);
        Directory.CreateSymbolicLink(Path.Combine(sandbox.Repo, "nvim"), emptyOutside);

        RunResult result = sandbox.Run("apply", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"the source {Path.Combine(sandbox.Repo, "nvim")} resolves through a link to {emptyOutside}, which is outside the repo", result.Error, StringComparison.Ordinal);
        Assert.Equal("-- init\n", File.ReadAllText(Path.Combine(sandbox.Home, ".config", "nvim", "init.lua")));
    }

    [Fact]
    public void Plan_WithSourceLinkedOutsideTheRepoInAPlacementForTheOtherOs_Fails()
    {
        using Sandbox sandbox = new();
        string secret = WriteOutsideFile(sandbox, "secret/key");
        Directory.CreateDirectory(Path.Combine(sandbox.Repo, "cfg"));
        File.CreateSymbolicLink(Path.Combine(sandbox.Repo, "cfg", "key"), secret);
        string otherOs = OperatingSystem.IsWindows() ? "linux" : "windows";
        sandbox.WriteManifest($$"""
            { "version": 1, "modules": { "keys": [ { "source": "cfg/key", "target": { "{{otherOs}}": "{home}/.key" } } ] } }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        AssertRejected(sandbox, result, Path.Combine(sandbox.Repo, "cfg", "key"));
    }

    private static string WriteOutsideFile(Sandbox sandbox, string relativePath)
    {
        string path = Path.GetFullPath(Path.Combine(sandbox.Root, relativePath));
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
