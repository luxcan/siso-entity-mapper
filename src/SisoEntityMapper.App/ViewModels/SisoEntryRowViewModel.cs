using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One row of the SISO Entity List. Imported rows are read-only. Custom rows can be renamed, and their code changed
/// field by field (Kind … Extra) while no system uses it.
/// </summary>
public sealed partial class SisoEntryRowViewModel : ObservableObject, ICellTextCheck
{
    private readonly SisoListSheetViewModel _sheet;

    // Searched on every keystroke across tens of thousands of rows: computed once per entry.
    private string? _searchCode;
    private string? _searchName;

    internal SisoEntryRowViewModel(SisoListSheetViewModel sheet, SisoEntry? entry, int? sheetRow)
    {
        _sheet = sheet;
        Entry = entry;
        SheetRow = sheetRow;
    }

    public SisoEntry? Entry { get; private set; }

    public int? SheetRow { get; private set; }

    public string Code => Entry?.Code.ToString() ?? string.Empty;

    public string Name
    {
        get => Entry?.Name ?? string.Empty;
        set => _sheet.Rename(this, value);
    }

    public bool IsCustom => Entry?.IsCustom == true;

    public string SourceText => Entry is null ? string.Empty : Entry.IsCustom ? Strings.Custom : Strings.Imported;

    public int? Kind
    {
        get => Entry?.Code.Kind;
        set => _sheet.SetField(this, 0, value);
    }

    public int? Domain
    {
        get => Entry?.Code.Domain;
        set => _sheet.SetField(this, 1, value);
    }

    public int? Country
    {
        get => Entry?.Code.Country;
        set => _sheet.SetField(this, 2, value);
    }

    public int? Category
    {
        get => Entry?.Code.Category;
        set => _sheet.SetField(this, 3, value);
    }

    public int? Subcategory
    {
        get => Entry?.Code.Subcategory;
        set => _sheet.SetField(this, 4, value);
    }

    public int? Specific
    {
        get => Entry?.Code.Specific;
        set => _sheet.SetField(this, 5, value);
    }

    public int? Extra
    {
        get => Entry?.Code.Extra;
        set => _sheet.SetField(this, 6, value);
    }

    public bool IsUsed => UsedBy.Count > 0;

    /// <summary>Systems that map the code directly, in tab order.</summary>
    public IReadOnlyList<string> UsedBy { get; private set; } = [];

    public string UsedByText => Entry is null ? string.Empty : IsUsed ? string.Join(", ", UsedBy) : Strings.NotUsed;

    /// <summary>A custom code that a system uses cannot change (its name still can).</summary>
    public bool IsCodeLocked => IsCustom && IsUsed;

    public string CheckText { get; private set; } = string.Empty;

    /// <summary>The custom-entry Check is not OK (amber).</summary>
    public bool HasCheckWarning { get; private set; }

    public string? CheckCellText(int column, string? text) => _sheet.CheckCellText(this, column, text);

    /// <summary>Whether the row matches a normalized search (<see cref="SisoSuggestionService.Normalize"/>).</summary>
    internal bool MatchesSearch(string normalizedQuery)
    {
        if (normalizedQuery.Length == 0)
        {
            return true;
        }

        _searchCode ??= Code;
        _searchName ??= Name.ToLowerInvariant();
        return SisoSuggestionService.Matches(normalizedQuery, _searchCode, _searchName);
    }

    [RelayCommand]
    private void Delete() => _sheet.DeleteEntries([this]);

    /// <summary>Right-click Add Custom Entity: starts from this row's code.</summary>
    [RelayCommand]
    private void AddCustomEntity() => _sheet.AddCustomEntityCommand.Execute(this);

    internal void Update(SisoEntry entry, int sheetRow, IReadOnlyList<string> usedBy, string checkText)
    {
        Entry = entry;
        _searchCode = null;
        _searchName = null;
        SheetRow = sheetRow;
        UsedBy = usedBy;
        CheckText = checkText;
        HasCheckWarning = checkText.Length > 0 && checkText != Core.Checks.CustomEntryCheck.OkText;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Re-reads every property (to undo a rejected edit).</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}
