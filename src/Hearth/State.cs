using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Hearth;

public sealed record StateEntry(string Target, string Module, string Source, string Sha256, string? TargetRoot = null)
{
    internal static bool HasRequiredFields([NotNullWhen(true)] StateEntry? entry)
    {
        return entry is not null
            && entry.Target is not null
            && entry.Module is not null
            && entry.Source is not null
            && entry.Sha256 is not null;
    }
}

public sealed record State(int Version, string Repo, IReadOnlyList<StateEntry> Entries)
{
    public const int SupportedVersion = 1;
    public const string FileName = "state.json";

    internal static readonly JsonSerializerOptions SerializerOptions = new()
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

        if (!state.Entries.All(StateEntry.HasRequiredFields))
        {
            throw new HearthException($"{path}: each entry needs 'target', 'module', 'source' and 'sha256'.");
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
        State without = Without(entry.Target, os);
        return without with { Entries = [.. without.Entries, entry] };
    }

    public State Without(string target, HostOs os)
    {
        StringComparison comparison = PathComparison.For(os);
        return this with { Entries = Entries.Where(entry => !string.Equals(entry.Target, target, comparison)).ToList() };
    }

    public void Save(HostEnvironment host)
    {
        string path = Path.Combine(host.StateDirectory, FileName);
        TargetWriter.Write(path, JsonSerializer.SerializeToUtf8Bytes(this, SerializerOptions), TargetWriter.PrivateFile);
    }
}
