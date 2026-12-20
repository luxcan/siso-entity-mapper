namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>The password does not open the file, or the file is not an encrypted workbook. The two cannot be told apart.</summary>
internal sealed class WrongPasswordException : Exception
{
    public WrongPasswordException()
        : base("Wrong password, or this isn't a SISO Entity Mapper workbook.")
    {
    }

    public WrongPasswordException(string message)
        : base(message)
    {
    }

    public WrongPasswordException(Exception innerException)
        : base("Wrong password, or this isn't a SISO Entity Mapper workbook.", innerException)
    {
    }

    public WrongPasswordException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
