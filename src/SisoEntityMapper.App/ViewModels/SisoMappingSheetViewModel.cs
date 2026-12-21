using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Mapping;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The SISO Mapping sheet, read-only: one row per SISO entity type that some entity maps to, with its source, status
/// and coverage, then one column per system listing the entities that map to it. Mappings are made on the system
/// sheets; clicking an entity here opens its row there.
/// </summary>
public sealed partial class SisoMappingSheetViewModel : SheetViewModel
{
    public const int CodeColumn = 0;
    public const int NameColumn = 1;
    public const int SourceColumn = 2;
    public const int StatusColumn = 3;
    public const int CoverageColumn = 4;
    public const int FirstSystemColumn = 5;

    public SisoMappingSheetViewModel(ISheetHost host)
        : base(host, SheetKind.SisoMapping, null, Strings.SisoMapping)
    {
        UseGroupState(collapsedByDefault: false); // every group open until the user closes one; saved with the workbook
        Rebuild();
    }

    // ---- Grouping by the type's Kind › Domain › Category ----

    /// <summary>The SISO types under Kind, Domain and Category dividers (on by default); off, one list in code order.</summary>
    [ObservableProperty]
    public partial bool IsGrouped { get; set; } = true;

    public override bool RowsAreTypes => true;

    partial void OnIsGroupedChanged(bool value) => Rebuild(); // the rows in grouped order, or in code order

    /// <summary>Every row is worked out again from the workbook; the systems (its columns) only change with the tabs.</summary>
    internal override bool TryCatchUp()
    {
        Rebuild();
        return true;
    }

    protected override IEnumerable<string> GroupNamesOf(object item) =>
        item is MappingRowViewModel row ? [row.GroupKind, row.GroupDomain, row.GroupCategory] : [];

    /// <summary>Groups the view; the rows are already in grouped order (<see cref="Rebuild"/>), so it need not sort.</summary>
    private void ApplyGrouping() => GroupRows<MappingRowViewModel>(RowsView, IsGrouped, order: null);

    /// <summary>The systems, in tab order; each has one column.</summary>
    public IReadOnlyList<SimulationSystem> Systems => Workbook.Systems;

    [ObservableProperty]
    public partial ObservableCollection<MappingRowViewModel> Rows { get; private set; }

    [ObservableProperty]
    public partial ListCollectionView RowsView { get; private set; }

    protected override IEditableCollectionView EditableRows => RowsView;

    [ObservableProperty]
    public partial SourceFilter Source { get; private set; }

    [ObservableProperty]
    public partial StatusFilter StatusFilter { get; private set; }

    [ObservableProperty]
    public partial CoverageFilter Coverage { get; private set; }

    [ObservableProperty]
    public partial string SourceAllLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ImportedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CustomLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DeprecatedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string InEverySystemLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string MissingInSomeLabel { get; private set; } = string.Empty;

    /// <summary>No entity maps to any SISO type yet: the sheet says where mappings come from.</summary>
    [ObservableProperty]
    public partial bool HasNoMappedTypes { get; private set; }

    public override int? SheetRowOf(object item) => (item as MappingRowViewModel)?.SheetRow;

    public override string ColumnName(int column) => column switch
    {
        CodeColumn => Strings.SisoEntityType,
        NameColumn => Strings.SisoName,
        SourceColumn => Strings.Source,
        StatusColumn => Strings.SisoStatus,
        CoverageColumn => Strings.CoverageHeader,
        _ => Systems[column - FirstSystemColumn].Name,
    };

    public override string CellText(object item, int column)
    {
        if (item is not MappingRowViewModel row)
        {
            return string.Empty;
        }

        return column switch
        {
            CodeColumn => row.CodeText,
            NameColumn => row.NameText,
            SourceColumn => row.SourceText,
            StatusColumn => row.StatusText,
            CoverageColumn => row.CoverageText,
            _ when column - FirstSystemColumn < row.Entities.Count => row.SystemText(column - FirstSystemColumn),
            _ => string.Empty,
        };
    }

    /// <summary>
    /// Enter on a system's cell: opens the first entity it lists on its system sheet (the keyboard way to the links).
    /// False when the selected cell is not a system cell or lists none.
    /// </summary>
    public bool OpenEntityInCurrentCell()
    {
        int system = CurrentColumn - FirstSystemColumn;
        if (CurrentItem is not MappingRowViewModel row || system < 0 || system >= row.Entities.Count || row.Entities[system].Count == 0)
        {
            return false;
        }

        row.Entities[system][0].RevealCommand.Execute(null);
        return true;
    }

    public override SisoEntityType? CurrentSisoType => (CurrentItem as MappingRowViewModel)?.Code;

    public override SisoEntry? CurrentSisoEntry => (CurrentItem as MappingRowViewModel)?.Entry;

    public override void RefreshStatuses() => Rebuild();

    // ---- Paste: the sheet is read-only (copying works) ----

    public override int ColumnCount => FirstSystemColumn + Systems.Count;

    protected override IReadOnlyList<object> RowsInViewOrder() => RowsView.OfType<MappingRowViewModel>().ToList<object>();

    protected override bool CanPaste(object item, int column) => false;

    protected override void ApplyPastedValue(object item, int column, string value) =>
        throw new InvalidOperationException("The SISO Mapping sheet is read-only.");

    protected override void AfterPaste()
    {
    }

    /// <summary>The row of a problem; a search or filter that hides it is cleared first.</summary>
    protected override object? RevealRow(int rowIndex)
    {
        MappingRowViewModel? row = Rows.FirstOrDefault(r => r.SheetRow == rowIndex + Core.Checks.EntityCheck.FirstDataRow);
        if (row is not null && !IsShown(row))
        {
            ClearFilters();
        }

        return row;
    }

    protected override void OnSearchChanged() => ApplyFilter();

    // ---- Filters ----

    [RelayCommand]
    private void SetSource(SourceFilter source)
    {
        Source = source;
        OnPropertyChanged(nameof(Source)); // re-checks the chip even when it was already the filter
        ApplyFilter();
    }

    [RelayCommand]
    private void SetStatus(StatusFilter status)
    {
        StatusFilter = status;
        OnPropertyChanged(nameof(StatusFilter));
        ApplyFilter();
    }

    [RelayCommand]
    private void SetCoverage(CoverageFilter coverage)
    {
        Coverage = coverage;
        OnPropertyChanged(nameof(Coverage));
        ApplyFilter();
    }

    protected override IEnumerable<SisoEntityType> RowCodes() => Rows.Select(r => r.Code);

    protected override void ResetSheetFilters()
    {
        Source = SourceFilter.All;
        StatusFilter = StatusFilter.All;
        Coverage = CoverageFilter.All;
    }

    protected override void ReapplyFilters() => ApplyFilter();

    protected override IEnumerable<FilterChipViewModel> SheetFilterChips()
    {
        if (Source != SourceFilter.All)
        {
            yield return Chip(Strings.Source, Source == SourceFilter.Imported ? Strings.Imported : Strings.Custom, () => SetSource(SourceFilter.All));
        }

        if (StatusFilter != StatusFilter.All)
        {
            yield return Chip(Strings.SisoStatus, StatusFilter == StatusFilter.Current ? Strings.DetailsCurrent : Strings.StatusDeprecated, () => SetStatus(StatusFilter.All));
        }

        if (Coverage != CoverageFilter.All)
        {
            yield return Chip(Strings.CoverageHeader, Coverage == CoverageFilter.InEverySystem ? Strings.InEverySystem : Strings.MissingInSome, () => SetCoverage(CoverageFilter.All));
        }
    }

    private void ApplyFilter()
    {
        RowsView.Refresh();
        ForgetHiddenCurrentCell(RowsView);
        int shown = Rows.Count(IsShown);
        SearchCountText = SearchCount(shown, Rows.Count);
        UpdateStatus();
        UpdateActiveFilters(shown, Rows.Count);
    }

    private bool IsShown(object item) =>
        item is MappingRowViewModel row
        && Source switch
        {
            SourceFilter.Imported => !row.IsUnknown && !row.IsCustom,
            SourceFilter.Custom => row.IsCustom,
            _ => true,
        }
        && StatusFilter switch
        {
            StatusFilter.Current => !row.IsUnknown && !row.IsNotCurrent,
            StatusFilter.Deprecated => row.IsNotCurrent,
            _ => true,
        }
        && Coverage switch
        {
            CoverageFilter.InEverySystem => !row.IsMissingInSome,
            CoverageFilter.MissingInSome => row.IsMissingInSome,
            _ => true,
        }
        && CodeFilter.Matches(row.Code)
        && row.MatchesSearch(SearchQuery, SearchTerm);

    // ---- Rows ----

    [MemberNotNull(nameof(Rows), nameof(RowsView))]
    private void Rebuild()
    {
        List<MappingRowViewModel> rows = MappingCoverage.Build(Workbook).Select(NewRow).ToList();
        var groups = new SisoGroups(Workbook.SisoList, Workbook.SisoFieldNames);
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].SheetRow = i + Core.Checks.EntityCheck.FirstDataRow;
            SisoGroup group = groups.Of(rows[i].Code);
            (rows[i].GroupKind, rows[i].GroupDomain, rows[i].GroupCategory, rows[i].GroupOrder) = (group.KindLabel, group.DomainLabel, group.CategoryLabel, group.Order);
        }

        // Grouped: the rows in group order (Kind › Domain › Category, then code), so the view only has to group them.
        Rows = new ObservableCollection<MappingRowViewModel>(IsGrouped ? rows.OrderBy(r => r.GroupOrder).ThenBy(r => r.SheetRow) : rows);
        RowsView = new ListCollectionView(Rows) { Filter = IsShown };
        ApplyGrouping();
        ForgetHiddenCurrentCell(RowsView); // the rows are new: the old current row is not among them
        HasNoMappedTypes = rows.Count == 0;
        CodeFilter.Refresh();

        int imported = rows.Count(r => !r.IsUnknown && !r.IsCustom);
        int notCurrent = rows.Count(r => r.IsNotCurrent);
        int inEvery = rows.Count(r => !r.IsMissingInSome);
        SourceAllLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterAll, rows.Count);
        ImportedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterImported, imported);
        CustomLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCustom, rows.Count(r => r.IsCustom));
        CurrentLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCurrent, rows.Count(r => !r.IsUnknown) - notCurrent);
        DeprecatedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterDeprecated, notCurrent);
        InEverySystemLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterInEverySystem, inEvery);
        MissingInSomeLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterMissingInSome, rows.Count - inEvery);

        int shown = rows.Count(IsShown);
        SearchCountText = SearchCount(shown, rows.Count);
        UpdateActiveFilters(shown, rows.Count);
        UpdateStatus();
    }

    private MappingRowViewModel NewRow(MappingCoverage coverage)
    {
        IReadOnlyList<IReadOnlyList<MappedEntityViewModel>> entities = Systems
            .Select((system, i) => (IReadOnlyList<MappedEntityViewModel>)coverage.EntitiesBySystem[i]
                .Select(e => new MappedEntityViewModel(e, () => Host.RevealEntity(system.Id, e.Id)))
                .ToList())
            .ToList();
        var row = new MappingRowViewModel(coverage, entities);
        if (coverage.Entry is { } entry)
        {
            bool imported = Workbook.SisoList.IsImported(coverage.Code);
            SisoStatus status = SisoStatusOf(entry);
            row.NameText = SisoPathOf(entry);
            row.IsCustom = !imported;
            row.SourceText = imported ? Strings.Imported : Strings.Custom;
            row.StatusText = SisoStatusTexts.Of(status);
            row.IsNotCurrent = status != SisoStatus.Current;
            row.StatusTip = SisoStatusTipOf(entry);
        }
        else
        {
            row.NameText = Strings.NotInSisoEntityList;
        }

        return row;
    }

    /// <summary>"9 SISO Types In Use · 3 In Every System · 6 Missing in Some", over the rows shown.</summary>
    private void UpdateStatus()
    {
        List<MappingRowViewModel> shown = Rows.Where(IsShown).ToList();
        int inEvery = shown.Count(r => !r.IsMissingInSome);
        StatusText = string.Format(CultureInfo.CurrentCulture, Strings.MappingStatusFormat, CountText.Plural(shown.Count, Strings.CountSisoType, Strings.CountSisoTypes), inEvery, shown.Count - inEvery);
    }
}
