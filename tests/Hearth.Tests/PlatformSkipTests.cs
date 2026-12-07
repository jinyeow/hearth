using System.Text.RegularExpressions;

namespace Hearth.Tests;

public partial class PlatformSkipTests
{
    [Fact]
    public void NoTest_SkipsOnWindowsBecauseItUsesASymlink()
    {
        string testsFolder = Path.Combine(RepoRoot(), "tests");

        string[] skips = Directory.EnumerateFiles(testsFolder, "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(entry => LinuxOnlySymlinkSkip().IsMatch(entry.line))
            .Select(entry => $"{Path.GetRelativePath(testsFolder, entry.file)}:{entry.number}")
            .ToArray();

        Assert.True(skips.Length == 0, $"Windows CI can create symlinks, so these tests must run there too: {string.Join(", ", skips)}");
    }

    private static string RepoRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "global.json")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"No global.json above {AppContext.BaseDirectory}.");
    }

    [GeneratedRegex("""SkipUnless\(OperatingSystem\.IsLinux\(\),\s*"[^"]*symlink""", RegexOptions.IgnoreCase)]
    private static partial Regex LinuxOnlySymlinkSkip();
}
