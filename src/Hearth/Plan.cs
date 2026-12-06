namespace Hearth;

public enum PlanAction
{
    Add,
}

public sealed record PlanEntry(Placement Placement, PlanAction Action);

public sealed record Plan(IReadOnlyList<PlanEntry> Entries)
{
    public bool HasChanges => Entries.Count > 0;

    public static Plan Create(IReadOnlyList<Placement> placements)
    {
        return new Plan(placements.Select(placement => new PlanEntry(placement, PlanAction.Add)).ToList());
    }

    public int Count(PlanAction action)
    {
        return Entries.Count(entry => entry.Action == action);
    }
}
