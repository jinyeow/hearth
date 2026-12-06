using System.Text.RegularExpressions;

namespace Hearth;

public static partial class PathTokens
{
    public static readonly IReadOnlySet<string> Known = new HashSet<string>(StringComparer.Ordinal)
    {
        "home",
        "config",
        "localappdata",
        "appdata",
        "documents",
    };

    public static IEnumerable<string> Find(string path)
    {
        return Pattern().Matches(path).Select(match => match.Groups[1].Value);
    }

    public static string Resolve(string path, HostEnvironment host, Func<string, HearthException> undefined)
    {
        return Pattern().Replace(path, match => Value(match.Groups[1].Value, host) ?? throw undefined(match.Value));
    }

    private static string? Value(string token, HostEnvironment host)
    {
        return token switch
        {
            "home" => host.Home,
            "config" => host.EnvironmentVariables.TryGetValue("XDG_CONFIG_HOME", out string? configHome) && configHome.Length > 0
                ? configHome
                : Path.Combine(host.Home, ".config"),
            _ => host.KnownFolders.GetValueOrDefault(token),
        };
    }

    [GeneratedRegex(@"\{([^{}]*)\}")]
    private static partial Regex Pattern();
}
