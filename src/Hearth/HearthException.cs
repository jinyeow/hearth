namespace Hearth;

public class HearthException : Exception
{
    public HearthException()
    {
    }

    public HearthException(string message)
        : base(message)
    {
    }

    public HearthException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
