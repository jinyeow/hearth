namespace Hearth;

public static class Cli
{
    private static readonly string[] Verbs = ["plan", "apply", "import"];

    public static int Run(string[] args, HostEnvironment host)
    {
        try
        {
            CommandLine commandLine = CommandLine.Parse(args, Verbs);
            Manifest manifest = ManifestLoader.Load(RepoLocator.FindManifest(commandLine.Repo, host));
            return commandLine.Verb switch
            {
                "plan" => RunPlan(manifest, host),
                "apply" => RunApply(manifest, host),
                _ => 0,
            };
        }
        catch (HearthException exception)
        {
            host.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    private static int RunPlan(Manifest manifest, HostEnvironment host)
    {
        Plan plan = Plan.Create(PlacementResolver.Resolve(manifest, host), State.Load(manifest.RepoRoot, host), manifest.RepoRoot, host.Os);
        PlanPrinter.Write(plan, manifest, host);
        if (plan.HasConflict)
        {
            return 3;
        }

        return plan.HasChanges ? 2 : 0;
    }

    private static int RunApply(Manifest manifest, HostEnvironment host)
    {
        State state = State.Load(manifest.RepoRoot, host);
        Plan plan = Plan.Create(PlacementResolver.Resolve(manifest, host), state, manifest.RepoRoot, host.Os);
        PlanPrinter.Write(plan, manifest, host);
        if (plan.HasConflict)
        {
            return 3;
        }

        Applier.Apply(plan, manifest, state, host);
        return 0;
    }
}
