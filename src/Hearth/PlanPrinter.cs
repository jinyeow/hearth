namespace Hearth;

public static class PlanPrinter
{
    private const int ActionWidth = 13;

    public static void Write(Plan plan, Manifest manifest, HostEnvironment host)
    {
        TextWriter output = host.Output;
        output.WriteLine($"Repo:  {DisplayPath(manifest.RepoRoot, host)}  ({Path.GetFileName(manifest.Path)})");
        output.WriteLine($"State: {DisplayPath(host.StateDirectory, host)}");
        output.WriteLine();
        WriteEntries(plan.Entries.Where(entry => entry.Action != PlanAction.Unchanged).ToList(), host);
        output.WriteLine();
        output.WriteLine($"Plan: {plan.Count(PlanAction.Add)} to add, {plan.Count(PlanAction.Modify)} to modify, {plan.Count(PlanAction.Delete)} to delete, {plan.Count(PlanAction.Unmanaged)} unmanaged, {plan.Count(PlanAction.Drift)} drift, {plan.Count(PlanAction.Conflict)} conflict, {Skipped(plan)}{plan.Count(PlanAction.Unchanged)} unchanged.");
        if (plan.HasConflict)
        {
            output.WriteLine($"Apply is blocked by {plan.Count(PlanAction.Conflict)} conflict. `hearth apply --force` makes the repo win.");
        }
    }

    public static void WriteEntries(IReadOnlyList<PlanEntry> listed, HostEnvironment host)
    {
        int targetWidth = listed.Select(entry => DisplayPath(entry.Placement.TargetPath, host).Length).DefaultIfEmpty(0).Max() + 2;
        foreach (IGrouping<string, PlanEntry> module in listed.GroupBy(entry => entry.Placement.Module))
        {
            host.Output.WriteLine(module.Key);
            foreach (PlanEntry entry in module)
            {
                string target = DisplayPath(entry.Placement.TargetPath, host);
                string? note = Note(entry);
                host.Output.WriteLine(note is null
                    ? $"  {Label(entry.Action).PadRight(ActionWidth)}{target}"
                    : $"  {Label(entry.Action).PadRight(ActionWidth)}{target.PadRight(targetWidth)}{note}");
            }
        }
    }

    private static string Label(PlanAction action)
    {
        return action switch
        {
            PlanAction.Add => "+ add",
            PlanAction.Modify => "~ modify",
            PlanAction.Delete => "- delete",
            PlanAction.Unmanaged => "! unmanaged",
            PlanAction.Drift => "* drift",
            PlanAction.Conflict => "x conflict",
            PlanAction.Skipped => "? skip",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "No label for this plan action."),
        };
    }

    private static string? Note(PlanEntry entry)
    {
        return entry.Action switch
        {
            PlanAction.Unmanaged => $"exists, not in State: run `hearth import {entry.Placement.Module}` or `hearth apply --force`",
            PlanAction.Delete => entry.UnderLinkedFolder
                ? "removed from the repo; under a linked folder, so apply only drops it from State"
                : "removed from the repo",
            PlanAction.Drift => "edited on this machine; apply keeps it",
            PlanAction.Skipped => "the parent folder does not exist",
            PlanAction.Conflict => entry.UnderLinkedFolder
                ? "changed in the repo and on this machine; under a linked folder, so `hearth apply --force` only drops it from State"
                : "changed in the repo and on this machine",
            _ => null,
        };
    }

    private static string Skipped(Plan plan)
    {
        int skipped = plan.Count(PlanAction.Skipped);
        return skipped == 0 ? string.Empty : $"{skipped} skipped, ";
    }

    public static string DisplayPath(string path, HostEnvironment host)
    {
        string home = Path.TrimEndingDirectorySeparator(host.Home);
        return PathComparison.IsWithin(path, home, host.Os)
            ? Path.Join("~", path[home.Length..])
            : path;
    }
}
