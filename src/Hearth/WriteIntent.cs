using System.Text.Json;

namespace Hearth;

public static class WriteIntent
{
    public const string FileName = "pending.json";

    public static void Record(StateEntry entry, HostEnvironment host)
    {
        TargetWriter.Write(PathIn(host), JsonSerializer.SerializeToUtf8Bytes(entry, State.SerializerOptions), TargetWriter.PrivateFile);
    }

    public static State Reconcile(State state, HostEnvironment host)
    {
        string path = PathIn(host);
        if (!File.Exists(path))
        {
            return state;
        }

        StateEntry entry = Read(path);
        return Links.IsReadableFile(entry.Target) && ContentHash.OfFile(entry.Target) == entry.Sha256
            ? state.With(entry, host.Os)
            : state;
    }

    public static State Settle(State state, HostEnvironment host)
    {
        if (!File.Exists(PathIn(host)))
        {
            return state;
        }

        State settled = Reconcile(state, host);
        settled.Save(host);
        Clear(host);
        return settled;
    }

    public static void Clear(HostEnvironment host)
    {
        File.Delete(PathIn(host));
    }

    private static StateEntry Read(string path)
    {
        StateEntry? entry;
        try
        {
            entry = JsonSerializer.Deserialize<StateEntry>(File.ReadAllText(path), State.SerializerOptions);
        }
        catch (JsonException exception)
        {
            throw new HearthException($"{path}: invalid pending write: {exception.Message}", exception);
        }

        if (entry is null || entry.Target is null || entry.Module is null || entry.Source is null || entry.Sha256 is null)
        {
            throw new HearthException($"{path}: a pending write needs 'target', 'module', 'source' and 'sha256'.");
        }

        return entry;
    }

    private static string PathIn(HostEnvironment host)
    {
        return Path.Combine(host.StateDirectory, FileName);
    }
}
