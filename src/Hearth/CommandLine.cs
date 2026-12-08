namespace Hearth;

public sealed record CommandLine(string Verb, string? Repo, bool Force, bool Backup, IReadOnlyList<string> Arguments)
{
    public static CommandLine Parse(string[] args, IReadOnlyCollection<string> verbs)
    {
        string? verb = null;
        string? repo = null;
        bool force = false;
        bool backup = false;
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
            else if (arg is "--force" or "-f")
            {
                force = true;
            }
            else if (arg == "--backup")
            {
                backup = true;
            }
            else if (arg == "--version")
            {
                throw new HearthException($"--version takes no other arguments. {Usage(verbs)}");
            }
            else if (arg.StartsWith('-'))
            {
                throw new HearthException($"Unknown option '{arg}'. {Usage(verbs)}");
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
            throw new HearthException(Usage(verbs));
        }

        if (force && verb is not ("apply" or "capture"))
        {
            throw new HearthException($"--force applies only to 'hearth apply' and 'hearth capture'. {Usage(verbs)}");
        }

        if (backup && verb != "apply")
        {
            throw new HearthException($"--backup applies only to 'hearth apply'. {Usage(verbs)}");
        }

        return new CommandLine(verb, repo, force, backup, arguments);
    }

    private static string Usage(IReadOnlyCollection<string> verbs)
    {
        return $"Usage: hearth <{string.Join('|', verbs)}> [module...] [--repo <path>] [--force] [--backup] | hearth --version";
    }
}
