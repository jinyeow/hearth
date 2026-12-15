namespace Hearth.Tests;

public class DisplayPathTests
{
    [Theory]
    [InlineData("/home/user", "/home/user", "~")]
    [InlineData("/home/user", "/home/user/", "~/")]
    [InlineData("/home/user/", "/home/user/.gitconfig", "~/.gitconfig")]
    [InlineData("/home/user", "/home/user/.config/git/config", "~/.config/git/config")]
    [InlineData("/home/user", "/home/user-other/.gitconfig", "/home/user-other/.gitconfig")]
    [InlineData("/home/user", "/etc/hosts", "/etc/hosts")]
    [InlineData("/home/user", "/home/User/.gitconfig", "/home/User/.gitconfig")]
    [InlineData("/", "/etc/hosts", "~/etc/hosts")]
    public void DisplayPath_OnLinux_ShortensPathsUnderHome(string home, string path, string expected)
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Linux path syntax.");

        Assert.Equal(expected, PlanPrinter.DisplayPath(path, Host(HostOs.Linux, home)));
    }

    [Theory]
    [InlineData(@"C:\Users\me", @"c:\users\me\.gitconfig", @"~\.gitconfig")]
    [InlineData(@"C:\Users\me", @"C:\Users\me", "~")]
    [InlineData(@"C:\Users\me", @"C:\Users\me-other\x", @"C:\Users\me-other\x")]
    public void DisplayPath_OnWindows_IgnoresCase(string home, string path, string expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows path syntax.");

        Assert.Equal(expected, PlanPrinter.DisplayPath(path, Host(HostOs.Windows, home)));
    }

    private static HostEnvironment Host(HostOs os, string home)
    {
        return new HostEnvironment(os, home, "/state", "/", new Dictionary<string, string>(), new Dictionary<string, string>(), TextWriter.Null, TextWriter.Null);
    }
}
