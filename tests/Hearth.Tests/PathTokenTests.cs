using Hearth.Tests.Support;

namespace Hearth.Tests;

public class PathTokenTests
{
    private const string Manifest = """
        {
          "version": 1,
          "modules": {
            "tokens": [
              { "source": "git/gitignore", "target": { "windows": "{home}/windows-only" } },
              { "source": "git/gitignore", "target": "{home}/home-file" },
              { "source": "git/gitignore", "target": "{config}/config-file" },
              { "source": "git/gitignore", "target": { "windows": "{localappdata}/localappdata-file" } },
              { "source": "git/gitignore", "target": { "windows": "{appdata}/appdata-file" } },
              { "source": "git/gitignore", "target": { "windows": "{documents}/documents-file" } },
            ],
          },
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("AC", "AC12")]
    public void Plan_WithEachToken_ResolvesTargetsForThisOs(bool setXdgConfigHome)
    {
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest(Manifest);
        string xdgConfigHome = Path.Combine(sandbox.Root, "xdg-config");
        if (setXdgConfigHome)
        {
            sandbox.SetEnvironmentVariable("XDG_CONFIG_HOME", xdgConfigHome);
        }

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        string configFile = setXdgConfigHome
            ? Path.Combine(xdgConfigHome, "config-file")
            : Sandbox.HomePath(".config", "config-file");
        List<string> expected = [];
        if (OperatingSystem.IsWindows())
        {
            expected.Add(Sandbox.HomePath("windows-only"));
        }

        expected.Add(Sandbox.HomePath("home-file"));
        expected.Add(configFile);
        if (OperatingSystem.IsWindows())
        {
            expected.Add(Path.Combine(sandbox.LocalAppData, "localappdata-file"));
            expected.Add(Path.Combine(sandbox.AppData, "appdata-file"));
            expected.Add(Path.Combine(sandbox.Documents, "documents-file"));
        }

        Assert.Equal(2, result.ExitCode);
        string[] adds = result.Output.ReplaceLineEndings("\n").Split('\n')
            .Where(line => line.StartsWith("  + add", StringComparison.Ordinal))
            .Select(line => line["  + add".Length..].Trim())
            .ToArray();
        Assert.Equal(expected, adds);
    }

    [Theory]
    [InlineData("localappdata")]
    [InlineData("appdata")]
    [InlineData("documents")]
    [Trait("AC", "AC12")]
    public void Plan_WindowsOnlyTokenInLinuxTarget_IsManifestErrorOnLinux(string token)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "The token is defined on Windows.");
        using Sandbox sandbox = new();
        sandbox.WriteRepoFile("git/gitignore", "*.log\n");
        sandbox.WriteManifest($$"""
            {
              "version": 1,
              "modules": {
                "git": [ { "source": "git/gitignore", "target": "{{{token}}}/file" } ],
              },
            }
            """);

        RunResult result = sandbox.Run("plan", "--repo", sandbox.Repo);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(Path.Combine(sandbox.Repo, "hearth.jsonc"), result.Error, StringComparison.Ordinal);
        Assert.Contains("modules.git[0]", result.Error, StringComparison.Ordinal);
        Assert.Contains($"{{{token}}}", result.Error, StringComparison.Ordinal);
    }
}
