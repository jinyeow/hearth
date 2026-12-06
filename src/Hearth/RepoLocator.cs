namespace Hearth;

public static class RepoLocator
{
    public const string ManifestFileName = "hearth.jsonc";
    public const string RepoVariable = "HEARTH_REPO";

    public static string FindManifest(string? repoOption, HostEnvironment host)
    {
        if (repoOption is not null)
        {
            return RequireManifest(repoOption, "--repo", host);
        }

        if (host.EnvironmentVariables.TryGetValue(RepoVariable, out string? repoVariable) && repoVariable.Length > 0)
        {
            return RequireManifest(repoVariable, RepoVariable, host);
        }

        for (DirectoryInfo? directory = new(host.CurrentDirectory); directory is not null; directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, ManifestFileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new HearthException(
            $"No dotfiles repo found. Pass --repo <path>, set {RepoVariable}, or run hearth from a folder at or below one that holds {ManifestFileName} (searched upward from {host.CurrentDirectory}).");
    }

    private static string RequireManifest(string repo, string origin, HostEnvironment host)
    {
        string manifest = Path.Combine(Path.GetFullPath(repo, host.CurrentDirectory), ManifestFileName);
        if (!File.Exists(manifest))
        {
            throw new HearthException($"The repo given by {origin} has no {ManifestFileName}: {manifest}");
        }

        return manifest;
    }
}
