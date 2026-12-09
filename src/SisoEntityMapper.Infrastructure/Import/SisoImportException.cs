namespace SisoEntityMapper.Infrastructure.Import;

/// <summary>The file could not be imported at all. The message names the file and the reason, and is shown to the user.</summary>
public sealed class SisoImportException : Exception
{
    public SisoImportException()
    {
    }

    public SisoImportException(string message)
        : base(message)
    {
    }

    public SisoImportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
