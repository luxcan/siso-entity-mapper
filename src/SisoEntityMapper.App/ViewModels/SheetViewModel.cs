using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Search;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One sheet in the sheet host: its rows, status and info text, and the formula-bar selection it publishes.
/// Rows are view-model objects; each knows its sheet row number, which stays the same when a filter hides other rows.
/// </summary>
public abstract partial class SheetViewModel : ObservableObject
{
    protected SheetViewModel(ISheetHost host, SheetKind kind, long? systemId, string title)
    {
        ArgumentNullException.ThrowIfNull(host);
        Host = host;
        Kind = kind;
        SystemId = systemId;
        Title = title;
        CodeFilter = new SisoCodeFilterViewModel(() => Workbook, RowCodes);
        CodeFilter.Changed += (_, _) =>
        {
            RequestEndEdit();
            ReapplyFilters();
        };
    }

    // ---- Filters: a Filters panel (the sheet's own filters, then by code) and a strip of chips for those that are on ----

    /// <summary>Kind, Domain, Country and Category of the rows' SISO entity types.</summary>
    public SisoCodeFilterViewModel CodeFilter { get; }

    /// <summary>The Filters panel is open.</summary>
    [ObservableProperty]
    public partial bool IsFiltersOpen { get; set; }

    /// <summary>The filters that are on, as chips under the toolbar (the search shows in its own box).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FilterChipViewModel> ActiveFilters { get; private set; } = [];

    /// <summary>How many filters are on (the Filters button's badge); 0 hides it.</summary>
    [ObservableProperty]
    public partial int ActiveFilterCount { get; private set; }

    /// <summary>Anything hides rows: a filter or the search. Shows the strip with the count and Clear All.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearAllFiltersCommand))]
    public partial bool IsFiltered { get; private set; }

    /// <summary>"999 Of 27,303": the rows the filters and the search leave, for the strip under the toolbar.</summary>
    [ObservableProperty]
    public partial string ShownCountText { get; private set; } = string.Empty;

    /// <summary>Clear All: the search and every filter, so every row shows.</summary>
    [RelayCommand(CanExecute = nameof(IsFiltered))]
    private void ClearAllFilters() => ClearFilters();

    [RelayCommand]
    private void CloseFilters() => IsFiltersOpen = false;

    /// <summary>Clears the search and every filter (Clear All, or going to a row they would hide).</summary>
    protected void ClearFilters()
    {
        RequestEndEdit();
        CodeFilter.Clear();
        ResetSheetFilters();
        if (SearchText.Length > 0)
        {
            SearchText = string.Empty; // re-applies the filters
        }
        else
        {
            ReapplyFilters();
        }
    }

    /// <summary>The SISO entity types of the rows (what the code filter's choices are taken from); none on a sheet without them.</summary>
    protected virtual IEnumerable<SisoEntityType> RowCodes() => [];

    /// <summary>The sheet's own filters (not the search, not by code) back to All.</summary>
    protected virtual void ResetSheetFilters()
    {
    }

    /// <summary>Re-applies the filters and the search (then <see cref="UpdateActiveFilters"/>).</summary>
    protected virtual void ReapplyFilters()
    {
    }

    /// <summary>Chips for the sheet's own filters that are on, e.g. "Source: Custom".</summary>
    protected virtual IEnumerable<FilterChipViewModel> SheetFilterChips() => [];

    /// <summary>A chip "Field: value" whose × runs <paramref name="remove"/>.</summary>
    protected static FilterChipViewModel Chip(string field, string value, Action remove) =>
        new(string.Format(System.Globalization.CultureInfo.CurrentCulture, Resources.Strings.ChipFormat, field, value), new RelayCommand(remove));

    /// <summary>After the filters were applied: the chips, the badge, whether anything is filtered, and the count of rows left.</summary>
    protected void UpdateActiveFilters(int shown, int total)
    {
        List<FilterChipViewModel> chips = SheetFilterChips().Concat(CodeFilter.Chips()).ToList();
        ActiveFilters = chips;
        ActiveFilterCount = chips.Count;
        IsFiltered = chips.Count > 0 || SearchText.Length > 0;
        ShownCountText = string.Format(System.Globalization.CultureInfo.CurrentCulture, Resources.Strings.SearchCount, shown, total);
    }

    /// <summary>
    /// Copy did not reach the clipboard (another program holds it): says so rather than pretend it was copied. The
    /// system's own reason goes to the trace, not the message.
    /// </summary>
    internal void ShowCopyFailed(string reason)
    {
        System.Diagnostics.Trace.TraceWarning("Copy to the clipboard failed: {0}", reason);
        Host.Dialogs.ShowMessage(Resources.Strings.CopyFailedTitle, Resources.Strings.CopyFailedMessage);
    }

    public event EventHandler<SelectCellRequestedEventArgs>? SelectCellRequested;

    private SelectCellRequestedEventArgs? _pendingSelect;

    /// <summary>The SISO entity type of the selected row (the details pane shows it), or null.</summary>
    public virtual SisoEntityType? CurrentSisoType => null;

    /// <summary>The selected row's own SISO entry when the row is one (a custom entry can share an imported one's code).</summary>
    public virtual SisoEntry? CurrentSisoEntry => null;

    /// <summary>The entry's whole name; a custom entry's comes from its code (<see cref="SisoHierarchy.PathOf"/>).</summary>
    internal string SisoPathOf(SisoEntry entry) => SisoHierarchy.PathOf(Workbook.SisoList, entry);

    /// <summary>The entry's country name (<see cref="SisoFieldTexts.CountryOf"/>), or null while it is not known.</summary>
    internal string? SisoCountryOf(SisoEntry entry) => SisoFieldTexts.CountryOf(Workbook.SisoFieldNames, entry.Code.Country);

    /// <summary>Whether SISO-REF-010 still stands behind an entry (the type, or its Kind, Domain or Country value).</summary>
    internal SisoStatus SisoStatusOf(SisoEntry entry) => Workbook.SisoFieldNames.StatusOf(entry.Code, entry.IsDeprecated);

    /// <summary>Why an entry's status is not current (hover text); empty when it is.</summary>
    internal string SisoStatusTipOf(SisoEntry entry) => SisoStatusTexts.TipOf(SisoStatusOf(entry), entry.Code, Workbook.SisoFieldNames);

    /// <summary>Works out the SISO statuses again, e.g. once the Kind, Domain and Country tables have been read in the background.</summary>
    public virtual void RefreshStatuses()
    {
    }

    // ---- Kept between visits: the shell keeps a sheet (and its view) when its tab is left, and shows it again ----

    /// <summary>The sheet of the active tab; the shell keeps the others, hidden with their views.</summary>
    [ObservableProperty]
    public partial bool IsActiveSheet { get; set; }

    partial void OnIsActiveSheetChanged(bool value)
    {
        if (!value)
        {
            OnLeft();
        }
    }

    /// <summary>The sheet's tab was left (its view is hidden): it drops whatever it meant to do once its row edit ends.</summary>
    protected virtual void OnLeft()
    {
    }

    /// <summary>The workbook's <see cref="Workbook.Revision"/> when the sheet last showed it as it was (see <see cref="MarkSynced"/>).</summary>
    internal int SyncedRevision { get; private set; }

    /// <summary>
    /// The sheet shows the workbook as it is now: it was just built or caught up, or it committed its own edit. A change
    /// made any other way is caught up with on the next visit.
    /// </summary>
    internal void MarkSynced()
    {
        SyncedRevision = Workbook.Revision;
        OnSynced();
    }

    /// <summary>After <see cref="MarkSynced"/>: what else the sheet needs to remember to catch up from.</summary>
    protected virtual void OnSynced()
    {
    }

    /// <summary>
    /// Brings a kept sheet up to date with what other sheets changed since it was left, keeping its search and filters;
    /// false when it cannot, and the shell builds a new sheet instead.
    /// </summary>
    internal virtual bool TryCatchUp() => false;

    /// <summary>The tabs were put in another order while this sheet is active: whatever lists systems follows it.</summary>
    internal virtual void OnSystemsReordered() => TryCatchUp();

    /// <summary>A data row is selected (the details pane then says when it has no SISO entity type).</summary>
    public bool HasCurrentRow => CurrentItem is not null;

    /// <summary>The selected row's SISO entity type is left blank (not mapped yet), as opposed to not valid.</summary>
    public virtual bool IsCurrentRowUnmapped => false;

    /// <summary>Asks the view to commit the cell or row being edited, as clicking another cell would.</summary>
    public event EventHandler? EndEditRequested;

    public SheetKind Kind { get; }

    public long? SystemId { get; }

    public string Title { get; }

    [ObservableProperty]
    public partial string StatusText { get; protected set; } = string.Empty;

    /// <summary>
    /// Search text, on the sheets whose toolbar has a search box: a code by its leading fields ("1.2.222" or "1:2:222")
    /// or part of a name. It combines with the sheet's filters.
    /// </summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>"N Of M" while searching, else empty.</summary>
    [ObservableProperty]
    public partial string SearchCountText { get; protected set; } = string.Empty;

    /// <summary>The selected cell, e.g. "Row 7 · SISO Entity Type"; empty when nothing is selected.</summary>
    [ObservableProperty]
    public partial string NameBox { get; private set; } = string.Empty;

    /// <summary>The selected cell's value, or the text being typed into it.</summary>
    [ObservableProperty]
    public partial string CellValue { get; set; } = string.Empty;

    /// <summary>The row of the current cell, or null.</summary>
    public object? CurrentItem { get; private set; }

    /// <summary>The column of the current cell, or -1.</summary>
    public int CurrentColumn { get; private set; } = -1;

    protected ISheetHost Host { get; }

    /// <summary>The search, normalized for matching (<see cref="SisoSuggestionService.Normalize"/>); empty when not searching.</summary>
    protected string SearchQuery { get; private set; } = string.Empty;

    /// <summary>
    /// The search as typed, trimmed: for names and entity types, which normalizing would change ("F.15" → "f:15",
    /// "01:002" → "1:2"). Empty when not searching.
    /// </summary>
    protected string SearchTerm { get; private set; } = string.Empty;

    protected Workbook Workbook => Host.Workbook;

    /// <summary>Called by the view when the current cell changes; a null item or a negative column means none.</summary>
    public void OnCurrentCellChanged(object? item, int column)
    {
        object? previousItem = CurrentItem;
        bool known = item is not null && column >= 0 && SheetRowOf(item) is int;
        CurrentItem = known ? item : null;
        CurrentColumn = known ? column : -1;
        NameBox = known ? SheetColumns.CellName(SheetRowOf(item!)!.Value, ColumnName(column)) : string.Empty;
        CellValue = known ? CellText(item!, column) : string.Empty;
        if (!ReferenceEquals(previousItem, CurrentItem))
        {
            OnCurrentRowChanged();
        }

        OnCurrentCellChanged();
        OnPropertyChanged(nameof(CurrentSisoType));
    }

    /// <summary>
    /// After the rows were filtered again: when the current cell's row is hidden now there is no current cell, so the
    /// name box and formula bar go blank instead of showing (and letting the user edit) a cell they cannot see.
    /// </summary>
    protected void ForgetHiddenCurrentCell(System.ComponentModel.ICollectionView rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (CurrentItem is { } item && !rows.Contains(item))
        {
            OnCurrentCellChanged(null, -1);
        }
    }

    /// <summary>Shows the cell (clearing filters that hide its row), selects it and asks the view to focus it.</summary>
    /// <param name="rowIndex">0-based data row, as in <see cref="Core.Checks.Problem.RowIndex"/>.</param>
    /// <param name="column">0-based column.</param>
    public void SelectCell(int rowIndex, int column)
    {
        if (RevealRow(rowIndex) is not { } item)
        {
            return;
        }

        RequestSelect(item, column);
    }

    /// <summary>The row number of an item (the first row is 1), or null for a row that is not data (e.g. the add-row).</summary>
    public abstract int? SheetRowOf(object item);

    /// <summary>The header text of a column, for naming the selected cell.</summary>
    public abstract string ColumnName(int column);

    /// <summary>The text of one cell, for the formula bar.</summary>
    public abstract string CellText(object item, int column);

    /// <summary>The row at a 0-based data row index, made visible; null when there is none.</summary>
    protected abstract object? RevealRow(int rowIndex);

    /// <summary>After the current row changed: filters re-apply here (never while typing).</summary>
    protected virtual void OnCurrentRowChanged()
    {
    }

    /// <summary>After the current cell changed (e.g. to update commands that act on it).</summary>
    protected virtual void OnCurrentCellChanged()
    {
    }

    /// <summary>After the search changed: a sheet with a search box re-applies its filters here.</summary>
    protected virtual void OnSearchChanged()
    {
    }

    /// <summary>The search box's clear button and Esc.</summary>
    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    partial void OnSearchTextChanged(string value)
    {
        SearchQuery = SisoSuggestionService.Normalize(value);
        SearchTerm = value.Trim();
        if (GroupState is { } groups)
        {
            groups.ShowAll = SearchQuery.Length > 0; // no hit hides in a closed group; the saved state comes back after
        }

        RequestEndEdit(); // as the filters do: an open cell edit would hold the search back until it ends
        OnSearchChanged();
    }

    /// <summary>"N Of M" for <paramref name="shown"/> of <paramref name="total"/> rows while searching, else empty.</summary>
    protected string SearchCount(int shown, int total) =>
        SearchQuery.Length == 0 ? string.Empty : string.Format(System.Globalization.CultureInfo.CurrentCulture, Resources.Strings.SearchCount, shown, total);

    /// <summary>
    /// Asks the grid to commit the cell being edited, if any: before a filter applies (the chips keep the grid's focus, so
    /// the grid would otherwise stay in its edit and the filter wait for it), or before leaving for a row elsewhere.
    /// </summary>
    /// <returns>False when the cell refused its value and is still being edited (the reason shows beside it): an action
    /// that would replace or leave the rows should then stop, or the typed text would be lost without a word.</returns>
    public bool RequestEndEdit()
    {
        EndEditRequested?.Invoke(this, EventArgs.Empty);
        return !IsEditingRow(EditableRows);
    }

    /// <summary>The rows the grid edits (the sheet's RowsView).</summary>
    protected abstract IEditableCollectionView EditableRows { get; }

    /// <summary>Whether the grid is adding or editing a row of <paramref name="view"/>; until that ends, refreshing the view throws.</summary>
    protected static bool IsEditingRow(IEditableCollectionView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.IsAddingNew || view.IsEditingItem;
    }

    /// <summary>Runs a domain change; on a rule violation shows why and returns false. On success, saves.</summary>
    protected bool TryChange(Action change)
    {
        ArgumentNullException.ThrowIfNull(change);
        try
        {
            change();
        }
        catch (DomainRuleException ex)
        {
            Host.Dialogs.ShowMessage(Resources.Strings.CannotChangeTitle, ex.Message);
            return false;
        }

        return Host.CommitChanges();
    }

    // ---- Grouping (Kind › Domain › Category under collapsible dividers) ----

    /// <summary>
    /// Which groups are open, on a sheet that groups its rows; null on one that does not. Kept with the workbook, so the
    /// sheet reopens as it was left: each click on a divider saves it.
    /// </summary>
    public GroupExpansion? GroupState { get; private set; }

    /// <summary>Gives the sheet its group state, as last saved for it (every group open, or closed, until the user turns one).</summary>
    protected void UseGroupState(bool collapsedByDefault)
    {
        string key = Workbook.GroupStateKey(Kind, SystemId);
        GroupState = new GroupExpansion(collapsedByDefault, Workbook.GroupStates.GetValueOrDefault(key));
        GroupState.Changed += (_, _) =>
        {
            Workbook.SetGroupState(key, GroupState.Toggled);
            Host.CommitGroupStates();
        };
    }

    /// <summary>
    /// Groups a sheet's rows under Kind, Domain and Category dividers (their GroupKind, GroupDomain and GroupCategory),
    /// in <paramref name="order"/>; or, not grouped, back to one list in the rows' own order. Without an order the rows
    /// must already be in grouped order (as the SISO Entity List builds them): a view that sorts while it groups puts
    /// each row into its group by comparing it with the group's rows, which takes half a minute for 27,000 rows.
    /// </summary>
    protected static void GroupRows<T>(System.Windows.Data.ListCollectionView view, bool grouped, IComparer<T>? order)
    {
        ArgumentNullException.ThrowIfNull(view);
        using (view.DeferRefresh())
        {
            view.GroupDescriptions.Clear();
            view.CustomSort = null;
            if (grouped)
            {
                foreach (string level in new[] { "GroupKind", "GroupDomain", "GroupCategory" })
                {
                    view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(level));
                }

                if (order is not null)
                {
                    view.CustomSort = Comparer<object>.Create((a, b) => a is T x && b is T y ? order.Compare(x, y) : 0);
                }
            }
        }
    }

    /// <summary>Whether the rows are SISO types (dividers count "types") rather than entities.</summary>
    public virtual bool RowsAreTypes => false;

    /// <summary>The names of the groups a row sits in (its dividers' text), to open them when going to it.</summary>
    protected virtual IEnumerable<string> GroupNamesOf(object item) => [];

    /// <summary>Asks the view to show a row and select one of its cells, optionally editing it (e.g. the name of an entry just added).</summary>
    protected void RequestSelect(object item, int column, bool beginEdit = false)
    {
        GroupState?.Expand(GroupNamesOf(item)); // a row in a closed group could not be shown
        OnCurrentCellChanged(item, column);
        var request = new SelectCellRequestedEventArgs(item, column) { BeginEdit = beginEdit };
        if (SelectCellRequested is null)
        {
            _pendingSelect = request; // the sheet was just opened: its view takes it once attached
            return;
        }

        SelectCellRequested.Invoke(this, request);
    }

    /// <summary>A selection asked for before a view was attached (e.g. right after its tab opened), once.</summary>
    public SelectCellRequestedEventArgs? TakePendingSelect()
    {
        SelectCellRequestedEventArgs? request = _pendingSelect;
        _pendingSelect = null;
        return request;
    }
}
