namespace Hearth;

public static class Program
{
    public static int Main(string[] args)
    {
        return Cli.Run(args, HostEnvironment.FromCurrentProcess());
    }
}
