using System.Reflection;

namespace Hearth;

public static class Cli
{
    private static readonly string[] Verbs = ["plan", "apply", "import", "capture", "prune-backups"];

    public static int Run(string[] args, HostEnvironment host)
    {
        if (args is ["--version"])
        {
            string version = typeof(Cli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
            host.Output.WriteLine($"hearth {version}");
            return 0;
        }

        try
        {
            host = host.WithOverrides();
            CommandLine commandLine = CommandLine.Parse(args, Verbs);
            if (commandLine.Verb == "prune-backups")
            {
                return RunPruneBackups(commandLine.Keep ?? CommandLine.DefaultKeep, host);
            }

            Manifest manifest = ManifestLoader.Load(RepoLocator.FindManifest(commandLine.Repo, host), host.Os);
            RequireKnownModules(manifest, commandLine.Arguments);
            IReadOnlyList<Placement> placements = PlacementResolver.Resolve(manifest, host);
            using FileStream? stateLock = commandLine.Verb == "plan" ? null : StateLock.Acquire(host.StateDirectory);
            State state = State.Load(manifest.RepoRoot, host);
            if (!string.Equals(state.Repo, manifest.RepoRoot, PathComparison.For(host.Os)))
            {
                host.Error.WriteLine($"warning: the State was written from the repo {state.Repo}. This run uses {manifest.RepoRoot}.");
                state = state with { Repo = manifest.RepoRoot };
            }

            state = commandLine.Verb == "plan" ? WriteIntent.Reconcile(state, host) : WriteIntent.Settle(state, host);

            Plan plan = Plan.Create(placements, state, commandLine.Arguments, manifest.RepoRoot, host.Home, host.Os);
            return commandLine.Verb switch
            {
                "plan" => RunPlan(plan, manifest, host),
                "apply" => RunApply(plan, manifest, state, host, commandLine),
                "capture" => RunCapture(commandLine.Force ? plan.MachineWins() : plan, manifest, state, host),
                _ => RunImport(plan, manifest, state, host),
            };
        }
        catch (UsageException exception)
        {
            host.Error.WriteLine($"error: {exception.Message}");
            return 2;
        }
        catch (Exception exception) when (exception is HearthException or IOException or UnauthorizedAccessException)
        {
            host.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    private static void RequireKnownModules(Manifest manifest, IReadOnlyList<string> modules)
    {
        foreach (string module in modules)
        {
            if (!manifest.Modules.Any(declared => declared.Name == module))
            {
                string declaredNames = string.Join(", ", manifest.Modules.Select(declared => declared.Name));
                throw new HearthException($"{manifest.Path}: no module named '{module}'. The Manifest declares: {declaredNames}.");
            }
        }
    }

    private static int RunPlan(Plan plan, Manifest manifest, HostEnvironment host)
    {
        PlanPrinter.Write(plan, manifest, host);
        if (plan.HasConflict)
        {
            return 3;
        }

        return plan.HasChanges ? 2 : 0;
    }

    private static int RunApply(Plan plan, Manifest manifest, State state, HostEnvironment host, CommandLine commandLine)
    {
        if (commandLine.Force)
        {
            plan = plan.RepoWins();
        }

        PlanPrinter.Write(plan, manifest, host);
        if (plan.HasConflict)
        {
            return 3;
        }

        if (commandLine.Backup)
        {
            Applier.BackUp(plan.Replaced, host);
        }

        Applier.Apply(plan, manifest, state, host);
        return plan.Count(PlanAction.Unmanaged) > 0 ? 3 : 0;
    }

    private static int RunPruneBackups(int keep, HostEnvironment host)
    {
        if (!Directory.Exists(Path.Combine(host.StateDirectory, Applier.BackupFolderName)))
        {
            host.Output.WriteLine("Prune: 0 deleted, 0 kept.");
            return 0;
        }

        using FileStream stateLock = StateLock.Acquire(host.StateDirectory);
        (IReadOnlyList<string> deleted, int kept) = Applier.PruneBackups(keep, host);
        foreach (string name in deleted)
        {
            host.Output.WriteLine($"deleted {name}");
        }

        host.Output.WriteLine($"Prune: {deleted.Count} deleted, {kept} kept.");
        return 0;
    }

    private static int RunImport(Plan plan, Manifest manifest, State state, HostEnvironment host)
    {
        IReadOnlyList<Placement> imported = Applier.Import(plan, manifest, state, host);
        foreach (Placement placement in imported)
        {
            host.Output.WriteLine($"imported {PlanPrinter.DisplayPath(placement.TargetPath, host)} into module {placement.Module}");
        }

        host.Output.WriteLine($"Import: {imported.Count} imported.");
        return 0;
    }

    private static int RunCapture(Plan plan, Manifest manifest, State state, HostEnvironment host)
    {
        List<PlanEntry> conflicts = plan.Entries.Where(entry => entry.Action == PlanAction.Conflict && !entry.Removed).ToList();
        if (conflicts.Count > 0)
        {
            PlanPrinter.WriteEntries(conflicts, host);
            host.Output.WriteLine($"Capture is blocked by {conflicts.Count} conflict. `hearth capture --force` makes this machine win.");
            return 3;
        }

        IReadOnlyList<(string RepoFile, IReadOnlyList<PlanEntry> Entries)> disagreeing = plan.DriftDisagreeingOnARepoFile(host.Os);
        if (disagreeing.Count > 0)
        {
            string realRepoRoot = Links.RealPath(manifest.RepoRoot);
            foreach ((string repoFile, IReadOnlyList<PlanEntry> entries) in disagreeing)
            {
                List<string> targets = entries.Select(entry => PlanPrinter.DisplayPath(entry.Placement.TargetPath, host)).ToList();
                string named = $"{string.Join(", ", targets[..^1])} and {targets[^1]}";
                string relative = Path.GetRelativePath(realRepoRoot, repoFile).Replace('\\', '/');
                host.Output.WriteLine($"Capture is blocked: {named} hold different content for {relative}.");
            }

            return 3;
        }

        IReadOnlyList<StateEntry> captured = Applier.Capture(plan, manifest, state, host);
        foreach (StateEntry entry in captured)
        {
            host.Output.WriteLine($"captured {PlanPrinter.DisplayPath(entry.Target, host)} into {entry.Source} (module {entry.Module})");
        }

        host.Output.WriteLine($"Capture: {captured.Count} captured.");
        return 0;
    }
}
