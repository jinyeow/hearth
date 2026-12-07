using System.Text.Json;

namespace Hearth.Tests.Support;

public sealed class Sandbox : IDisposable
{
    private readonly Dictionary<string, string> environmentVariables = [];

    public Sandbox()
    {
        Root = Path.Combine(Path.GetTempPath(), "hearth-tests", Guid.NewGuid().ToString("N"));
        Repo = Path.Combine(Root, "repo");
        Home = Path.Combine(Root, "home");
        State = Path.Combine(Root, "state");
        CurrentDirectory = Path.Combine(Root, "cwd");
        LocalAppData = Path.Combine(Root, "localappdata");
        AppData = Path.Combine(Root, "appdata");
        Documents = Path.Combine(Root, "documents");
        Directory.CreateDirectory(Repo);
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(State);
        Directory.CreateDirectory(CurrentDirectory);
    }

    public string Root { get; }

    public string Repo { get; }

    public string Home { get; }

    public string State { get; }

    public string CurrentDirectory { get; set; }

    public string LocalAppData { get; }

    public string AppData { get; }

    public string Documents { get; }

    public void SetEnvironmentVariable(string name, string value)
    {
        environmentVariables[name] = value;
    }

    public void WriteRepoFile(string relativePath, string content)
    {
        string path = Path.Combine(Repo, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public void WriteManifest(string content)
    {
        WriteRepoFile("hearth.jsonc", content);
    }

    public void WriteStandardFixture()
    {
        WriteRepoFile("git/gitignore", "*.log\n");
        WriteRepoFile("nvim/init.lua", "require('options')\n");
        WriteRepoFile("nvim/lua/keymaps.lua", "-- keymaps\n");
        WriteRepoFile("nvim/lua/options.lua", "vim.o.number = true\n");
        WriteManifest("""
            {
              "version": 1,
              "modules": {
                "git": [
                  { "source": "git/gitignore", "target": "{home}/.gitignore" },
                ],
                "neovim": [
                  { "source": "nvim", "target": "{home}/.config/nvim" },
                ],
              },
            }
            """);
    }

    public void ApplyStandardFixture()
    {
        WriteStandardFixture();
        RunResult apply = Run("apply", "--repo", Repo);
        Assert.Equal(0, apply.ExitCode);
    }

    public IEnumerable<(string Source, string Target)> StandardFixtureFiles()
    {
        yield return (Path.Combine(Repo, "git", "gitignore"), Path.Combine(Home, ".gitignore"));
        foreach (string relative in new[] { "init.lua", Path.Combine("lua", "keymaps.lua"), Path.Combine("lua", "options.lua") })
        {
            yield return (Path.Combine(Repo, "nvim", relative), Path.Combine(Home, ".config", "nvim", relative));
        }
    }

    public Dictionary<string, byte[]> SnapshotRepo()
    {
        return Directory.EnumerateFiles(Repo, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(Repo, path), File.ReadAllBytes);
    }

    public int ReadStateEntryCount()
    {
        using JsonDocument state = JsonDocument.Parse(File.ReadAllText(Path.Combine(State, "state.json")));
        return state.RootElement.GetProperty("entries").GetArrayLength();
    }

    public void AssertNoLinks()
    {
        foreach (string path in Directory.EnumerateFileSystemEntries(Home, "*", SearchOption.AllDirectories))
        {
            FileInfo entry = new(path);
            Assert.Null(entry.LinkTarget);
            Assert.False(entry.Attributes.HasFlag(FileAttributes.ReparsePoint), $"{path} is a reparse point.");
        }
    }

    public static string LastLine(string output)
    {
        return output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')[^1];
    }

    public static string HomePath(params string[] parts)
    {
        return Path.Combine(["~", .. parts]);
    }

    public static string InJson(string path)
    {
        return JsonEncodedText.Encode(path).ToString();
    }

    public RunResult Run(params string[] args)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        HostEnvironment host = new(
            Os: OperatingSystem.IsWindows() ? HostOs.Windows : HostOs.Linux,
            Home: Home,
            StateDirectory: State,
            CurrentDirectory: CurrentDirectory,
            EnvironmentVariables: new Dictionary<string, string>(environmentVariables),
            KnownFolders: OperatingSystem.IsWindows()
                ? new Dictionary<string, string> { ["localappdata"] = LocalAppData, ["appdata"] = AppData, ["documents"] = Documents }
                : new Dictionary<string, string>(),
            Output: output,
            Error: error);
        int exitCode = Cli.Run(args, host);
        return new RunResult(exitCode, output.ToString(), error.ToString());
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}

public sealed record RunResult(int ExitCode, string Output, string Error);
