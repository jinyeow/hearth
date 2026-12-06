using System.Collections;

namespace Hearth;

public enum HostOs
{
    Windows,
    Linux,
}

public sealed record HostEnvironment(
    HostOs Os,
    string Home,
    string StateDirectory,
    string CurrentDirectory,
    IReadOnlyDictionary<string, string> EnvironmentVariables,
    IReadOnlyDictionary<string, string> KnownFolders,
    TextWriter Output,
    TextWriter Error)
{
    public static HostEnvironment FromCurrentProcess()
    {
        Dictionary<string, string> variables = [];
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            variables[(string)entry.Key] = (string?)entry.Value ?? string.Empty;
        }

        HostOs os = OperatingSystem.IsWindows() ? HostOs.Windows : HostOs.Linux;
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new HostEnvironment(
            os,
            home,
            ResolveStateDirectory(os, home, variables),
            Environment.CurrentDirectory,
            variables,
            ResolveKnownFolders(os),
            Console.Out,
            Console.Error);
    }

    private static Dictionary<string, string> ResolveKnownFolders(HostOs os)
    {
        if (os != HostOs.Windows)
        {
            return [];
        }

        return new Dictionary<string, string>
        {
            ["localappdata"] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ["appdata"] = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            ["documents"] = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
    }

    private static string ResolveStateDirectory(HostOs os, string home, Dictionary<string, string> variables)
    {
        if (os == HostOs.Windows)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hearth");
        }

        return variables.TryGetValue("XDG_STATE_HOME", out string? stateHome) && stateHome.Length > 0
            ? Path.Combine(stateHome, "hearth")
            : Path.Combine(home, ".local", "state", "hearth");
    }
}
