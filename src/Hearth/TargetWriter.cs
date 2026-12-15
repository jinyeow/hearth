namespace Hearth;

public static class TargetWriter
{
    public const UnixFileMode PrivateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public static UnixFileMode ModeOf(string path)
    {
        return OperatingSystem.IsWindows() ? default : File.GetUnixFileMode(path);
    }

    public static void CreatePrivateFolder(string path)
    {
        Directory.CreateDirectory(path);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    public static void Write(string path, byte[] content, UnixFileMode mode)
    {
        string folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        string temporary = Path.Combine(folder, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.hearth-tmp");
        try
        {
            File.WriteAllBytes(temporary, content);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temporary, mode);
            }

            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            File.Delete(temporary);
            throw new HearthException($"could not write {path}: {exception.Message}", exception);
        }
    }

    public static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new HearthException($"could not delete {path}: {exception.Message}", exception);
        }
    }

    public static void RemoveEmptyFolders(string deletedPath, string root, HostOs os)
    {
        string? folder = Path.GetDirectoryName(deletedPath);
        while (folder is not null
            && !string.Equals(folder, root, PathComparison.For(os))
            && PathComparison.IsWithin(folder, root, os)
            && new DirectoryInfo(folder).LinkTarget is null
            && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            try
            {
                Directory.Delete(folder);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new HearthException($"could not remove the empty folder {folder}: {exception.Message}", exception);
            }

            folder = Path.GetDirectoryName(folder);
        }
    }
}
