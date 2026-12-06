namespace Hearth;

public static class Cli
{
    private static readonly string[] Verbs = ["plan", "apply", "import"];

    public static int Run(string[] args, HostEnvironment host)
    {
        try
        {
            CommandLine commandLine = CommandLine.Parse(args, Verbs);
            ManifestLoader.Load(RepoLocator.FindManifest(commandLine.Repo, host));
            return 0;
        }
        catch (HearthException exception)
        {
            host.Error.WriteLine($"error: {exception.Message}");
            return 1;
        }
    }
}
