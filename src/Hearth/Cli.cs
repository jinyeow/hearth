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
            return commandLine.Verb == "plan" ? RunPlan(manifest, host) : 0;
        }
        catch (HearthException exception)
        {
            host.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }

    private static int RunPlan(Manifest manifest, HostEnvironment host)
    {
        Plan plan = Plan.Create(PlacementResolver.Resolve(manifest, host));
        PlanPrinter.Write(plan, manifest, host);
        return plan.HasChanges ? 2 : 0;
    }
}
