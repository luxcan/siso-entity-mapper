using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One row of the SISO Entity Type autocomplete popup.</summary>
/// <param name="suggestion">The suggested entry.</param>
/// <param name="path">Its whole name (a custom entry's worked out from its code).</param>
public sealed partial class SuggestionItemViewModel(Suggestion suggestion, string path) : ObservableObject
{
    public string Code { get; } = suggestion.Entry.Code.ToString();

    /// <summary>The whole SISO name (hover text).</summary>
    public string Name { get; } = path;

    /// <summary>The entity's own name, shown first so it is never cut off.</summary>
    public string OwnName { get; } = SisoNameParts.Of(path).Own;

    /// <summary>The levels above it, shown in grey under the own name; empty for a top level.</summary>
    public string ParentName { get; } = SisoNameParts.Of(path).Parent;

    public bool IsCustom { get; } = suggestion.Entry.IsCustom;

    public bool IsUsedHere { get; } = suggestion.Usage == UsageTag.UsedHere;

    /// <summary>"Used Here", "Used By System A, System C", or empty.</summary>
    public string UsageText { get; } = suggestion.UsageText;

    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }
}
