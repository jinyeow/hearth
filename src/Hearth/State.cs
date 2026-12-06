using System.Text.Json;

namespace Hearth;

public sealed record StateEntry(string Target, string Module, string Source, string Sha256);

public sealed record State(int Version, string Repo, IReadOnlyList<StateEntry> Entries)
{
    public const int SupportedVersion = 1;
    public const string FileName = "state.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static State Load(string repoRoot, HostEnvironment host)
    {
        string path = Path.Combine(host.StateDirectory, FileName);
        if (!File.Exists(path))
        {
            return new State(SupportedVersion, repoRoot, []);
        }

        State? state;
        try
        {
            state = JsonSerializer.Deserialize<State>(File.ReadAllText(path), SerializerOptions);
        }
        catch (JsonException exception)
        {
            throw new HearthException($"{path}: invalid State file: {exception.Message}", exception);
        }

        if (state is null || state.Version != SupportedVersion || state.Entries is null)
        {
            throw new HearthException($"{path}: the State file must have 'version' {SupportedVersion} and an 'entries' list.");
        }

        return state;
    }

    public StateEntry? Find(string target, HostOs os)
    {
        StringComparison comparison = PathComparison.For(os);
        return Entries.FirstOrDefault(entry => string.Equals(entry.Target, target, comparison));
    }

    public State With(StateEntry entry, HostOs os)
    {
        StringComparison comparison = PathComparison.For(os);
        List<StateEntry> entries = Entries.Where(existing => !string.Equals(existing.Target, entry.Target, comparison)).ToList();
        entries.Add(entry);
        return this with { Entries = entries };
    }

    public void Save(HostEnvironment host)
    {
        string path = Path.Combine(host.StateDirectory, FileName);
        TargetWriter.Write(path, JsonSerializer.SerializeToUtf8Bytes(this, SerializerOptions));
    }
}
