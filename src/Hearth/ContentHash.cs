using System.Security.Cryptography;

namespace Hearth;

public static class ContentHash
{
    public static string Of(byte[] content)
    {
        return Convert.ToHexStringLower(SHA256.HashData(content));
    }

    public static string OfFile(string path)
    {
        return Of(File.ReadAllBytes(path));
    }
}
