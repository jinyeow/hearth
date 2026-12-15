namespace Hearth;

public sealed record Manifest(string Path, string RepoRoot, IReadOnlyList<ModuleDeclaration> Modules);

public sealed record ModuleDeclaration(string Name, IReadOnlyList<PlacementDeclaration> Placements);

public sealed record PlacementDeclaration(string Module, int Index, string Source, string? WindowsTarget, string? LinuxTarget, bool OnlyIfParentExists = false)
{
    public string Describe() => $"modules.{Module}[{Index}] (source '{Source}')";
}
