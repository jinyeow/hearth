namespace Hearth;

public static class StateLock
{
    public const string FileName = "hearth.lock";

    public static FileStream Acquire(string stateDirectory)
    {
        TargetWriter.CreatePrivateFolder(stateDirectory);
        string path = Path.Combine(stateDirectory, FileName);
        FileStreamOptions options = new() { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = TargetWriter.PrivateFile;
        }

        try
        {
            return new FileStream(path, options);
        }
        catch (IOException exception)
        {
            throw new HearthException($"could not take the lock {path}. Another hearth run may hold it: {exception.Message}", exception);
        }
    }
}
