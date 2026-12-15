namespace Hearth;

public static class PlacementResolver
{
    public static IReadOnlyList<Placement> Resolve(Manifest manifest, HostEnvironment host)
    {
        List<Placement> placements = [];
        Dictionary<string, PlacementDeclaration> claimed = new(StringComparer.FromComparison(PathComparison.For(host.Os)));
        string realRepoRoot = Links.RealPath(manifest.RepoRoot);
        foreach (ModuleDeclaration module in manifest.Modules)
        {
            foreach (PlacementDeclaration declaration in module.Placements)
            {
                string sourcePath = Path.GetFullPath(Path.Combine(manifest.RepoRoot, declaration.Source));
                RequireInsideRepo(manifest, declaration, sourcePath, realRepoRoot, host.Os);
                string? target = host.Os == HostOs.Windows ? declaration.WindowsTarget : declaration.LinuxTarget;
                if (target is null)
                {
                    continue;
                }

                string resolved = PathTokens.Resolve(
                    target,
                    host,
                    token => new HearthException($"{manifest.Path}: {declaration.Describe()}: the token '{token}' in target '{target}' is not defined on {host.Os}."));
                if (!Path.IsPathFullyQualified(resolved))
                {
                    throw new HearthException($"{manifest.Path}: {declaration.Describe()}: the target '{target}' is not an absolute path. Start it with a token such as {{home}}.");
                }

                string targetPath = Path.GetFullPath(resolved);
                foreach (Placement placement in Expand(module.Name, sourcePath, targetPath, declaration.OnlyIfParentExists))
                {
                    RequireInsideRepo(manifest, declaration, placement.SourcePath, realRepoRoot, host.Os);
                    if (!claimed.TryAdd(placement.TargetPath, declaration))
                    {
                        throw new HearthException($"{manifest.Path}: {claimed[placement.TargetPath].Describe()} and {declaration.Describe()} both place {placement.TargetPath}.");
                    }

                    placements.Add(placement);
                }
            }
        }

        return placements;
    }

    private static void RequireInsideRepo(Manifest manifest, PlacementDeclaration declaration, string sourcePath, string realRepoRoot, HostOs os)
    {
        string realSource = Links.RealPath(sourcePath);
        if (!PathComparison.IsWithin(realSource, realRepoRoot, os))
        {
            throw new HearthException($"{manifest.Path}: {declaration.Describe()}: the source {sourcePath} resolves through a link to {realSource}, which is outside the repo.");
        }
    }

    private static IEnumerable<Placement> Expand(string module, string sourcePath, string targetPath, bool onlyIfParentExists)
    {
        if (!Directory.Exists(sourcePath))
        {
            return [new Placement(module, sourcePath, targetPath, targetPath, onlyIfParentExists)];
        }

        return Directory.EnumerateFiles(sourcePath, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(sourcePath, file))
            .Order(StringComparer.Ordinal)
            .Select(relative => new Placement(module, Path.Combine(sourcePath, relative), Path.Combine(targetPath, relative), Path.TrimEndingDirectorySeparator(targetPath), onlyIfParentExists));
    }
}
