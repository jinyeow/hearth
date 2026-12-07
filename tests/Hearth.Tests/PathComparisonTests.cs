namespace Hearth.Tests;

public class PathComparisonTests
{
    [Theory]
    [InlineData("/repo", "/repo", true)]
    [InlineData("/repo/", "/repo", true)]
    [InlineData("/repo/git/gitignore", "/repo", true)]
    [InlineData("/repo/git", "/repo/", true)]
    [InlineData("/repo-other/git", "/repo", false)]
    [InlineData("/elsewhere", "/repo", false)]
    [InlineData("/", "/repo", false)]
    [InlineData("/repo", "/", true)]
    [InlineData("/Repo/git", "/repo", false)]
    public void IsWithin_OnLinux_ComparesPathsOrdinally(string path, string folder, bool expected)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Linux path syntax.");

        Assert.Equal(expected, PathComparison.IsWithin(path, folder, HostOs.Linux));
    }

    [Theory]
    [InlineData(@"C:\Repo\git", @"c:\repo", true)]
    [InlineData(@"C:\repo", @"C:\repo\", true)]
    [InlineData(@"C:\repo-other", @"C:\repo", false)]
    [InlineData(@"D:\repo\git", @"C:\repo", false)]
    [InlineData(@"C:\repo", @"C:\", true)]
    public void IsWithin_OnWindows_IgnoresCase(string path, string folder, bool expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows path syntax.");

        Assert.Equal(expected, PathComparison.IsWithin(path, folder, HostOs.Windows));
    }
}
