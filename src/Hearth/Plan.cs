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

public sealed record PlanEntry(Placement Placement, PlanAction Action);

public sealed record Plan(IReadOnlyList<PlanEntry> Entries)
{
    public bool HasConflict => Entries.Any(entry => entry.Action == PlanAction.Conflict);

    public bool HasChanges => Entries.Any(entry => entry.Action is not (PlanAction.Unchanged or PlanAction.Drift));

    public static Plan Create(IReadOnlyList<Placement> placements, State state, string repoRoot, HostOs os)
    {
        StringComparison comparison = PathComparison.For(os);
        List<PlanEntry> entries = placements.Select(placement => new PlanEntry(placement, Classify(placement, state, os))).ToList();
        foreach (StateEntry stale in state.Entries.Where(entry => !placements.Any(placement => string.Equals(placement.TargetPath, entry.Target, comparison))))
        {
            Placement placement = new(stale.Module, Path.Combine(repoRoot, stale.Source), stale.Target);
            entries.Add(new PlanEntry(placement, ClassifyStale(stale)));
        }

        return new Plan(entries);
    }

    public Plan For(IReadOnlyCollection<string> modules)
    {
        return modules.Count == 0
            ? this
            : new Plan(Entries.Where(entry => modules.Contains(entry.Placement.Module)).ToList());
    }

    public int Count(PlanAction action)
    {
        return Entries.Count(entry => entry.Action == action);
    }

    private static PlanAction ClassifyStale(StateEntry stale)
    {
        return File.Exists(stale.Target) && ContentHash.OfFile(stale.Target) != stale.Sha256
            ? PlanAction.Conflict
            : PlanAction.Delete;
    }

    private static PlanAction Classify(Placement placement, State state, HostOs os)
    {
        if (!File.Exists(placement.TargetPath))
        {
            return PlanAction.Add;
        }

        StateEntry? recorded = state.Find(placement.TargetPath, os);
        if (recorded is null)
        {
            return PlanAction.Unmanaged;
        }

        bool sourceChanged = ContentHash.OfFile(placement.SourcePath) != recorded.Sha256;
        bool targetChanged = ContentHash.OfFile(placement.TargetPath) != recorded.Sha256;
        return (sourceChanged, targetChanged) switch
        {
            (false, false) => PlanAction.Unchanged,
            (true, false) => PlanAction.Modify,
            (false, true) => PlanAction.Drift,
            (true, true) => PlanAction.Conflict,
        };
    }
}
