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
        Dictionary<string, string> knownFolders = ResolveKnownFolders(os);
        return new HostEnvironment(
            os,
            home,
            DefaultStateDirectory(os, home, variables, knownFolders),
            Environment.CurrentDirectory,
            variables,
            knownFolders,
            Console.Out,
            Console.Error);
    }

    public HostEnvironment WithOverrides()
    {
        string? home = AbsoluteOverride("HEARTH_HOME");
        string? state = AbsoluteOverride("HEARTH_STATE");
        if (home is null && state is null)
        {
            return this;
        }

        string resolvedHome = home ?? Home;
        return this with
        {
            Home = resolvedHome,
            StateDirectory = state ?? DefaultStateDirectory(Os, resolvedHome, EnvironmentVariables, KnownFolders),
        };
    }

    private static string DefaultStateDirectory(HostOs os, string home, IReadOnlyDictionary<string, string> variables, IReadOnlyDictionary<string, string> knownFolders)
    {
        return StateFolder.Resolve(os, home, variables, knownFolders.GetValueOrDefault("localappdata", string.Empty));
    }

    private string? AbsoluteOverride(string variable)
    {
        if (!EnvironmentVariables.TryGetValue(variable, out string? value) || value.Length == 0)
        {
            return null;
        }

        if (!Path.IsPathFullyQualified(value))
        {
            throw new HearthException($"{variable} must be an absolute path, but it is '{value}'.");
        }

        return Path.GetFullPath(value);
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
}
