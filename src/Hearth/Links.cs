namespace Hearth;

public static class Links
{
    public static string? Topmost(Placement placement)
    {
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
        StringComparison comparison = PathComparison.For(os);
        string homeFolder = Path.TrimEndingDirectorySeparator(home);
        string bound = target.StartsWith(homeFolder + Path.DirectorySeparatorChar, comparison) ? homeFolder : Path.GetPathRoot(target)!;
        for (DirectoryInfo? folder = Directory.GetParent(target);
            folder is not null && !string.Equals(Path.TrimEndingDirectorySeparator(folder.FullName), Path.TrimEndingDirectorySeparator(bound), comparison);
            folder = folder.Parent)
        {
            if (folder.LinkTarget is not null)
            {
                return true;
            }
        }

        return false;
    }

    public static void RemoveAbove(Placement placement)
    {
        string? link = Topmost(placement);
        if (link is null)
        {
            return;
        }

        try
        {
            if (Directory.Exists(link))
            {
                Directory.Delete(link, recursive: false);
            }
            else
            {
                File.Delete(link);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new HearthException($"could not remove the link {link}: {exception.Message}", exception);
        }
    }

    private static bool IsLink(string path)
    {
        FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
        return info.LinkTarget is not null;
    }
}
