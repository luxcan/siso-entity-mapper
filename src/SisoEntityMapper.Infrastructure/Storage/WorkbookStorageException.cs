namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>A storage operation on an open workbook failed. The message is shown to the user.</summary>
public sealed class WorkbookStorageException : Exception
{
    public WorkbookStorageException()
    {
    }

    public WorkbookStorageException(string message)
        : base(message)
    {
    }

    public WorkbookStorageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
