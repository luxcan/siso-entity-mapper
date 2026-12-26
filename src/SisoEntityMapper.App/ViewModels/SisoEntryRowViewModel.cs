using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One row of the SISO Entity List. Imported rows are read-only. Custom rows can be renamed, and their code changed
/// in the code cell while no system uses it (Kind … Extra only show its fields). A pending row is a new one (Add Custom Entity) whose code is
/// not saved yet. The SISO name shows as the entity's own name, with the levels above it in Parent.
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

    /// <summary>A new row whose code is not saved yet.</summary>
    public bool IsPending => Entry is null;

    /// <summary>The row that already has the code a new row's refused code would take (highlighted while the card shows).</summary>
    [ObservableProperty]
    public partial bool IsMatch { get; internal set; }

    /// <summary>A new row whose typed code was refused: the row shows red until the code is fixed or the row discarded.</summary>
    [ObservableProperty]
    public partial bool IsRefused { get; internal set; }

    public int? SheetRow { get; private set; }

    /// <summary>The Kind divider the row sits under when grouped, e.g. "Platform · Kind 1".</summary>
    public string GroupKind { get; private set; } = Core.Sheets.SisoGroup.NotListedLabel;

    /// <summary>The Domain divider, e.g. "Land · Domain 1:1".</summary>
    public string GroupDomain { get; private set; } = string.Empty;

    /// <summary>The Category divider, e.g. "Tank · Category 1:1:*:1".</summary>
    public string GroupCategory { get; private set; } = string.Empty;

    internal long GroupOrder { get; private set; } = Core.Sheets.SisoGroup.NotListed.Order;

    /// <summary>Its place in a grouped list: its sheet row, or just after the row a new row was added below.</summary>
    internal double SortRow { get; private set; } = double.MaxValue;

    /// <summary>Puts the row in its group, sorted by <paramref name="sortRow"/> within it.</summary>
    internal void SetGroup(Core.Sheets.SisoGroup group, double sortRow)
    {
        (GroupKind, GroupDomain, GroupCategory, GroupOrder, SortRow) = (group.KindLabel, group.DomainLabel, group.CategoryLabel, group.Order, sortRow);
    }

    /// <summary>A new row added below <paramref name="near"/>: same group, sorted just after it, so it opens where the user right-clicked.</summary>
    internal void SetGroupNear(SisoEntryRowViewModel near) =>
        (GroupKind, GroupDomain, GroupCategory, GroupOrder, SortRow) = (near.GroupKind, near.GroupDomain, near.GroupCategory, near.GroupOrder, near.SortRow + 0.5);

    /// <summary>The code; typing it is how a new row becomes a custom entity, and how an unused custom entry's code changes.</summary>
    public string Code
    {
        get => Entry?.Code.ToString() ?? string.Empty;
        set => _sheet.SetCode(this, value);
    }

    /// <summary>The whole SISO name as stored, e.g. "Motorcycle › Generic Sport/Street (Mid-Size)" (hover text, search).</summary>
    /// <remarks>A custom entry's is worked out from its code each time, so it follows renames of the entries above it.</remarks>
    public string FullName => Entry is null ? string.Empty : _sheet.SisoPathOf(Entry);

    /// <summary>The entity's own name, e.g. "Generic Sport/Street (Mid-Size)"; a custom entity's is all that is stored.</summary>
    public string Name
    {
        get => SisoNameParts.Of(FullName).Own;
        set => _sheet.Rename(this, value);
    }

    /// <summary>The levels above the entity, e.g. "Motorcycle"; for a custom entity, its nearest entry above by code.</summary>
    public string Parent => SisoNameParts.Of(FullName).Parent;

    public bool IsCustom => Entry?.IsCustom == true;

    /// <summary>Custom for custom entries and for a new row (it will be one), Imported otherwise.</summary>
    public string SourceText => Entry is null || Entry.IsCustom ? Strings.Custom : Strings.Imported;

    /// <summary>The SISO-REF-010 version that added the type to the workbook, e.g. "v38"; blank for custom entries.</summary>
    public string AddedWithText => ShortVersion(AddedWithTip ?? string.Empty);

    /// <summary>That version in full, e.g. "SISO-REF-010-v38 (2026-11-16)" (hover text); null when there is none.</summary>
    public string? AddedWithTip => string.IsNullOrEmpty(Entry?.AddedWith) ? null : Entry.AddedWith;

    /// <summary>The SISO-REF-010 version that deprecated the type, e.g. "v38"; blank when the type itself is not deprecated.</summary>
    public string DeprecatedWithText => ShortVersion(DeprecatedWithTip ?? string.Empty);

    /// <summary>That version in full (hover text); null when there is none.</summary>
    public string? DeprecatedWithTip => string.IsNullOrEmpty(Entry?.DeprecatedWith) ? null : Entry.DeprecatedWith;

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

    public CellProblem? CheckCellText(int column, string? text) => _sheet.CheckCellText(this, column, text);

    /// <summary>
    /// Whether the row matches a search: its code by the normalized query (<see cref="SisoSuggestionService.Normalize"/>),
    /// its name by that or by the text as typed (<paramref name="term"/>, so "Mk.2" finds "Mk.2"), or the version that added or deprecated it by the whole of it ("v38").
    /// </summary>
    internal bool MatchesSearch(string normalizedQuery, string term)
    {
        if (normalizedQuery.Length == 0)
        {
            return true;
        }

        _searchCode ??= Code;
        _searchName ??= FullName.ToLowerInvariant();
        return SisoSuggestionService.Matches(normalizedQuery, _searchCode, _searchName, term)
            || SearchHighlights.IsWhole(AddedWithText, term)
            || SearchHighlights.IsWhole(DeprecatedWithText, term);
    }

    /// <summary>"SISO-REF-010-v38 (2026-11-16)" → "v38"; a version of another form is kept as it is.</summary>
    private static string ShortVersion(string version)
    {
        const string prefix = "SISO-REF-010-";
        return version.StartsWith(prefix, StringComparison.Ordinal) ? version[prefix.Length..].Split(" (")[0] : version;
    }

    [RelayCommand]
    private void Delete() => _sheet.DeleteEntries([this]);

    /// <summary>Right-click Add Custom Entity: starts from this row's code.</summary>
    [RelayCommand]
    private void AddCustomEntity() => _sheet.AddCustomEntityCommand.Execute(this);

    /// <summary>Whether SISO-REF-010 still stands behind the entry; current for a new row.</summary>
    public SisoStatus Status { get; private set; }

    /// <summary>"Current" (grey), "Deprecated", "Country Deprecated" … (amber); blank on a new row, which has no type yet.</summary>
    public string StatusText => Entry is null ? string.Empty : SisoStatusTexts.Of(Status);

    /// <summary>Why the status is not current (hover text); empty when it is.</summary>
    public string StatusTip { get; private set; } = string.Empty;

    public bool IsNotCurrent => Status != SisoStatus.Current;

    internal void SetStatus(SisoStatus status, string tip)
    {
        Status = status;
        StatusTip = tip;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusTip));
        OnPropertyChanged(nameof(IsNotCurrent));
    }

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

    /// <summary>The systems that map the code, after mappings changed elsewhere; false when they are the same as before.</summary>
    internal bool SetUsedBy(IReadOnlyList<string> usedBy)
    {
        if (usedBy.SequenceEqual(UsedBy, StringComparer.Ordinal))
        {
            return false;
        }

        UsedBy = usedBy;
        OnPropertyChanged(nameof(UsedBy));
        OnPropertyChanged(nameof(UsedByText));
        OnPropertyChanged(nameof(IsUsed));
        OnPropertyChanged(nameof(IsCodeLocked));
        return true;
    }

    /// <summary>Re-reads every property (to undo a rejected edit).</summary>
    internal void Refresh() => OnPropertyChanged(string.Empty);

    /// <summary>An entry above it was renamed: its Parent and whole name (and what search matches) change.</summary>
    internal void RefreshPath()
    {
        _searchName = null;
        OnPropertyChanged(nameof(FullName));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Parent));
    }
}
