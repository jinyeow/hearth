using System.Globalization;

namespace Hearth;

public sealed record CommandLine(string Verb, string? Repo, bool Force, bool Backup, int? Keep, IReadOnlyList<string> Arguments)
{
    public const int DefaultKeep = 5;

    public static CommandLine Parse(string[] args, IReadOnlyCollection<string> verbs)
    {
        string? verb = null;
        string? repo = null;
        bool force = false;
        bool backup = false;
        int? keep = null;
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
            else if (arg == "--keep")
            {
                if (index + 1 >= args.Length || !int.TryParse(args[++index], NumberStyles.None, CultureInfo.InvariantCulture, out int count))
                {
                    throw new HearthException($"--keep needs a whole number of 0 or more. {Usage(verbs)}");
                }

                keep = count;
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

        if (keep is not null && verb != "prune-backups")
        {
            throw new HearthException($"--keep applies only to 'hearth prune-backups'. {Usage(verbs)}");
        }

        if (verb == "prune-backups" && arguments.Count > 0)
        {
            throw new HearthException($"'hearth prune-backups' takes no module names. {Usage(verbs)}");
        }

        if (verb == "prune-backups" && repo is not null)
        {
            throw new HearthException($"'hearth prune-backups' takes no --repo. {Usage(verbs)}");
        }

        return new CommandLine(verb, repo, force, backup, keep, arguments);
    }

    private static string Usage(IReadOnlyCollection<string> verbs)
    {
        return $"Usage: hearth <{string.Join('|', verbs)}> [module...] [--repo <path>] [--force] [--backup] [--keep <n>] | hearth --version";
    }
}
