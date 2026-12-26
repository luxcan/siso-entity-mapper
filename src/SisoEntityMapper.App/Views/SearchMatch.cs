namespace SisoEntityMapper.App.Views;

/// <summary>How a sheet's search looks in a column's text, so its cells highlight what the search matched there.</summary>
public enum SearchMatch
{
    /// <summary>Anywhere, as typed (an entity's name or type).</summary>
    Text,

    /// <summary>Anywhere, as typed or normalized (a SISO name).</summary>
    SisoName,

    /// <summary>From the start, field by field (a SISO code).</summary>
    Code,

    /// <summary>Only as a whole (a SISO version).</summary>
    Whole,
}
