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
        foreach (IGrouping<string, PlanEntry> module in plan.Entries
            .Where(entry => entry.Action != PlanAction.Unchanged)
            .GroupBy(entry => entry.Placement.Module))
        {
            output.WriteLine(module.Key);
            foreach (PlanEntry entry in module)
            {
                output.WriteLine($"  {Label(entry.Action).PadRight(ActionWidth)}{DisplayPath(entry.Placement.TargetPath, host)}");
            }
        }

        output.WriteLine();
        output.WriteLine($"Plan: {plan.Count(PlanAction.Add)} to add, 0 to modify, 0 to delete, 0 unmanaged, 0 drift, 0 conflict, {plan.Count(PlanAction.Unchanged)} unchanged.");
    }

    private static string Label(PlanAction action)
    {
        return action switch
        {
            PlanAction.Add => "+ add",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "No label for this plan action."),
        };
    }

    private static string DisplayPath(string path, HostEnvironment host)
    {
        StringComparison comparison = PathComparison.For(host.Os);
        string home = Path.TrimEndingDirectorySeparator(host.Home);
        if (path.Equals(home, comparison))
        {
            return "~";
        }

        return path.StartsWith(home + Path.DirectorySeparatorChar, comparison)
            ? "~" + path[home.Length..]
            : path;
    }
}
