namespace Hearth;

public enum PlanAction
{
    Add,
    Modify,
    Drift,
    Conflict,
    Unchanged,
}

public sealed record PlanEntry(Placement Placement, PlanAction Action);

public sealed record Plan(IReadOnlyList<PlanEntry> Entries)
{
    public bool HasConflict => Entries.Any(entry => entry.Action == PlanAction.Conflict);

    public bool HasChanges => Entries.Any(entry => entry.Action is not (PlanAction.Unchanged or PlanAction.Drift));

    public static Plan Create(IReadOnlyList<Placement> placements, State state, HostOs os)
    {
        return new Plan(placements.Select(placement => new PlanEntry(placement, Classify(placement, state, os))).ToList());
    }

    public int Count(PlanAction action)
    {
        return Entries.Count(entry => entry.Action == action);
    }

    private static PlanAction Classify(Placement placement, State state, HostOs os)
    {
        StateEntry? recorded = state.Find(placement.TargetPath, os);
        if (!File.Exists(placement.TargetPath) || recorded is null)
        {
            return PlanAction.Add;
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
