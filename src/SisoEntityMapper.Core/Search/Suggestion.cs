namespace SisoEntityMapper.Core.Search;

/// <summary>One autocomplete row: the entry, whether it is custom, and who already uses it.</summary>
public sealed record Suggestion(SisoEntry Entry, UsageTag Usage, IReadOnlyList<string> UsedBySystems)
{
    /// <summary>"Used Here", "Used by System A, System C", or empty.</summary>
    public string UsageText => Usage switch
    {
        UsageTag.UsedHere => "Used Here",
        UsageTag.UsedElsewhere => "Used by " + string.Join(", ", UsedBySystems),
        _ => string.Empty,
    };
}
