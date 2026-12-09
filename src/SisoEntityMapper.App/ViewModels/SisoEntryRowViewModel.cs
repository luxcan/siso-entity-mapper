using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One row of the SISO Entity List. Imported rows are read-only. Custom rows can be renamed, and their code changed
/// while no system uses it. A pending row is the add-row placeholder; typing a code into it adds a custom entry.
/// </summary>
public sealed partial class SisoEntryRowViewModel : ObservableObject
{
    private readonly SisoListSheetViewModel _sheet;

    /// <summary>
    /// Never called: it only exists because the WPF grid offers its add row only for item types with a public
    /// parameterless constructor. The sheet view supplies real new rows through the grid's AddingNewItem event.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public SisoEntryRowViewModel()
    {
        throw new NotSupportedException("Rows are created by their sheet.");
    }

    internal SisoEntryRowViewModel(SisoListSheetViewModel sheet, SisoEntry? entry, int? sheetRow)
    {
        _sheet = sheet;
        Entry = entry;
        SheetRow = sheetRow;
    }

    public SisoEntry? Entry { get; private set; }

    public bool IsPending => Entry is null;

    public int? SheetRow { get; private set; }

    public string Code
    {
        get => Entry?.Code.ToString() ?? string.Empty;
        set => _sheet.SetCode(this, value);
    }

    public string Name
    {
        get => Entry?.Name ?? string.Empty;
        set => _sheet.Rename(this, value);
    }

    public bool IsCustom => Entry?.IsCustom == true;

    public string SourceText => Entry is null ? string.Empty : Entry.IsCustom ? Strings.Custom : Strings.Imported;

    public int? Kind => Entry?.Code.Kind;

    public int? Domain => Entry?.Code.Domain;

    public int? Country => Entry?.Code.Country;

    public int? Category => Entry?.Code.Category;

    public int? Subcategory => Entry?.Code.Subcategory;

    public int? Specific => Entry?.Code.Specific;

    public int? Extra => Entry?.Code.Extra;

    public bool IsUsed => UsedBy.Count > 0;

    /// <summary>Systems that map the code directly, in tab order.</summary>
    public IReadOnlyList<string> UsedBy { get; private set; } = [];

    public string UsedByText => Entry is null ? string.Empty : IsUsed ? string.Join(", ", UsedBy) : Strings.NotUsed;

    /// <summary>A custom code that a system uses cannot change (its name still can).</summary>
    public bool IsCodeLocked => IsCustom && IsUsed;

    public string CheckText { get; private set; } = string.Empty;

    /// <summary>The custom-entry Check is not OK (amber).</summary>
    public bool HasCheckWarning { get; private set; }

    [RelayCommand]
    private void Delete() => _sheet.DeleteEntries([this]);

    internal void Update(SisoEntry entry, int sheetRow, IReadOnlyList<string> usedBy, string checkText)
    {
        Entry = entry;
        SheetRow = sheetRow;
        UsedBy = usedBy;
        CheckText = checkText;
        HasCheckWarning = checkText.Length > 0 && checkText != Core.Checks.CustomEntryCheck.OkText;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Re-reads every property (to undo a rejected edit).</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);
}
