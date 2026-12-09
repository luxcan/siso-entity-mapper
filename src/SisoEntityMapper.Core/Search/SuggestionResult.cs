namespace SisoEntityMapper.Core.Search;

/// <summary>The best <see cref="Items"/> out of <see cref="Total"/> matches, with the popup header text.</summary>
public sealed record SuggestionResult(IReadOnlyList<Suggestion> Items, int Total)
{
    public string HeaderText => Total > Items.Count
        ? $"Showing {Items.Count} Of {Total} · Keep Typing To Narrow"
        : Total == 1 ? "1 Match" : $"{Total} Matches";
}
