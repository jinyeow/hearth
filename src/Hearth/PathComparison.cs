namespace Hearth;

public static class PathComparison
{
    public static StringComparison For(HostOs os)
    {
        return os == HostOs.Windows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    }
}
