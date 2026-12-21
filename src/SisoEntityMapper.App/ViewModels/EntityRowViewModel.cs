using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One row of a system sheet. Setters hand the typed value to the sheet, which applies it through the workbook;
/// the getters always show what the workbook holds. A value the workbook would refuse is caught on its cell first
/// (<see cref="ICellTextCheck"/>), so the cell keeps it with the reason beside it.
/// A pending row is the add-row placeholder after the user started typing; it becomes an entity once it has a name.
/// </summary>
public sealed partial class EntityRowViewModel : ObservableObject, ICellTextCheck
{
    private readonly SystemSheetViewModel _sheet;

    /// <summary>
    /// Never called: it only exists because the WPF grid offers its add row only for item types with a public
    /// parameterless constructor. The sheet view supplies real new rows through the grid's AddingNewItem event.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public EntityRowViewModel()
    {
        throw new NotSupportedException("Rows are created by their sheet.");
    }

    internal EntityRowViewModel(SystemSheetViewModel sheet, NativeEntity? entity)
    {
        _sheet = sheet;
        Entity = entity;
        Invalid = new InvalidCustomValues(sheet, this);
    }

    public NativeEntity? Entity { get; private set; }

    public bool IsPending => Entity is null;

    public CellProblem? CheckCellText(int column, string? text) => _sheet.CheckCellText(this, column, text);

    /// <summary>Row number, counted from 1 for the first entity; null while pending.</summary>
    public int? SheetRow { get; private set; }

    public string Name
    {
        get => Entity?.Name ?? string.Empty;
        set => _sheet.SetName(this, value);
    }

    public string EntityType
    {
        get => Entity?.EntityType.Value ?? string.Empty;
        set => _sheet.SetEntityType(this, value);
    }

    public string SisoText
    {
        get => Entity?.SisoText ?? string.Empty;
        set => _sheet.SetSisoText(this, value);
    }

    /// <summary>A custom column value, bound as "[columnId]".</summary>
    public string this[long columnId]
    {
        get => Entity?.CustomValues.GetValueOrDefault(columnId, string.Empty) ?? string.Empty;
        set => _sheet.SetCustomValue(this, columnId, value);
    }

    /// <summary>Whether a custom value does not fit its column type, bound as "Invalid[columnId]".</summary>
    public InvalidCustomValues Invalid { get; private set; }



    /// <summary>The SISO type's own name, e.g. "F-16C"; the levels above it are in <see cref="SisoFullName"/> (hover text, copy).</summary>
    public string SisoName => SisoNameParts.Of(SisoFullName).Own;

    /// <summary>The whole SISO name as stored, e.g. "Fighter/Air Defense › F-16 Fighting Falcon › F-16C".</summary>
    public string SisoFullName { get; private set; } = string.Empty;

    /// <summary>The SISO type is a custom entry (blue bold).</summary>
    public bool IsCustomSiso { get; private set; }

    /// <summary>"Current", "Deprecated", "Country Deprecated" … for the row's SISO type; blank when it has none in the list.</summary>
    public string StatusText { get; private set; } = string.Empty;

    /// <summary>Why the SISO status is not current (hover text); empty when it is.</summary>
    public string StatusTip { get; private set; } = string.Empty;

    /// <summary>The row's SISO type is deprecated, or its Kind, Domain or Country value is (amber).</summary>
    public bool IsNotCurrent { get; private set; }

    /// <summary>The row has a SISO type in the list, so it has a status.</summary>
    public bool HasStatus => StatusText.Length > 0;

    public CheckKind? CheckKind { get; private set; }

    public string CheckText { get; private set; } = string.Empty;

    public TagState? Tag { get; private set; }

    /// <summary>The Kind group the row sits under when the sheet is grouped, e.g. "Platform · Kind 1" (the grey divider's text).</summary>
    public string GroupKind { get; private set; } = SisoGroup.NotListedLabel;

    /// <summary>The Domain group, e.g. "Land · Domain 1:1"; empty in the last group (no SISO type in the list).</summary>
    public string GroupDomain { get; private set; } = string.Empty;

    /// <summary>The Category group, e.g. "Tank · Category 1:1:*:1"; empty in the last group.</summary>
    public string GroupCategory { get; private set; } = string.Empty;

    /// <summary>Orders the groups as their codes do; the last group (no SISO type in the list) after every other.</summary>
    internal long GroupOrder { get; private set; } = SisoGroup.NotListed.Order;

    /// <summary>What decides the row's place in a grouped sheet: its groups and its name. The sheet regroups when it changes.</summary>
    internal string GroupPlace => $"{GroupOrder}\n{GroupKind}\n{GroupDomain}\n{GroupCategory}\n{Name}";

    /// <summary><see cref="GroupPlace"/> when the sheet last grouped its rows.</summary>
    internal string? GroupedAt { get; set; }

    internal SystemSheetViewModel Sheet => _sheet;

    [RelayCommand]
    private void Delete() => _sheet.DeleteRows([this]);


    internal void Attach(NativeEntity entity) => Entity = entity;

    /// <summary>
    /// Whether the row matches a search: its name or own entity type contains the text as typed
    /// (<paramref name="term"/>, so "01:002" finds "01:002:045:…"), or its SISO entity type starts with, or its SISO
    /// name contains, the <see cref="Core.Search.SisoSuggestionService.Normalize"/>d query.
    /// </summary>
    internal bool MatchesSearch(string normalizedQuery, string term) =>
        normalizedQuery.Length == 0
        || Name.Contains(term, StringComparison.OrdinalIgnoreCase)
        || EntityType.Contains(term, StringComparison.OrdinalIgnoreCase)
        || Core.Search.SisoSuggestionService.Matches(normalizedQuery, Entity?.SisoType?.ToString() ?? string.Empty, SisoFullName.ToLowerInvariant(), term);

    /// <summary>Updates the calculated cells and raises change notifications for every cell.</summary>
    internal void Update(int? sheetRow, CheckResult? check, SisoEntry? entry, SisoGroup group)
    {
        GroupKind = group.KindLabel;
        GroupDomain = group.DomainLabel;
        GroupCategory = group.CategoryLabel;
        GroupOrder = group.Order;
        SheetRow = sheetRow;
        CheckKind = check?.Kind;
        CheckText = check?.Text ?? string.Empty;
        Tag = check?.TagState;
        SisoFullName = entry is null ? string.Empty : _sheet.SisoPathOf(entry);
        IsCustomSiso = entry?.IsCustom == true;
        SisoStatus? status = entry is null ? null : _sheet.SisoStatusOf(entry);
        StatusText = status is { } known ? SisoStatusTexts.Of(known) : string.Empty;
        StatusTip = entry is null ? string.Empty : _sheet.SisoStatusTipOf(entry);
        IsNotCurrent = status is { } s && s != SisoStatus.Current;
        Invalid = new InvalidCustomValues(_sheet, this);
        OnPropertyChanged(string.Empty);
    }
}
