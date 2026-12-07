namespace Hearth;

public static class PathComparison
{
    public static StringComparison For(HostOs os)
    {
        return os == HostOs.Windows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    }

    public static bool IsWithin(string path, string folder, HostOs os)
    {
        StringComparison comparison = For(os);
        string trimmedPath = Path.TrimEndingDirectorySeparator(path);
        string trimmedFolder = Path.TrimEndingDirectorySeparator(folder);
        string prefix = Path.EndsInDirectorySeparator(trimmedFolder) ? trimmedFolder : trimmedFolder + Path.DirectorySeparatorChar;
        return string.Equals(trimmedPath, trimmedFolder, comparison) || trimmedPath.StartsWith(prefix, comparison);
    }
}
