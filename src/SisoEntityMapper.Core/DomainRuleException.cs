namespace SisoEntityMapper.Core;

/// <summary>A user action broke a workbook rule (duplicate name, unknown id, invalid value). The message is shown to the user.</summary>
public sealed class DomainRuleException : Exception
{
    public DomainRuleException()
    {
    }

    public DomainRuleException(string message)
        : base(message)
    {
    }

    public DomainRuleException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
