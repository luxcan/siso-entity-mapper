using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One row of the SISO Entity Type autocomplete popup.</summary>
public sealed partial class SuggestionItemViewModel(Suggestion suggestion) : ObservableObject
{
    public string Code { get; } = suggestion.Entry.Code.ToString();

    public string Name { get; } = suggestion.Entry.Name;

    public bool IsCustom { get; } = suggestion.Entry.IsCustom;

    public bool IsUsedHere { get; } = suggestion.Usage == UsageTag.UsedHere;

    /// <summary>"Used Here", "Used By System A, System C", or empty.</summary>
    public string UsageText { get; } = suggestion.UsageText;

    [ObservableProperty]
    public partial bool IsHighlighted { get; set; }
}
