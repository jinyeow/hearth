namespace Hearth;

public sealed record CommandLine(string Verb, string? Repo, IReadOnlyList<string> Arguments)
{
    public static CommandLine Parse(string[] args, IReadOnlyCollection<string> verbs)
    {
        string? verb = null;
        string? repo = null;
        List<string> arguments = [];
        for (int index = 0; index < args.Length; index++)
        {
            string arg = args[index];
            if (arg == "--repo")
            {
                if (index + 1 >= args.Length)
                {
                    throw new HearthException("--repo needs a path.");
                }

                repo = args[++index];
            }
            else if (verb is null)
            {
                verb = arg;
            }
            else
            {
                arguments.Add(arg);
            }
        }

        if (verb is null || !verbs.Contains(verb))
        {
            throw new HearthException($"Usage: hearth <{string.Join('|', verbs)}> [module...] [--repo <path>]");
        }

        return new CommandLine(verb, repo, arguments);
    }
}
