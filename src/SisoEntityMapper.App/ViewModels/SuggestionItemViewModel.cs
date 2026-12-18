using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One row of the SISO Entity Type autocomplete popup.</summary>
/// <param name="suggestion">The suggested entry.</param>
/// <param name="path">Its whole name (a custom entry's worked out from its code).</param>
/// <param name="country">Its country's name, or null while the Country table is not read yet.</param>
public sealed partial class SuggestionItemViewModel(Suggestion suggestion, string path, string? country) : ObservableObject
{
    private const string Separator = " · ";

    public string Code { get; } = suggestion.Entry.Code.ToString();

    /// <summary>The country, then the whole SISO name, shown on hover.</summary>
    public string HoverText { get; } = JoinKnown(country, path);

    /// <summary>The entity's own name, shown first so it is never cut off.</summary>
    public string OwnName { get; } = SisoNameParts.Of(path).Own;

    /// <summary>
    /// The grey line under the own name: the country, then the levels above it, e.g. "Australia (AUS) · Fighter/Air Defense",
    /// so the many look-alike entries (one "Fighter/Air Defense" per country) can be told apart. Empty when neither is known.
    /// </summary>
    public string ContextLine { get; } = JoinKnown(country, SisoNameParts.Of(path).Parent);

    public bool IsCustom { get; } = suggestion.Entry.IsCustom;

    public bool IsUsedHere { get; } = suggestion.Usage == UsageTag.UsedHere;

    /// <summary>"Used Here", "Used By System A, System C", or empty.</summary>
    public string UsageText { get; } = suggestion.UsageText;

    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }

    private static string JoinKnown(params string?[] parts) =>
        string.Join(Separator, parts.Where(p => !string.IsNullOrEmpty(p)));
}
