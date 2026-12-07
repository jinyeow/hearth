using Microsoft.Win32.SafeHandles;

namespace Hearth;

public static class Links
{
    public static string? Topmost(Placement placement, string home, HostOs os)
    {
        string? above = LinkedFoldersAbove(placement.TargetRoot, home, os).LastOrDefault();
        if (above is not null)
        {
            if (!IsUnder(placement.TargetRoot, home, os))
            {
                throw new HearthException($"{placement.TargetPath}: the folder {above} is a link outside the home folder, so hearth does not replace it. Replace the link with a real folder, or change the target.");
            }

            return above;
        }

        string relative = Path.GetRelativePath(placement.TargetRoot, placement.TargetPath);
        string current = placement.TargetRoot;
        if (IsLink(current))
        {
            return current;
        }

        if (relative == ".")
        {
            return null;
        }

        foreach (string segment in relative.Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, segment);
            if (IsLink(current))
            {
                return current;
            }
        }

        return null;
    }

    public static bool HasLinkedFolder(string target, string home, HostOs os)
    {
        return LinkedFoldersAbove(target, home, os).Any();
    }

    public static void RemoveAbove(Placement placement, string home, HostOs os)
    {
        string? link = Topmost(placement, home, os);
        if (link is null)
        {
            return;
        }

        try
        {
            FileSystemInfo info = Directory.Exists(link) ? new DirectoryInfo(link) : new FileInfo(link);
            if (os == HostOs.Windows)
            {
                info.Attributes &= ~FileAttributes.ReadOnly;
            }

            info.Delete();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new HearthException($"could not remove the link {link}: {exception.Message}", exception);
        }
    }

    public static bool IsReadableFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        if (new FileInfo(path).LinkTarget is null)
        {
            return true;
        }

        try
        {
            using SafeFileHandle handle = File.OpenHandle(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }

    private static IEnumerable<string> LinkedFoldersAbove(string path, string home, HostOs os)
    {
        StringComparison comparison = PathComparison.For(os);
        if (string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(home), comparison))
        {
            yield break;
        }

        string bound = IsUnder(path, home, os) ? Path.TrimEndingDirectorySeparator(home) : Path.GetPathRoot(path)!;
        for (DirectoryInfo? folder = Directory.GetParent(path);
            folder is not null && !string.Equals(Path.TrimEndingDirectorySeparator(folder.FullName), Path.TrimEndingDirectorySeparator(bound), comparison);
            folder = folder.Parent)
        {
            if (folder.LinkTarget is not null)
            {
                yield return folder.FullName;
            }
        }
    }

    private static bool IsUnder(string path, string home, HostOs os)
    {
        return path.StartsWith(Path.TrimEndingDirectorySeparator(home) + Path.DirectorySeparatorChar, PathComparison.For(os));
    }

    private static bool IsLink(string path)
    {
        FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
        return info.LinkTarget is not null;
    }
}
