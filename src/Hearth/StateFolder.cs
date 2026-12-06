namespace Hearth;

public static class StateFolder
{
    public static string Resolve(HostOs os, string home, IReadOnlyDictionary<string, string> variables, string localAppData)
    {
        if (os == HostOs.Windows)
        {
            return Path.Combine(localAppData, "hearth");
        }

        return variables.TryGetValue("XDG_STATE_HOME", out string? stateHome) && stateHome.Length > 0
            ? Path.Combine(stateHome, "hearth")
            : Path.Combine(home, ".local", "state", "hearth");
    }
}
