using System.Globalization;

namespace Hearth;

public static class Applier
{
    public const string ContentFolderName = "content";

    public const string BackupFolderName = "backups";

    private const string BackupTimestampFormat = "yyyyMMdd'T'HHmmssfff'Z'";

    public static void Apply(Plan plan, Manifest manifest, State state, HostEnvironment host)
    {
        State current = RecordUnchanged(plan, manifest, state, host);
        foreach (PlanEntry entry in plan.Entries.Where(entry => entry.Action == PlanAction.Delete))
        {
            if (!entry.UnderLinkedFolder)
            {
                if (File.Exists(entry.Placement.TargetPath))
                {
                    TargetWriter.Delete(entry.Placement.TargetPath);
                }

                TargetWriter.RemoveEmptyFolders(entry.Placement.TargetPath, entry.Placement.TargetRoot, host.Os);
            }

            current = current.Without(entry.Placement.TargetPath, host.Os);
            current.Save(host);
        }

        foreach (PlanEntry entry in plan.Entries.Where(entry => entry.Action is PlanAction.Add or PlanAction.Modify))
        {
            Placement placement = entry.Placement;
            byte[] content = File.ReadAllBytes(placement.SourcePath);
            string hash = ContentHash.Of(content);
            StoreContent(hash, content, host);
            StateEntry recorded = Record(placement, manifest, hash);
            WriteIntent.Record(recorded, host);
            Links.RemoveAbove(placement, host.Home, host.Os);
            TargetWriter.Write(placement.TargetPath, content, TargetWriter.ModeOf(placement.SourcePath));
            current = current.With(recorded, host.Os);
            current.Save(host);
        }

        WriteIntent.Clear(host);
    }

    public static IReadOnlyList<Placement> Import(Plan plan, Manifest manifest, State state, HostEnvironment host)
    {
        State current = RecordUnchanged(plan, manifest, state, host);
        List<Placement> imported = [];
        foreach (PlanEntry entry in plan.Entries.Where(entry => entry.Action == PlanAction.Unmanaged))
        {
            Placement placement = entry.Placement;
            byte[] content = File.ReadAllBytes(placement.TargetPath);
            string hash = ContentHash.Of(content);
            StoreContent(hash, content, host);
            current = current.With(Record(placement, manifest, hash), host.Os);
            current.Save(host);
            imported.Add(placement);
        }

        return imported;
    }

    public static IReadOnlyList<StateEntry> Capture(Plan plan, Manifest manifest, State state, HostEnvironment host)
    {
        State current = RecordUnchanged(plan, manifest, state, host);
        List<StateEntry> captured = [];
        foreach (PlanEntry entry in plan.Entries.Where(entry => entry.Action == PlanAction.Drift))
        {
            Placement placement = entry.Placement;
            byte[] content = File.ReadAllBytes(placement.TargetPath);
            string hash = ContentHash.Of(content);
            StoreContent(hash, content, host);
            TargetWriter.Write(Links.RealPath(placement.SourcePath), content, TargetWriter.ModeOf(placement.TargetPath));
            StateEntry recorded = Record(placement, manifest, hash);
            current = current.With(recorded, host.Os);
            current.Save(host);
            captured.Add(recorded);
        }

        return captured;
    }

    public static void BackUp(IEnumerable<PlanEntry> entries, HostEnvironment host)
    {
        string backupFolder = Path.Combine(
            host.StateDirectory,
            BackupFolderName,
            DateTime.UtcNow.ToString(BackupTimestampFormat, CultureInfo.InvariantCulture));
        foreach (PlanEntry entry in entries.Where(entry => Links.IsReadableFile(entry.Placement.TargetPath)))
        {
            BackUp(entry.Placement.TargetPath, backupFolder);
        }
    }

    public static (IReadOnlyList<string> Deleted, int Kept) PruneBackups(int keep, HostEnvironment host)
    {
        string backupsFolder = Path.Combine(host.StateDirectory, BackupFolderName);
        if (new DirectoryInfo(backupsFolder).LinkTarget is not null)
        {
            throw new HearthException($"{backupsFolder} is a link. Remove it and run hearth again.");
        }

        List<string> backups = Directory.EnumerateDirectories(backupsFolder)
            .Select(path => Path.GetFileName(path))
            .Where(name => DateTime.TryParseExact(name, BackupTimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .Order(StringComparer.Ordinal)
            .ToList();
        List<string> deleted = backups.Take(Math.Max(0, backups.Count - keep)).ToList();
        foreach (string name in deleted)
        {
            Directory.Delete(Path.Combine(backupsFolder, name), recursive: true);
        }

        return (deleted, backups.Count - deleted.Count);
    }

    private static void BackUp(string target, string backupFolder)
    {
        string relative = Path.GetRelativePath(Path.GetPathRoot(target)!, target);
        string root = string.Join('_', Path.GetPathRoot(target)!.Split(['\\', '/', ':', '?'], StringSplitOptions.RemoveEmptyEntries));
        TargetWriter.Write(Path.Combine(backupFolder, root, relative), File.ReadAllBytes(target), TargetWriter.PrivateFile);
    }

    private static State RecordUnchanged(Plan plan, Manifest manifest, State state, HostEnvironment host)
    {
        State current = state;
        foreach (PlanEntry entry in plan.Entries.Where(entry => entry.Action == PlanAction.Unchanged))
        {
            Placement placement = entry.Placement;
            byte[] content = File.ReadAllBytes(placement.TargetPath);
            string hash = ContentHash.Of(content);
            StateEntry? recorded = current.Find(placement.TargetPath, host.Os);
            if (recorded?.Sha256 != hash || !string.Equals(recorded.TargetRoot, placement.TargetRoot, PathComparison.For(host.Os)))
            {
                StoreContent(hash, content, host);
                current = current.With(Record(placement, manifest, hash), host.Os);
                current.Save(host);
            }
        }

        return current;
    }

    private static StateEntry Record(Placement placement, Manifest manifest, string hash)
    {
        string source = Path.GetRelativePath(manifest.RepoRoot, placement.SourcePath).Replace('\\', '/');
        return new StateEntry(placement.TargetPath, placement.Module, source, hash, placement.TargetRoot);
    }

    private static void StoreContent(string hash, byte[] content, HostEnvironment host)
    {
        string path = Path.Combine(host.StateDirectory, ContentFolderName, hash);
        if (!File.Exists(path))
        {
            TargetWriter.Write(path, content, TargetWriter.PrivateFile);
        }
    }
}
