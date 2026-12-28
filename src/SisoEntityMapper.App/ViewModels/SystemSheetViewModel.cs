using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Mapping;
using SisoEntityMapper.Core.Search;
using SisoEntityMapper.Core.Sheets;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// A system sheet: one row per native entity, the user's custom columns, the SISO Entity Type with autocomplete,
/// and the calculated SISO Name and Check. Every committed edit goes through the workbook and is saved at once.
/// </summary>
public sealed partial class SystemSheetViewModel : SheetViewModel
{
    private readonly SimulationSystem _system;
    private readonly SisoSuggestionService _suggestions;
    private UsageIndex _usage;
    private EntityRowViewModel? _stickyRow;

    public SystemSheetViewModel(ISheetHost host, SimulationSystem system)
        : base(host, SheetKind.System, system?.Id, system?.Name ?? string.Empty)
    {
        ArgumentNullException.ThrowIfNull(system);
        _system = system;
        _suggestions = new SisoSuggestionService(Workbook.SisoList);
        _usage = UsageIndex.Build(Workbook);
        Rows = new ObservableCollection<EntityRowViewModel>(system.Entities.Select(e => new EntityRowViewModel(this, e)));
        RowsView = new ListCollectionView(Rows) { Filter = IsShown };
        UseGroupState(collapsedByDefault: false); // every group open until the user closes one; saved with the workbook
        BuildColumns();
        RefreshChecks();
        ApplyGrouping();
    }

    // ---- Grouping by Kind › Domain › Category ----

    private SisoGroups? _groups;
    private (int Count, SisoFieldNames Names) _groupsBuiltFor;

    /// <summary>
    /// Rows grouped under grey dividers by their mapped SISO type's Kind, Domain and Category (on by default), names A–Z
    /// within a Category, entities with no SISO type in the list last. Off: the rows in sheet order, as before.
    /// </summary>
    [ObservableProperty]
    public partial bool IsGrouped { get; set; } = true;

    /// <summary>The groups an entity row sits in: its Kind, Domain and Category dividers.</summary>
    protected override IEnumerable<string> GroupNamesOf(object item) =>
        item is EntityRowViewModel row ? [row.GroupKind, row.GroupDomain, row.GroupCategory] : [];

    partial void OnIsGroupedChanged(bool value)
    {
        RequestEndEdit();
        ApplyGrouping();
    }

    /// <summary>The SISO groups, worked out again only when the list or its field names have changed.</summary>
    private SisoGroups Groups()
    {
        (int, SisoFieldNames) now = (Workbook.SisoList.Count, Workbook.SisoFieldNames);
        if (_groups is null || _groupsBuiltFor != now)
        {
            _groups = new SisoGroups(Workbook.SisoList, Workbook.SisoFieldNames);
            _groupsBuiltFor = now;
        }

        return _groups;
    }

    private void ApplyGrouping()
    {
        if (IsEditingRow(RowsView))
        {
            return; // applied when the row edit ends (ApplyFilter)
        }

        using (RowsView.DeferRefresh())
        {
            RowsView.GroupDescriptions.Clear();
            if (IsGrouped)
            {
                RowsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(EntityRowViewModel.GroupKind)));
                RowsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(EntityRowViewModel.GroupDomain)));
                RowsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(EntityRowViewModel.GroupCategory)));
            }

            RowsView.CustomSort = IsGrouped ? GroupedOrder.Instance : null;
        }

        MarkGrouped();
    }

    private void MarkGrouped()
    {
        foreach (EntityRowViewModel row in Rows)
        {
            row.GroupedAt = row.GroupPlace;
        }
    }

    /// <summary>Whether a row's groups or name changed since the rows were last grouped, so it belongs elsewhere now.</summary>
    private bool NeedsRegrouping() => IsGrouped && Rows.Any(r => !r.IsPending && r.GroupedAt != r.GroupPlace);

    /// <summary>Groups in code order, then entity names A–Z, then sheet order; rows still being added last.</summary>
    private sealed class GroupedOrder : System.Collections.IComparer
    {
        public static readonly GroupedOrder Instance = new();

        public int Compare(object? x, object? y)
        {
            if (x is not EntityRowViewModel a || y is not EntityRowViewModel b)
            {
                return 0;
            }

            int byGroup = a.GroupOrder.CompareTo(b.GroupOrder);
            if (byGroup != 0)
            {
                return byGroup;
            }

            int byName = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            return byName != 0 ? byName : (a.SheetRow ?? int.MaxValue).CompareTo(b.SheetRow ?? int.MaxValue);
        }
    }

    /// <summary>The custom columns were added, removed, renamed or retyped: the view regenerates its columns.</summary>
    public event EventHandler? ColumnsChanged;

    /// <summary>Add Column made a column: the view focuses its name.</summary>
    public event EventHandler? ColumnAdded;

    public ObservableCollection<EntityRowViewModel> Rows { get; }

    /// <summary>The rows the grid shows (SISO Tag filter applied); the grid adds new rows through it.</summary>
    public ListCollectionView RowsView { get; }

    protected override IEditableCollectionView EditableRows => RowsView;

    /// <summary>The system's custom columns, for the Custom Columns panel (in the order they were added).</summary>
    public ObservableCollection<CustomColumnViewModel> Columns { get; } = [];

    /// <summary>
    /// Every column, fixed and custom, in the order the sheet shows them. A column number anywhere on this sheet is a
    /// position in this list, so copy, paste and the name box follow the columns wherever they are dragged.
    /// </summary>
    public IReadOnlyList<SystemColumn> ShownColumns => _system.Columns;

    public int NameColumn => _system.IndexOf(SystemColumnKind.EntityName);

    public int EntityTypeColumn => _system.IndexOf(SystemColumnKind.EntityType);

    public int SisoTypeColumn => _system.IndexOf(SystemColumnKind.SisoEntityType);

    public int SisoNameColumn => _system.IndexOf(SystemColumnKind.SisoName);

    public int SisoStatusColumn => _system.IndexOf(SystemColumnKind.SisoStatus);

    public int CheckColumn => _system.IndexOf(SystemColumnKind.Check);

    /// <summary>The header text of a column.</summary>
    public string ColumnName(SystemColumn column) => column.Kind switch
    {
        SystemColumnKind.EntityName => Strings.EntityName,
        SystemColumnKind.EntityType => Strings.EntityType,
        SystemColumnKind.Custom => _system.FindCustomColumn(column.CustomColumnId!.Value)?.HeaderText ?? string.Empty,
        SystemColumnKind.SisoEntityType => Strings.SisoEntityType,
        SystemColumnKind.SisoName => Strings.SisoName,
        SystemColumnKind.SisoStatus => Strings.SisoStatus,
        _ => Strings.Check,
    };

    /// <summary>
    /// The user dragged a column header: the system's columns are now in <paramref name="order"/>, saved with the workbook.
    /// The view has moved its columns already; the current cell keeps its column at the new position.
    /// </summary>
    public void MoveColumns(IEnumerable<SystemColumn> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        List<SystemColumn> moved = order.ToList();
        if (moved.SequenceEqual(ShownColumns))
        {
            return;
        }

        SystemColumn? current = CurrentColumn >= 0 ? ShownColumns[CurrentColumn] : null;
        TryChange(() => Workbook.SetColumnOrder(_system.Id, moved));
        OnColumnPositionsChanged();
        if (current is { } column && CurrentItem is { } item)
        {
            OnCurrentCellChanged(item, IndexOf(column));
        }
    }

    private int IndexOf(SystemColumn column)
    {
        for (int i = 0; i < ShownColumns.Count; i++)
        {
            if (ShownColumns[i] == column)
            {
                return i;
            }
        }

        return -1;
    }

    [ObservableProperty]
    public partial TagFilter Filter { get; private set; }

    [ObservableProperty]
    public partial string AllLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string TaggedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string NotTaggedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsColumnsPanelOpen { get; set; }

    /// <summary>A new add-row placeholder row, created when the user starts typing in it.</summary>
    public EntityRowViewModel CreatePendingRow() => new(this, null);

    /// <summary>After the grid finished a row edit: drops add-row rows that never got a name.</summary>
    public void OnRowEditEnded()
    {
        foreach (EntityRowViewModel pending in Rows.Where(r => r.IsPending).ToList())
        {
            Rows.Remove(pending);
        }

        ApplyFilter();
    }

    public override int? SheetRowOf(object item) => (item as EntityRowViewModel)?.SheetRow;

    public override string ColumnName(int column) => ColumnName(ShownColumns[column]);

    public override string CellText(object item, int column)
    {
        if (item is not EntityRowViewModel row)
        {
            return string.Empty;
        }

        SystemColumn shown = ShownColumns[column];
        return shown.Kind switch
        {
            SystemColumnKind.EntityName => row.Name,
            SystemColumnKind.EntityType => row.EntityType,
            SystemColumnKind.Custom => row[shown.CustomColumnId!.Value],
            SystemColumnKind.SisoEntityType => row.SisoText,
            SystemColumnKind.SisoName => row.SisoFullName,
            SystemColumnKind.SisoStatus => row.StatusText,
            _ => row.CheckText,
        };
    }

    // ---- Paste ----

    public override int ColumnCount => ShownColumns.Count;

    protected override IReadOnlyList<object> RowsInViewOrder() =>
        RowsView.OfType<EntityRowViewModel>().Where(r => !r.IsPending).ToList<object>();

    /// <summary>Every editable cell: Entity Name, Entity Type, the custom columns and SISO Entity Type.</summary>
    protected override bool CanPaste(object item, int column) => item is EntityRowViewModel { Entity: not null } && ShownColumns[column].IsEditable;

    protected override void ApplyPastedValue(object item, int column, string value)
    {
        NativeEntity entity = ((EntityRowViewModel)item).Entity!;
        if (ShownColumns[column].Kind != SystemColumnKind.EntityName)
        {
            SetCell(entity.Id, ShownColumns[column], value);
        }
        else if (!string.Equals(entity.Name, value.Trim(), StringComparison.Ordinal))
        {
            Workbook.RenameEntity(_system.Id, entity.Id, value);
        }
    }

    /// <summary>Sets an editable cell other than Entity Name, without saving.</summary>
    private void SetCell(long entityId, SystemColumn column, string? value)
    {
        switch (column.Kind)
        {
            case SystemColumnKind.EntityType:
                Workbook.SetEntityType(_system.Id, entityId, value);
                break;
            case SystemColumnKind.SisoEntityType:
                Workbook.SetEntitySiso(_system.Id, entityId, value);
                break;
            case SystemColumnKind.Custom:
                Workbook.SetCustomValue(_system.Id, entityId, column.CustomColumnId!.Value, value);
                break;
            default:
                throw new ArgumentException($"{column.Kind} can't be set.", nameof(column));
        }
    }

    /// <summary>A pasted row with both Entity Name and Entity Type sets them together, checked as a pair.</summary>
    protected override (int Name, int Type)? NameAndTypeColumns(object item) =>
        item is EntityRowViewModel { Entity: not null } ? (NameColumn, EntityTypeColumn) : null;

    protected override void ApplyPastedNameAndType(object item, string name, string entityType) =>
        Workbook.SetEntityNameAndType(_system.Id, ((EntityRowViewModel)item).Entity!.Id, name, entityType);

    protected override void AfterPaste()
    {
        RefreshChecks();
        ApplyFilter();
    }

    /// <summary>Rows pasted below the last entity become new entities, named by the pasted Entity Name column.</summary>
    private protected override object? AddRowForPaste(IReadOnlyList<string> values, int firstColumn, PasteOutcome outcome)
    {
        string Pasted(int column) => column >= firstColumn && column - firstColumn < values.Count ? values[column - firstColumn] : string.Empty;

        string name = Pasted(NameColumn).Trim();
        if (name.Length == 0)
        {
            outcome.Errors.Add(Strings.PasteNameNeeded);
            return null;
        }

        // With the Entity Type pasted too, add both at once: pasted rows may share a name, each with its own
        // type. A type that isn't valid is left to its own cell, which reports it.
        string pastedType = Pasted(EntityTypeColumn);
        string? typeProblem = null;
        bool validType = NativeEntityType.TryComplete(pastedType, out _, out typeProblem);
        try
        {
            var row = new EntityRowViewModel(this, Workbook.AddEntity(_system.Id, name, validType ? pastedType : null));
            Rows.Add(row);
            outcome.RowsAdded++;
            return row;
        }
        catch (DomainRuleException ex)
        {
            // Added without its (invalid) type, the name met one with no type: the type is what to fix, so say that.
            outcome.Errors.Add(validType ? ex.Message : $"{Strings.EntityType} \"{pastedType.Trim()}\": {typeProblem}");
            return null;
        }
    }

    // ---- Cell edits (called by the row setters) ----

    /// <summary>
    /// Why typed text cannot go in a cell (Entity Name, Entity Type, a custom column), shown beside the cell, which stays
    /// open; null when it can. The same rules the workbook applies, checked before the grid commits the cell.
    /// </summary>
    internal CellProblem? CheckCellText(EntityRowViewModel row, int column, string? text) =>
        CellProblemText(row, column, text) is { } reason ? CellProblem.ForEdit(reason) : null;

    private string? CellProblemText(EntityRowViewModel row, int column, string? text)
    {
        SystemColumn shown = ShownColumns[column];
        if (shown.Kind == SystemColumnKind.EntityName)
        {
            // A blank name on the add row just leaves the row unused.
            return row.Entity is null && string.IsNullOrWhiteSpace(text) ? null : Workbook.EntityNameProblem(_system.Id, row.Entity?.Id, text);
        }

        if (row.Entity is null)
        {
            return string.IsNullOrWhiteSpace(text) ? null : Strings.TypeNameFirst;
        }

        // Entity Type: a valid type, and not one this entity's name already has (the same name needs a different type).
        return shown.Kind == SystemColumnKind.EntityType
            ? Workbook.EntityTypeProblem(_system.Id, row.Entity.Id, text)
            : shown.CustomColumnId is long columnId ? Workbook.CustomValueProblem(columnId, text) : null;
    }

    internal void SetName(EntityRowViewModel row, string? name)
    {
        if (row.Entity is { } entity)
        {
            if (!string.Equals(entity.Name, name?.Trim(), StringComparison.Ordinal))
            {
                TryChange(() => Workbook.RenameEntity(_system.Id, entity.Id, name ?? string.Empty));
            }
        }
        else if (!string.IsNullOrWhiteSpace(name))
        {
            NativeEntity? added = null;
            if (TryChange(() => added = Workbook.AddEntity(_system.Id, name)))
            {
                row.Attach(added!);
            }
        }

        RefreshChecks();
    }

    internal void SetEntityType(EntityRowViewModel row, string? text) =>
        EditEntity(row, entity => Workbook.SetEntityType(_system.Id, entity.Id, text));

    internal void SetSisoText(EntityRowViewModel row, string? text) =>
        EditEntity(row, entity => Workbook.SetEntitySiso(_system.Id, entity.Id, text));

    internal void SetCustomValue(EntityRowViewModel row, long columnId, string? value) =>
        EditEntity(row, entity => Workbook.SetCustomValue(_system.Id, entity.Id, columnId, value));

    internal bool IsInvalidValue(EntityRowViewModel row, long columnId) =>
        row.Entity is { } entity
        && entity.CustomValues.TryGetValue(columnId, out string? value)
        && _system.FindCustomColumn(columnId) is { } column
        && !CustomColumnDefinition.IsValidValue(column.Type, value);

    /// <summary>Delete key on cells that are not whole rows: empties the editable ones (Entity Name is required and stays).</summary>
    public void ClearCells(IEnumerable<(EntityRowViewModel Row, int Column)> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var editable = cells.Where(c => c.Row.Entity is not null && c.Column != NameColumn && ShownColumns[c.Column].IsEditable).ToList();
        if (editable.Count == 0)
        {
            return;
        }

        // Each cell on its own: clearing an Entity Type can be refused (another entity has the name with no type), and that
        // must not stop the other cells or leave the ones already cleared unsaved. The refusals are listed together.
        var refused = new List<string>();
        bool changed = false;
        foreach ((EntityRowViewModel row, int column) in editable)
        {
            long entityId = row.Entity!.Id;
            try
            {
                SetCell(entityId, ShownColumns[column], null);
                changed = true;
            }
            catch (DomainRuleException ex)
            {
                refused.Add(ex.Message);
            }
        }

        if (changed)
        {
            Host.CommitChanges();
        }

        if (refused.Count > 0)
        {
            Host.Dialogs.ShowMessage(Strings.CannotChangeTitle, string.Join(Environment.NewLine, refused.Distinct()));
        }

        RefreshChecks();
    }

    // ---- Row commands ----

    /// <summary>Deletes rows after a red confirmation that names them.</summary>
    public void DeleteRows(IReadOnlyList<EntityRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        List<NativeEntity> entities = rows.Where(r => r.Entity is not null).Select(r => r.Entity!).ToList();
        if (entities.Count == 0)
        {
            return;
        }

        string title = entities.Count == 1
            ? string.Format(CultureInfo.CurrentCulture, Strings.DeleteRowTitle, entities[0].Name)
            : string.Format(CultureInfo.CurrentCulture, Strings.DeleteRowsTitle, entities.Count);
        var message = new List<string>
        {
            string.Format(CultureInfo.CurrentCulture, Strings.DeleteRowsMessage, string.Join(", ", entities.Select(e => e.Name))),
        };
        message.Add(Strings.CannotBeUndone);
        if (!Host.Dialogs.Confirm(title, string.Join(Environment.NewLine + Environment.NewLine, message), Strings.DeleteRow, isDanger: true))
        {
            return;
        }

        TryChange(() =>
        {
            foreach (NativeEntity entity in entities)
            {
                Workbook.RemoveEntity(_system.Id, entity.Id);
            }
        });
        foreach (EntityRowViewModel row in Rows.Where(r => r.Entity is not null && _system.FindEntity(r.Entity.Id) is null).ToList())
        {
            Rows.Remove(row);
        }

        ForgetHiddenCurrentCell(RowsView); // the current cell's row may be one of them
        RefreshChecks();
    }


    // ---- Autocomplete ----

    public SisoAutocompleteViewModel CreateAutocomplete() => new(this);

    internal SuggestionResult Suggest(string query) => _suggestions.Search(query, _system, _usage);

    internal bool CanAddAsCustom(string query) => _suggestions.CanAddAsCustom(query);

    internal bool AddCustomEntry(string codeText) =>
        SisoEntityType.TryParse(codeText, out SisoEntityType code)
        && TryChange(() => Workbook.AddCustomEntry(code, Strings.NewCustomEntityName));

    // ---- SISO Tag filter ----

    [RelayCommand]
    private void SetFilter(TagFilter filter)
    {
        RequestEndEdit();
        Filter = filter;
        OnPropertyChanged(nameof(Filter)); // re-checks the chip even when it was already the filter
        ApplyNewFilter();
    }

    /// <summary>The selection left the row it was on (to another row or the add row): the filter applies to that row again.</summary>
    protected override void OnCurrentRowChanged()
    {
        var row = CurrentItem as EntityRowViewModel;
        if (ReferenceEquals(row, _stickyRow) || (row is null && _stickyRow is null))
        {
            return;
        }

        _stickyRow = row;
        ApplyFilter();
    }

    public override SisoEntityType? CurrentSisoType => (CurrentItem as EntityRowViewModel)?.Entity?.SisoType;

    public override bool IsCurrentRowUnmapped => CurrentItem is EntityRowViewModel row && string.IsNullOrWhiteSpace(row.Entity?.SisoText);

    /// <summary>Selects the entity's name cell, clearing a filter that hides it; false when the system has no such entity.</summary>
    public bool SelectEntity(long entityId)
    {
        EntityRowViewModel? row = Rows.FirstOrDefault(r => r.Entity?.Id == entityId);
        if (row is null)
        {
            return false;
        }

        if (!IsShown(row))
        {
            ClearFilters();
        }

        RequestSelect(row, NameColumn);
        return true;
    }

    protected override object? RevealRow(int rowIndex)
    {
        EntityRowViewModel? row = Rows.FirstOrDefault(r => r.SheetRow == rowIndex + EntityCheck.FirstDataRow);
        if (row is not null && !IsShown(row))
        {
            ClearFilters();
        }

        return row;
    }

    private bool IsShown(object item) =>
        item is not EntityRowViewModel row
        || row.IsPending
        || ReferenceEquals(row, _stickyRow)
        || (Filter switch
        {
            TagFilter.Tagged => row.Tag == TagState.Tagged,
            TagFilter.NotTagged => row.Tag == TagState.Untagged,
            _ => true,
        } && StatusFilter switch
        {
            StatusFilter.Current => row.HasStatus && !row.IsNotCurrent,
            StatusFilter.Deprecated => row.IsNotCurrent,
            _ => true,
        } && CodeFilter.Matches(row.Entity?.SisoType) && row.MatchesSearch(SearchQuery, SearchTerm));

    protected override IEnumerable<SisoEntityType> RowCodes() =>
        Rows.Select(r => r.Entity?.SisoType).OfType<SisoEntityType>();

    protected override void ResetSheetFilters()
    {
        Filter = TagFilter.All;
        StatusFilter = StatusFilter.All;
    }

    /// <summary>The SISO Status filter: rows whose SISO type is current, or not (rows without a type in the list show only under All).</summary>
    [ObservableProperty]
    public partial StatusFilter StatusFilter { get; private set; }

    [ObservableProperty]
    public partial string CurrentLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DeprecatedLabel { get; private set; } = string.Empty;

    [RelayCommand]
    private void SetStatus(StatusFilter status)
    {
        RequestEndEdit();
        StatusFilter = status;
        OnPropertyChanged(nameof(StatusFilter)); // re-checks the chip even when it was already the filter
        ApplyNewFilter();
    }

    public override void RefreshStatuses()
    {
        RefreshChecks();
        ApplyFilter();
    }

    protected override void ReapplyFilters() => ApplyNewFilter();

    protected override void OnSearchChanged() => ApplyNewFilter();

    /// <summary>
    /// After the user changed a filter or the search: it applies to every row, the selected one too. (Only a row being
    /// edited stays visible while the filters no longer match it, until the selection leaves it.)
    /// </summary>
    private void ApplyNewFilter()
    {
        _stickyRow = null;
        ApplyFilter();
    }

    protected override IEnumerable<FilterChipViewModel> SheetFilterChips()
    {
        if (Filter != TagFilter.All)
        {
            yield return Chip(Strings.SisoTagName, Filter == TagFilter.Tagged ? Strings.Tagged : Strings.NotTagged, () => SetFilter(TagFilter.All));
        }

        if (StatusFilter != StatusFilter.All)
        {
            yield return Chip(Strings.SisoStatus, StatusFilter == StatusFilter.Current ? Strings.DetailsCurrent : Strings.StatusDeprecated, () => SetStatus(StatusFilter.All));
        }
    }

    /// <summary>Re-applies the filter, except while the grid is in the middle of a row edit (it re-applies afterwards).</summary>
    private void ApplyFilter()
    {
        // With nothing filtered every row shows already; a refresh would only cost the grid its current cell.
        // Grouped, a row whose SISO type or name changed moves to its new place (the grid then keeps the cursor on it).
        bool filtering = Filter != TagFilter.All || StatusFilter != StatusFilter.All || CodeFilter.IsActive || SearchQuery.Length > 0;
        bool groupingStale = IsGrouped != (RowsView.GroupDescriptions.Count > 0); // turned on or off during a row edit
        bool regroup = groupingStale || NeedsRegrouping();
        if ((filtering || regroup || RowsView.OfType<EntityRowViewModel>().Count() < Rows.Count) && !IsEditingRow(RowsView))
        {
            object? current = CurrentItem;
            int column = CurrentColumn;
            if (groupingStale)
            {
                ApplyGrouping();
            }
            else
            {
                RowsView.Refresh();
                MarkGrouped();
            }

            if (regroup && current is not null && column >= 0 && RowsView.Contains(current))
            {
                RequestSelect(current, column);
            }
        }

        ForgetHiddenCurrentCell(RowsView); // hidden by the filter, or gone (deleted, or replaced by an import)
        UpdateStatus();
        UpdateActiveFilters(Rows.Count(r => !r.IsPending && IsShown(r)), Rows.Count(r => !r.IsPending));
    }

    // ---- Custom columns panel ----

    [RelayCommand]
    private void ToggleColumnsPanel() => IsColumnsPanelOpen = !IsColumnsPanelOpen;

    [RelayCommand]
    private void AddColumn()
    {
        int number = 1;
        while (_system.CustomColumns.Any(c => string.Equals(c.Name, NewColumnName(number), StringComparison.OrdinalIgnoreCase)))
        {
            number++;
        }

        if (TryChange(() => Workbook.AddCustomColumn(_system.Id, NewColumnName(number), null, CustomColumnType.Text)))
        {
            OnColumnsChanged();
            ColumnAdded?.Invoke(this, EventArgs.Empty);
        }
    }

    internal void RenameColumn(CustomColumnViewModel column, string? name)
    {
        if (!string.Equals(column.Name, name?.Trim(), StringComparison.Ordinal)
            && TryChange(() => Workbook.RenameCustomColumn(column.Id, name ?? string.Empty)))
        {
            OnColumnsChanged();
            return;
        }

        column.Refresh();
    }

    internal void SetColumnUnit(CustomColumnViewModel column, string? unit)
    {
        if (!string.Equals(column.Unit, unit?.Trim() ?? string.Empty, StringComparison.Ordinal)
            && TryChange(() => Workbook.SetCustomColumnUnit(column.Id, unit)))
        {
            OnColumnsChanged();
            return;
        }

        column.Refresh();
    }

    /// <summary>Text → Number with values that are not numbers asks first; the values are kept and flagged, never deleted.</summary>
    internal void SetColumnType(CustomColumnViewModel column, CustomColumnType type)
    {
        if (column.Type == type)
        {
            return;
        }

        int invalid = Workbook.CountInvalidValues(column.Id, type);
        if (invalid > 0)
        {
            string title = string.Format(CultureInfo.CurrentCulture, Strings.ChangeToNumberTitle, column.Name);
            string message = string.Format(CultureInfo.CurrentCulture, CountText.Choose(invalid, Strings.ChangeToNumberMessageOne, Strings.ChangeToNumberMessage), invalid, column.Name);
            if (!Host.Dialogs.Confirm(title, message, Strings.ChangeToNumber, isDanger: false))
            {
                column.Refresh();
                return;
            }
        }

        if (TryChange(() => Workbook.SetCustomColumnType(column.Id, type)))
        {
            OnColumnsChanged();
            return;
        }

        column.Refresh();
    }

    /// <summary>Always asks first (red), with the number of values the column holds.</summary>
    internal void RemoveColumn(CustomColumnViewModel column)
    {
        string title = string.Format(CultureInfo.CurrentCulture, Strings.RemoveColumnTitle, column.Name);
        string message = string.Format(CultureInfo.CurrentCulture, Strings.RemoveColumnMessage, CountText.Plural(Workbook.CountValues(column.Id), Strings.CountValue, Strings.CountValues));
        if (Host.Dialogs.Confirm(title, message, Strings.RemoveColumn, isDanger: true)
            && TryChange(() => Workbook.RemoveCustomColumn(column.Id)))
        {
            OnColumnsChanged();
        }
    }

    // ---- Import / Export ----

    /// <summary>Adds the good rows of a CSV or Excel file and lists the rows left out, each with its problem.</summary>
    [RelayCommand]
    private void Import()
    {
        if (!RequestEndEdit())
        {
            return; // the import reloads every row: a cell that refused its value would lose it
        }

        string? path = Host.Dialogs.ChooseFileToOpen(Strings.ImportTitle, Strings.TableFileFilter);
        if (path is null)
        {
            return;
        }

        EntityImportResult result;
        try
        {
            using FileStream stream = File.OpenRead(path);
            result = EntityImporter.Read(stream, TableFiles.FormatOf(path), Workbook, _system.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Host.Dialogs.ShowMessage(Strings.EntityImportFailedTitle, ex.Message);
            return;
        }

        if (!result.IsValid && result.Rows.Count == 0)
        {
            string message = string.Format(CultureInfo.CurrentCulture, Strings.EntityImportFailedMessage, Path.GetFileName(path))
                + Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, result.Errors);
            Host.Dialogs.ShowMessage(Strings.EntityImportFailedTitle, message);
            return;
        }

        if (TryChange(() => EntityImporter.Apply(Workbook, _system.Id, result)))
        {
            ReloadRows();
            // Columns the app has no column for are left out quietly (decided): the message only says what came in.
            string message = string.Format(CultureInfo.CurrentCulture, Strings.EntityImportedMessage, CountText.Plural(result.Rows.Count, Strings.CountEntity, Strings.CountEntities));
            if (!result.IsValid)
            {
                message += Environment.NewLine + Environment.NewLine
                    + string.Format(CultureInfo.CurrentCulture, CountText.Choose(result.SkippedRows, Strings.EntityImportSkippedRowsOne, Strings.EntityImportSkippedRows), result.SkippedRows)
                    + Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, result.Errors);
            }

            Host.Dialogs.ShowMessage(Strings.ImportTitle, message);
        }
    }

    /// <summary>The Export dialog: grouped or flat; then where to save.</summary>
    [RelayCommand]
    private void Export()
    {
        RequestEndEdit();
        var export = new ExportDialogViewModel(Workbook, _system, IsGrouped);
        if (!Host.Dialogs.ShowExport(export))
        {
            return;
        }

        WriteTable(export.Title, SafeFileName(_system.Name), TableFileFormat.Xlsx, export.BuildTable(), doneMessage: null);
    }

    /// <summary>The header of the columns an import reads, as an Excel file.</summary>
    [RelayCommand]
    private void ExportTemplate() =>
        WriteTable(Strings.ExportTemplateTitle, Strings.TemplateFileName, TableFileFormat.Xlsx, EntityExporter.Template(_system), Strings.TemplateSavedMessage);

    /// <summary>Asks where to save, then writes the table. Exports are Excel only (decided 2026-12-21).</summary>
    private void WriteTable(string title, string fileName, TableFileFormat format, ExportTable table, string? doneMessage)
    {
        string? path = Host.Dialogs.ChooseFileToSave(title, Strings.ExcelFileFilter, fileName + TableFiles.ExtensionOf(format));
        if (path is null)
        {
            return;
        }

        try
        {
            using FileStream stream = File.Create(path);
            TableFiles.Write(table, format, stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Host.Dialogs.ShowMessage(Strings.SaveFailedTitle, ex.Message);
            return;
        }

        if (doneMessage is not null)
        {
            Host.Dialogs.ShowMessage(title, doneMessage);
        }
    }

    // ---- Helpers ----

    private void EditEntity(EntityRowViewModel row, Action<NativeEntity> change)
    {
        if (row.Entity is { } entity)
        {
            TryChange(() => change(entity));
        }
        else
        {
            Host.Dialogs.ShowMessage(Strings.CannotChangeTitle, Strings.TypeNameFirst);
        }

        RefreshChecks();
    }

    /// <summary>Only the suggestions list systems (those already using a type); the rows stay as they are.</summary>
    internal override void OnSystemsReordered() => _usage = UsageIndex.Build(Workbook);

    /// <summary>After a committed edit: one new usage index, then every row's Check and SISO Name, the counts and the status.</summary>
    private void RefreshChecks()
    {
        _usage = UsageIndex.Build(Workbook);
        SisoGroups groups = Groups();
        IReadOnlyList<CheckResult> checks = EntityCheck.EvaluateAll(_system, Workbook.SisoList);
        var indexById = new Dictionary<long, int>();
        for (int i = 0; i < _system.Entities.Count; i++)
        {
            indexById[_system.Entities[i].Id] = i;
        }

        foreach (EntityRowViewModel row in Rows)
        {
            if (row.Entity is { } entity && indexById.TryGetValue(entity.Id, out int index))
            {
                SisoEntry? entry = entity.SisoType is SisoEntityType code && Workbook.SisoList.TryGet(code, out SisoEntry found) ? found : null;
                row.Update(index + EntityCheck.FirstDataRow, checks[index], entry, groups.Of(entity.SisoType));
            }
            else
            {
                row.Update(null, null, null, SisoGroup.NotListed);
            }
        }

        AllLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterAll, checks.Count);
        TaggedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterTagged, checks.Count(c => c.TagState == TagState.Tagged));
        NotTaggedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterNotTagged, checks.Count(c => c.TagState == TagState.Untagged));
        int deprecated = Rows.Count(r => r.IsNotCurrent);
        CurrentLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCurrent, Rows.Count(r => r.HasStatus) - deprecated);
        DeprecatedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterDeprecated, deprecated);
        UpdateStatus();
        if (CurrentItem is { } current && CurrentColumn >= 0)
        {
            CellValue = CellText(current, CurrentColumn);
        }

        CodeFilter.Refresh(); // the rows' SISO types may have changed
    }

    private void UpdateStatus()
    {
        int shown = Rows.Count(r => !r.IsPending && IsShown(r));
        StatusText = string.Format(CultureInfo.CurrentCulture, Strings.StatusSystem, shown,
            CountText.Plural(_system.Entities.Count, Strings.CountEntity, Strings.CountEntities), CountText.Plural(Columns.Count, Strings.CountCustomColumn, Strings.CountCustomColumns));
    }

    /// <summary>
    /// The rows again from the system (after an import). Ungrouped while the rows go in, then grouped once: a grouped,
    /// sorted view would put each added row into its group by comparing it with the group's rows (seconds for thousands
    /// of rows), and before RefreshChecks every new row is in the same group.
    /// </summary>
    private void ReloadRows()
    {
        bool regroup = IsGrouped && !IsEditingRow(RowsView);
        if (regroup)
        {
            using (RowsView.DeferRefresh())
            {
                RowsView.GroupDescriptions.Clear();
                RowsView.CustomSort = null;
            }
        }

        Rows.Clear();
        foreach (NativeEntity entity in _system.Entities)
        {
            Rows.Add(new EntityRowViewModel(this, entity));
        }

        RefreshChecks();
        if (regroup)
        {
            ApplyGrouping(); // every row placed once, now that each knows its group
        }

        ApplyFilter();
    }

    private void BuildColumns()
    {
        Columns.Clear();
        foreach (CustomColumnDefinition column in _system.CustomColumns)
        {
            Columns.Add(new CustomColumnViewModel(this, column));
        }
    }

    private void OnColumnsChanged()
    {
        BuildColumns();
        OnColumnPositionsChanged();
        RefreshChecks();
        ColumnsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnColumnPositionsChanged()
    {
        OnPropertyChanged(nameof(NameColumn));
        OnPropertyChanged(nameof(EntityTypeColumn));
        OnPropertyChanged(nameof(SisoTypeColumn));
        OnPropertyChanged(nameof(SisoNameColumn));
        OnPropertyChanged(nameof(SisoStatusColumn));
        OnPropertyChanged(nameof(CheckColumn));
    }

    private static string NewColumnName(int number) => string.Format(CultureInfo.CurrentCulture, Strings.NewColumnName, number);

    private static string SafeFileName(string name) =>
        string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}
