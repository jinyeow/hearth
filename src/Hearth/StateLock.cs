namespace Hearth;

public static class StateLock
{
    public const string FileName = "hearth.lock";

    public static FileStream Acquire(string stateDirectory)
    {
        TargetWriter.CreatePrivateFolder(stateDirectory);
        string path = Path.Combine(stateDirectory, FileName);
        if (new FileInfo(path).LinkTarget is not null)
        {
            throw new HearthException($"{path} is a link. Remove it and run hearth again.");
        }

        FileStream stream;
        try
        {
            stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException exception)
        {
            throw new HearthException($"could not take the lock {path}. Another hearth run may hold it: {exception.Message}", exception);
        }

        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(stream.SafeFileHandle, TargetWriter.PrivateFile);
        }

        return stream;
    }
}
