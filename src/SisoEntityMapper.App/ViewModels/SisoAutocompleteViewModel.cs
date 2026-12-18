using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The suggestion popup of one SISO Entity Type cell edit. The typed text is the cell value; the popup only offers
/// codes to replace it with. Searching always covers the whole SISO Entity List (imported + custom).
/// </summary>
public sealed partial class SisoAutocompleteViewModel : ObservableObject
{
    private readonly SystemSheetViewModel _sheet;
    private string _query = string.Empty;

    internal SisoAutocompleteViewModel(SystemSheetViewModel sheet)
    {
        _sheet = sheet;
    }

    public ObservableCollection<SuggestionItemViewModel> Items { get; } = [];

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    [ObservableProperty]
    public partial string HeaderText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasNoMatch { get; private set; }

    [ObservableProperty]
    public partial bool CanAddAsCustom { get; private set; }

    [ObservableProperty]
    public partial string AddAsCustomText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial int HighlightIndex { get; private set; } = -1;

    /// <summary>The code of the highlighted row, or null.</summary>
    public string? HighlightedCode => HighlightIndex >= 0 ? Items[HighlightIndex].Code : null;

    /// <summary>The text in the cell changed: search again, highlight the best match and show it in the formula bar.</summary>
    public void Update(string? text)
    {
        _sheet.CellValue = text ?? string.Empty;
        _query = text?.Trim() ?? string.Empty;
        Items.Clear();
        if (_query.Length == 0)
        {
            Close();
            return;
        }

        SuggestionResult result = _sheet.Suggest(_query);
        foreach (Suggestion suggestion in result.Items)
        {
            Items.Add(new SuggestionItemViewModel(suggestion, _sheet.SisoPathOf(suggestion.Entry), _sheet.SisoCountryOf(suggestion.Entry)));
        }

        HeaderText = string.Format(CultureInfo.CurrentCulture, Strings.SuggestionHeader, result.HeaderText);
        HasNoMatch = result.Total == 0;
        CanAddAsCustom = _sheet.CanAddAsCustom(_query);
        AddAsCustomText = string.Format(CultureInfo.CurrentCulture, Strings.AddAsCustomFormat, _query);
        SetHighlight(Items.Count > 0 ? 0 : -1);
        IsOpen = true;
    }

    /// <summary>Up/Down: moves the highlight, stopping at the first and last row.</summary>
    public void MoveHighlight(int delta)
    {
        if (Items.Count > 0)
        {
            SetHighlight(Math.Clamp(HighlightIndex + delta, 0, Items.Count - 1));
        }
    }

    public void Highlight(SuggestionItemViewModel item) => SetHighlight(Items.IndexOf(item));

    /// <summary>Adds the typed code as a custom entry named "New Custom Entity"; true when it was added.</summary>
    public bool AddTypedAsCustom()
    {
        bool added = CanAddAsCustom && _sheet.AddCustomEntry(_query);
        Close();
        return added;
    }

    public void Close() => IsOpen = false;

    private void SetHighlight(int index)
    {
        for (int i = 0; i < Items.Count; i++)
        {
            Items[i].IsHighlighted = i == index;
        }

        HighlightIndex = index;
        OnPropertyChanged(nameof(HighlightedCode));
    }
}
