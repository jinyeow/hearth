namespace Hearth;

public enum PlanAction
{
    Add,
    Unchanged,
}

public sealed record PlanEntry(Placement Placement, PlanAction Action);

public sealed record Plan(IReadOnlyList<PlanEntry> Entries)
{
    public bool HasChanges => Entries.Any(entry => entry.Action != PlanAction.Unchanged);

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
        return File.Exists(placement.TargetPath) && state.Find(placement.TargetPath, os) is not null
            ? PlanAction.Unchanged
            : PlanAction.Add;
    }
}
