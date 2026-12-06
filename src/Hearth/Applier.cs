using System.Security.Cryptography;

namespace Hearth;

public static class Applier
{
    public const string ContentFolderName = "content";

    public static void Apply(Plan plan, Manifest manifest, State state, HostEnvironment host)
    {
        State current = state;
        foreach (PlanEntry entry in plan.Entries.Where(entry => entry.Action == PlanAction.Add))
        {
            Placement placement = entry.Placement;
            byte[] content = File.ReadAllBytes(placement.SourcePath);
            string hash = Convert.ToHexStringLower(SHA256.HashData(content));
            StoreContent(hash, content, host);
            TargetWriter.Write(placement.TargetPath, content);
            string source = Path.GetRelativePath(manifest.RepoRoot, placement.SourcePath).Replace('\\', '/');
            current = current.With(new StateEntry(placement.TargetPath, placement.Module, source, hash), host.Os);
            current.Save(host);
        }
    }

    private static void StoreContent(string hash, byte[] content, HostEnvironment host)
    {
        string path = Path.Combine(host.StateDirectory, ContentFolderName, hash);
        if (!File.Exists(path))
        {
            TargetWriter.Write(path, content);
        }
    }
}
