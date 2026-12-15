namespace Hearth;

public enum PlanAction
{
    Add,
    Modify,
    Delete,
    Unmanaged,
    Drift,
    Conflict,
    Unchanged,
}

public sealed record PlanEntry(Placement Placement, PlanAction Action, bool Removed, bool UnderLinkedFolder);

public sealed record Plan(IReadOnlyList<PlanEntry> Entries)
{
    public bool HasConflict => Entries.Any(entry => entry.Action == PlanAction.Conflict);

    public bool HasChanges => Entries.Any(entry => entry.Action is not (PlanAction.Unchanged or PlanAction.Drift));

    public static Plan Create(IReadOnlyList<Placement> placements, State state, IReadOnlyCollection<string> modules, string repoRoot, string home, HostOs os)
    {
        StringComparison comparison = PathComparison.For(os);
        bool InScope(string module) => modules.Count == 0 || modules.Contains(module);
        List<PlanEntry> entries = placements
            .Where(placement => InScope(placement.Module))
            .Select(placement => new PlanEntry(placement, Classify(placement, state, home, os), Removed: false, UnderLinkedFolder: false))
            .ToList();
        foreach (StateEntry stale in state.Entries.Where(entry => InScope(entry.Module) && !placements.Any(placement => string.Equals(placement.TargetPath, entry.Target, comparison))))
        {
            Placement placement = new(stale.Module, Path.Combine(repoRoot, stale.Source), stale.Target, FolderRootOf(stale.Target, placements, os));
            entries.Add(new PlanEntry(placement, ClassifyStale(stale), Removed: true, Links.HasLinkedFolder(stale.Target, home, os)));
        }

        return new Plan(entries);
    }

    public IReadOnlyList<PlanEntry> Replaced =>
        Entries.Where(entry => entry.Action is PlanAction.Modify or PlanAction.Delete).ToList();

    public Plan MachineWins()
    {
        return new Plan(Entries.Select(entry => entry.Action == PlanAction.Conflict && !entry.Removed
            ? entry with { Action = PlanAction.Drift }
            : entry).ToList());
    }

    public IReadOnlyList<(string RepoFile, IReadOnlyList<PlanEntry> Entries)> DriftDisagreeingOnARepoFile(HostOs os)
    {
        StringComparer comparer = os == HostOs.Windows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        return Entries
            .Where(entry => entry.Action == PlanAction.Drift)
            .GroupBy(entry => Links.RealPath(entry.Placement.SourcePath), comparer)
            .Where(group => group.Select(entry => ContentHash.OfFile(entry.Placement.TargetPath)).Distinct().Count() > 1)
            .Select(group => (group.Key, (IReadOnlyList<PlanEntry>)group.ToList()))
            .ToList();
    }

    public Plan RepoWins()
    {
        return new Plan(Entries.Select(entry => entry.Action is PlanAction.Unmanaged or PlanAction.Conflict
            ? entry with { Action = entry.Removed ? PlanAction.Delete : PlanAction.Modify }
            : entry).ToList());
    }

    public int Count(PlanAction action)
    {
        return Entries.Count(entry => entry.Action == action);
    }

    private static string FolderRootOf(string staleTarget, IReadOnlyList<Placement> placements, HostOs os)
    {
        StringComparison comparison = PathComparison.For(os);
        return placements
            .Where(placement => !string.Equals(placement.TargetPath, placement.TargetRoot, comparison)
                && PathComparison.IsWithin(staleTarget, placement.TargetRoot, os))
            .Select(placement => placement.TargetRoot)
            .MaxBy(root => root.Length) ?? staleTarget;
    }

    private static PlanAction ClassifyStale(StateEntry stale)
    {
        return Links.IsReadableFile(stale.Target) && ContentHash.OfFile(stale.Target) != stale.Sha256
            ? PlanAction.Conflict
            : PlanAction.Delete;
    }

    private static PlanAction Classify(Placement placement, State state, string home, HostOs os)
    {
        if (Links.Topmost(placement, home, os) is not null)
        {
            return PlanAction.Modify;
        }

        if (!File.Exists(placement.TargetPath))
        {
            return PlanAction.Add;
        }

        StateEntry? recorded = state.Find(placement.TargetPath, os);
        if (recorded is null)
        {
            return PlanAction.Unmanaged;
        }

        string sourceHash = ContentHash.OfFile(placement.SourcePath);
        string targetHash = ContentHash.OfFile(placement.TargetPath);
        bool sameMode = TargetWriter.ModeOf(placement.SourcePath) == TargetWriter.ModeOf(placement.TargetPath);
        if (sourceHash == targetHash)
        {
            return sameMode ? PlanAction.Unchanged : PlanAction.Modify;
        }

        return (sourceHash != recorded.Sha256, targetHash != recorded.Sha256) switch
        {
            (true, false) => PlanAction.Modify,
            (false, true) => PlanAction.Drift,
            _ => PlanAction.Conflict,
        };
    }
}
