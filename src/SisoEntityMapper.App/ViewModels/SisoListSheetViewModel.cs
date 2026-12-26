using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Mapping;
using SisoEntityMapper.Core.Sheets;
using SisoEntityMapper.Infrastructure.Import;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The SISO Entity List sheet: every imported SISO-REF-010 entity type plus the user's custom entries, sorted by code,
/// with Source and Usage filters that combine, and the SISO-REF-010 import. Rows are rebuilt as a whole (never one by
/// one) because the list holds tens of thousands of entries.
/// </summary>
public sealed partial class SisoListSheetViewModel : SheetViewModel
{
    public const int CodeColumn = 0;
    public const int NameColumn = 1;
    public const int ParentColumn = 2;
    public const int SourceColumn = 3;
    public const int StatusColumn = 4;
    public const int AddedWithColumn = 5;
    public const int DeprecatedWithColumn = 6;
    public const int FirstFieldColumn = 7;
    public const int LastFieldColumn = 13;
    public const int UsedByColumn = 14;
    public const int CheckColumn = 15;

    private const int MaxListedCodes = 10;
    private const int ExtraField = 6;

    private static readonly string[] s_fieldNames =
        [Strings.Kind, Strings.Domain, Strings.Country, Strings.Category, Strings.Subcategory, Strings.Specific, Strings.Extra];

    private (SisoEntityType Code, int Column, bool BeginEdit)? _selectAfterEdit;
    private SisoEntryRowViewModel? _addedNear;
    private SisoEntryRowViewModel? _matchedRow;
    private bool _rebuildAfterEdit;
    private bool _filterAfterEdit;
    private ListStamp _syncedWith;

    public SisoListSheetViewModel(ISheetHost host)
        : base(host, SheetKind.SisoEntityList, null, Strings.SisoEntityList)
    {
        UseGroupState(collapsedByDefault: false); // every group open until the user closes one, as on the other tabs; saved with the workbook
        Rebuild();
    }

    // ---- Kept between visits ----

    protected override void OnSynced() => _syncedWith = CurrentStamp();

    /// <summary>A hidden sheet selects nothing once its row edit ends: an editor opened on its hidden grid would stay open.</summary>
    protected override void OnLeft() => _selectAfterEdit = null;

    /// <summary>
    /// Only mappings (or other system content) changed since the sheet last showed the workbook: just the Used By column
    /// follows, and the rows, scroll position and selection stay. The list itself changed: every row is worked out again.
    /// </summary>
    internal override bool TryCatchUp()
    {
        if (CurrentStamp() == _syncedWith)
        {
            RefreshUsage();
        }
        else
        {
            Rebuild();
        }

        return true;
    }

    /// <summary>What the rows show besides usage: the list's entries, their field names, and the custom Extra minimum (the Check).</summary>
    private ListStamp CurrentStamp() => new(Workbook.SisoList.Revision, Workbook.SisoFieldNames, Workbook.CustomExtraMin);

    /// <summary>Re-reads which systems use each entry; the view is filtered again only when the Used filter may now differ.</summary>
    private void RefreshUsage()
    {
        UsageIndex usage = UsageIndex.Build(Workbook);
        bool changed = false;
        foreach (SisoEntryRowViewModel row in Rows)
        {
            if (row.Entry is { } entry)
            {
                changed |= row.SetUsedBy(usage.SystemsUsing(entry.Code).Select(s => s.Name).ToList());
            }
        }

        UpdateUsageLabels();
        if (changed && Usage != UsageFilter.All)
        {
            ApplyFilter();
        }
        else
        {
            UpdateStatus();
        }
    }

    private readonly record struct ListStamp(int Entries, SisoFieldNames FieldNames, byte CustomExtraMin);

    // ---- Grouping by the type's Kind › Domain › Category ----

    /// <summary>The list under Kind, Domain and Category dividers (on by default); off, one list in code order.</summary>
    [ObservableProperty]
    public partial bool IsGrouped { get; set; } = true;

    public override bool RowsAreTypes => true;

    partial void OnIsGroupedChanged(bool value)
    {
        if (!RequestEndEdit())
        {
            _rebuildAfterEdit = true; // a refused code keeps the row open; regroup once its edit ends, not under it
            return;
        }

        Rebuild(); // the rows in grouped order, or in code order
    }

    protected override IEnumerable<string> GroupNamesOf(object item) =>
        item is SisoEntryRowViewModel row ? [row.GroupKind, row.GroupDomain, row.GroupCategory] : [];

    /// <summary>
    /// Groups the view. The rows are already in grouped order (<see cref="Rebuild"/>), so the view groups without sorting:
    /// a sorting view would take half a minute to group 27,000 rows.
    /// </summary>
    private void ApplyGrouping() => GroupRows<SisoEntryRowViewModel>(RowsView, IsGrouped, order: null);

    [ObservableProperty]
    public partial ObservableCollection<SisoEntryRowViewModel> Rows { get; private set; }

    [ObservableProperty]
    public partial ListCollectionView RowsView { get; private set; }

    protected override IEditableCollectionView EditableRows => RowsView;

    [ObservableProperty]
    public partial SourceFilter Source { get; private set; }

    [ObservableProperty]
    public partial UsageFilter Usage { get; private set; }

    [ObservableProperty]
    public partial StatusFilter StatusFilter { get; private set; }

    [ObservableProperty]
    public partial string CurrentLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DeprecatedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SourceAllLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ImportedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CustomLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string UsageAllLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string UsedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string NotUsedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <summary>"No match for …" while a search shows no rows.</summary>
    [ObservableProperty]
    public partial string NoMatchesText { get; private set; } = string.Empty;

    /// <summary>
    /// Whether a cell may be edited: the code of a new row (Add Custom Entity) or of an unused custom entry, and custom
    /// names. Kind … Extra only show the code's fields.
    /// </summary>
    public static bool CanEdit(object? item, int column) => item is SisoEntryRowViewModel row && column switch
    {
        CodeColumn => row.IsPending || (row.IsCustom && !row.IsCodeLocked),
        NameColumn => row.IsCustom,
        _ => false,
    };

    /// <summary>
    /// After the grid finished a row edit: a saved new entry or changed code re-sorts the list and selects the entry's
    /// cell (the name of a new one, ready to type); a new row left without a saved code goes away; a filter chosen
    /// during the edit applies.
    /// </summary>
    public void OnRowEditEnded()
    {
        if (!_rebuildAfterEdit)
        {
            List<SisoEntryRowViewModel> unsaved = Rows.Where(r => r.IsPending).ToList();
            foreach (SisoEntryRowViewModel row in unsaved)
            {
                Rows.Remove(row);
            }

            if (_filterAfterEdit || unsaved.Count > 0)
            {
                ApplyFilter();
            }

            if (unsaved.Count > 0)
            {
                Match(null);
                if (_addedNear is { } near && Rows.Contains(near) && IsShown(near))
                {
                    RequestSelect(near, CodeColumn); // back where the user right-clicked
                }

                _addedNear = null;
            }

            return;
        }

        _rebuildAfterEdit = false;
        _addedNear = null;
        Rebuild();
        if (_selectAfterEdit is { } target && FindCustomRow(target.Code) is { } saved)
        {
            if (!IsShown(saved))
            {
                ShowEverything(); // a search or filter would hide what was just saved
            }

            RequestSelect(saved, target.Column, target.BeginEdit);
        }

        _selectAfterEdit = null;
    }

    public override int? SheetRowOf(object item) => (item as SisoEntryRowViewModel)?.SheetRow;

    public override string ColumnName(int column) => column switch
    {
        CodeColumn => Strings.SisoEntityType,
        NameColumn => Strings.SisoName,
        ParentColumn => Strings.Parent,
        SourceColumn => Strings.Source,
        StatusColumn => Strings.Status,
        AddedWithColumn => Strings.AddedWith,
        DeprecatedWithColumn => Strings.DeprecatedWith,
        UsedByColumn => Strings.UsedBySystems,
        CheckColumn => Strings.Check,
        _ => s_fieldNames[column - FirstFieldColumn],
    };

    public override string CellText(object item, int column)
    {
        if (item is not SisoEntryRowViewModel row || row.Entry is null)
        {
            return string.Empty;
        }

        return column switch
        {
            CodeColumn => row.Code,
            NameColumn => row.FullName,
            ParentColumn => row.Parent,
            SourceColumn => row.SourceText,
            StatusColumn => row.StatusText,
            AddedWithColumn => row.AddedWithText,
            DeprecatedWithColumn => row.DeprecatedWithText,
            UsedByColumn => row.UsedByText,
            CheckColumn => row.CheckText,
            _ => row.Entry.Code.FieldAt(column - FirstFieldColumn).ToString(CultureInfo.InvariantCulture),
        };
    }

    // ---- Paste ----

    public override int ColumnCount => CheckColumn + 1;

    protected override IReadOnlyList<object> RowsInViewOrder() =>
        RowsView.OfType<SisoEntryRowViewModel>().Where(r => !r.IsPending).ToList<object>();

    /// <summary>The same cells as typing: custom names, and the codes of unused custom entries.</summary>
    protected override bool CanPaste(object item, int column) => CanEdit(item, column);

    protected override void ApplyPastedValue(object item, int column, string value)
    {
        var row = (SisoEntryRowViewModel)item;
        SisoEntityType code = row.Entry!.Code;
        if (column == NameColumn)
        {
            if (!string.Equals(row.Name, value.Trim(), StringComparison.Ordinal))
            {
                Workbook.RenameCustomEntry(code, value);
            }
        }
        else
        {
            if (!SisoEntityType.TryComplete(value, out SisoEntityType newCode, out string? problem))
            {
                throw new FormatException(problem);
            }

            if (newCode != code)
            {
                Workbook.ChangeCustomEntryCode(code, newCode);
                code = newCode;
            }
        }

        // Later cells of the same row must see the new code or name.
        row.Update(Workbook.SisoList.FindCustom(code)!, row.SheetRow ?? 0, row.UsedBy, row.CheckText);
    }

    protected override void AfterPaste() => Rebuild();

    // ---- Add ----

    /// <summary>
    /// Right-click Add Custom Entity: a new row opens just below <paramref name="near"/> (at the top without one) with its
    /// code cell ready to type, like inserting a row in Excel. The code is saved once it is valid and new (see
    /// <see cref="CheckCellText"/>); Esc, or leaving it empty, removes the row.
    /// </summary>
    [RelayCommand]
    private void AddCustomEntity(SisoEntryRowViewModel? near)
    {
        RequestEndEdit();
        foreach (SisoEntryRowViewModel unsaved in Rows.Where(r => r.IsPending).ToList())
        {
            Rows.Remove(unsaved);
        }

        var row = new SisoEntryRowViewModel(this, null, null);
        if (near is not null)
        {
            row.SetGroupNear(near); // grouped, the new row opens in near's group, just below it
        }
        else if (Rows.FirstOrDefault() is { } first)
        {
            row.SetGroup(new SisoGroup(first.GroupKind, first.GroupDomain, first.GroupCategory, first.GroupOrder), -1);
        }

        _addedNear = near;
        int at = near is null ? 0 : Rows.IndexOf(near) + 1;
        Rows.Insert(at, row);
        RequestSelect(row, CodeColumn, beginEdit: true);
    }

    /// <summary>Highlights the row that already has a refused new code (or none).</summary>
    private void Match(SisoEntryRowViewModel? row)
    {
        if (ReferenceEquals(row, _matchedRow))
        {
            return;
        }

        _matchedRow?.IsMatch = false;
        _matchedRow = row;
        _matchedRow?.IsMatch = true;
    }

    /// <summary>The first code like <paramref name="code"/> with a free Extra in the custom range, e.g. 1:1:0:80:2:0:200; null when none is free.</summary>
    private SisoEntityType? FirstFreeCustomCode(SisoEntityType code)
    {
        int maxExtra = SisoEntityType.MaxValueOf(ExtraField);
        foreach (int extra in Enumerable.Range(Workbook.CustomExtraMin, maxExtra - Workbook.CustomExtraMin + 1))
        {
            SisoEntityType candidate = code.WithField(ExtraField, extra);
            if (!Workbook.SisoList.Contains(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Why a typed code cannot be saved (the card under the cell, which stays open), or null when it can: for a new row
    /// (<paramref name="current"/> null) or a custom entry whose code is changed. The row that already has the code is
    /// highlighted.
    /// </summary>
    private CellProblem? CodeProblem(string? text, SisoEntityType? current)
    {
        if (current is null && string.IsNullOrWhiteSpace(text))
        {
            Match(null);
            return null; // nothing typed: the new row just goes away
        }

        string fixHint = current is null ? Strings.NewRowFixHint : Strings.EditFixHint;
        if (!SisoEntityType.TryComplete(text, out SisoEntityType code, out string? problem))
        {
            Match(null);
            return new CellProblem(Strings.NotSavedInvalidTitle, problem!, fixHint);
        }

        if (code == current || !Workbook.SisoList.Contains(code))
        {
            Match(null);
            return null;
        }

        SisoEntryRowViewModel? existing = Rows.FirstOrDefault(r => r.Entry?.Code == code);
        Match(existing);
        string reason = string.Format(CultureInfo.CurrentCulture, Strings.AlreadyListedReason, code);
        string detail = existing is null ? string.Empty : string.Format(CultureInfo.CurrentCulture, Strings.ExistingEntryDetail, code, existing.Name);
        string hint = (current, FirstFreeCustomCode(code)) switch
        {
            (null, { } free) => string.Format(CultureInfo.CurrentCulture, Strings.FreeCodeHint, free),
            (null, null) => Strings.ChangeFieldHint,
            (_, { } free) => string.Format(CultureInfo.CurrentCulture, Strings.FreeCodeEditHint, free),
            _ => Strings.EditFixHint,
        };
        return new CellProblem(Strings.NotSavedListedTitle, reason, hint, detail);
    }

    // ---- Edits ----

    /// <summary>Why typed cell text cannot go in, shown under the cell (which stays open); null when it can.</summary>
    internal CellProblem? CheckCellText(SisoEntryRowViewModel row, int column, string? text)
    {
        if (column == CodeColumn)
        {
            CellProblem? problem = CodeProblem(text, row.Entry?.Code);
            row.IsRefused = row.IsPending && problem is not null;
            return problem;
        }

        return row.Entry is not null && column == NameColumn && SisoEntityList.NameProblem(text) is { } reason
            ? CellProblem.ForEdit(reason)
            : null;
    }

    /// <summary>
    /// A typed code, completed with 0 for missing trailing fields. On a new row, a new code saves the custom entity
    /// (named under its nearest ancestor) and its name opens for typing; on an unused custom entry, the code changes and
    /// the row moves to its sorted place. Otherwise nothing is saved (the cell's check says why).
    /// </summary>
    internal void SetCode(SisoEntryRowViewModel row, string? text)
    {
        SisoEntityType? current = row.Entry?.Code;
        if (CodeProblem(text, current) is not null || !SisoEntityType.TryComplete(text, out SisoEntityType code, out _))
        {
            return;
        }

        Match(null);
        if (row.IsPending)
        {
            if (TryChange(() => Workbook.AddCustomEntry(code, Strings.NewCustomEntityName)))
            {
                _rebuildAfterEdit = true;
                _selectAfterEdit = (code, NameColumn, true);
            }

            return;
        }

        if (row.Entry is not { IsCustom: true } entry || row.IsCodeLocked || code == entry.Code)
        {
            row.Refresh();
            return;
        }

        if (TryChange(() => Workbook.ChangeCustomEntryCode(entry.Code, code)) && Workbook.SisoList.FindCustom(code) is { } updated)
        {
            row.Update(updated, row.SheetRow ?? 0, row.UsedBy, CustomEntryCheck.Evaluate(updated, Workbook.SisoList, Workbook.CustomExtraMin));
            SetStatusOf(row);
            OnPropertyChanged(nameof(CurrentSisoType));
            _rebuildAfterEdit = true;
            _selectAfterEdit = (code, CodeColumn, false);
            return;
        }

        row.Refresh();
    }

    /// <summary>A custom entity's own name typed into its cell; its Parent (the levels above) stays.</summary>
    internal void Rename(SisoEntryRowViewModel row, string? name)
    {
        if (row.Entry is not { IsCustom: true } entry || string.Equals(row.Name, name?.Trim(), StringComparison.Ordinal))
        {
            row.Refresh();
            return;
        }

        if (TryChange(() => Workbook.RenameCustomEntry(entry.Code, name ?? string.Empty)) && Workbook.SisoList.FindCustom(entry.Code) is { } renamed)
        {
            row.Update(renamed, row.SheetRow ?? 0, row.UsedBy, row.CheckText);
            foreach (SisoEntryRowViewModel other in Rows.Where(r => r.IsCustom && !ReferenceEquals(r, row)))
            {
                other.RefreshPath(); // entries under it show the new name in their Parent
            }

            CellValue = row.FullName;
            return;
        }

        row.Refresh();
    }

    /// <summary>Removes custom entries after a red confirmation that lists the systems still using them. Imported rows are skipped.</summary>
    public void DeleteEntries(IReadOnlyList<SisoEntryRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        List<SisoEntryRowViewModel> custom = rows.Where(r => r.IsCustom).ToList();
        if (custom.Count == 0)
        {
            if (rows.Count > 0)
            {
                Host.Dialogs.ShowMessage(Strings.CannotChangeTitle, Strings.ImportedCannotBeDeleted);
            }

            return;
        }

        string title = custom.Count == 1
            ? string.Format(CultureInfo.CurrentCulture, Strings.DeleteCustomEntryTitle, custom[0].Name)
            : string.Format(CultureInfo.CurrentCulture, Strings.DeleteCustomEntriesTitle, custom.Count);
        var message = new List<string>
        {
            string.Format(CultureInfo.CurrentCulture, Strings.DeleteCustomEntriesMessage, string.Join(", ", custom.Select(r => r.Code + " " + r.Name))),
        };
        message.AddRange(custom.Where(r => r.IsUsed).Select(r =>
            string.Format(CultureInfo.CurrentCulture, Strings.DeleteCustomEntryUsed, r.Code, string.Join(", ", r.UsedBy))));
        message.Add(Strings.CannotBeUndone);
        if (!Host.Dialogs.Confirm(title, string.Join(Environment.NewLine + Environment.NewLine, message), Strings.DeleteCustomEntry, isDanger: true))
        {
            return;
        }

        TryChange(() =>
        {
            foreach (SisoEntryRowViewModel row in custom)
            {
                Workbook.RemoveCustomEntry(row.Entry!.Code);
            }
        });
        Rebuild();
    }

    // ---- Import ----

    [RelayCommand]
    private async Task ImportXmlAsync()
    {
        string? path = Host.Dialogs.ChooseFileToOpen(Strings.ImportSisoXml, Strings.XmlFileFilter);
        if (path is null)
        {
            return;
        }

        (SisoImportResult? import, string? error) = await Host.RunBusyAsync(Strings.BusyImporting, () => ReadXml(path));
        if (import is null)
        {
            Host.Dialogs.ShowMessage(Strings.ImportFailedTitle, error ?? string.Empty);
            return;
        }

        SisoReimportSummary summary = SisoReimportSummary.Compare(Workbook, import.Entries, import.Version);
        if (!Host.Dialogs.Confirm(Strings.ImportSummaryTitle, DescribeImport(summary, import.Warnings), Strings.Apply, isDanger: false))
        {
            return;
        }

        try
        {
            Workbook.ReplaceImported(import.Entries, import.Version);
            if (!import.FieldNames.IsEmpty)
            {
                Workbook.SetSisoFieldNames(import.FieldNames); // a file without those tables keeps the names already known
            }
        }
        catch (DomainRuleException ex)
        {
            Host.Dialogs.ShowMessage(Strings.ImportFailedTitle, ex.Message);
            return;
        }

        Host.CommitSisoImport();
        Rebuild();
    }

    /// <summary>The summary shown before a re-import is applied.</summary>
    internal static string DescribeImport(SisoReimportSummary summary, IReadOnlyList<string> warnings)
    {
        var lines = new List<string>
        {
            string.Format(CultureInfo.CurrentCulture, Strings.ImportSummaryCounts, summary.Version, summary.Added, summary.Removed, summary.Unchanged),
            Strings.ImportKeepsCustom,
        };
        if (summary.RemovedButUsed.Count > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, CountText.Choose(summary.RemovedButUsed.Count, Strings.ImportRemovedButUsedOne, Strings.ImportRemovedButUsed), summary.RemovedButUsed.Count, ListCodes(summary.RemovedButUsed)));
        }

        if (summary.NowConflicting.Count > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, CountText.Choose(summary.NowConflicting.Count, Strings.ImportNowConflictingOne, Strings.ImportNowConflicting), summary.NowConflicting.Count, ListCodes(summary.NowConflicting)));
        }

        if (warnings.Count > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, Strings.ImportWarnings, CountText.Plural(warnings.Count, Strings.CountWarning, Strings.CountWarnings))
                + Environment.NewLine + string.Join(Environment.NewLine, warnings.Take(MaxListedCodes)));
        }

        return string.Join(Environment.NewLine + Environment.NewLine, lines);
    }

    // ---- Filters ----

    [RelayCommand]
    private void SetSource(SourceFilter source)
    {
        RequestEndEdit();
        Source = source;
        OnPropertyChanged(nameof(Source)); // re-checks the chip even when it was already the filter
        ApplyFilter();
    }

    [RelayCommand]
    private void SetUsage(UsageFilter usage)
    {
        RequestEndEdit();
        Usage = usage;
        OnPropertyChanged(nameof(Usage)); // re-checks the chip even when it was already the filter
        ApplyFilter();
    }

    [RelayCommand]
    private void SetStatus(StatusFilter status)
    {
        RequestEndEdit();
        StatusFilter = status;
        OnPropertyChanged(nameof(StatusFilter)); // re-checks the chip even when it was already the filter
        ApplyFilter();
    }

    protected override IEnumerable<SisoEntityType> RowCodes() =>
        Rows.Where(r => r.Entry is not null).Select(r => r.Entry!.Code);

    protected override void ResetSheetFilters()
    {
        Source = SourceFilter.All;
        Usage = UsageFilter.All;
        StatusFilter = StatusFilter.All;
    }

    protected override void ReapplyFilters() => ApplyFilter();

    protected override IEnumerable<FilterChipViewModel> SheetFilterChips()
    {
        if (Source != SourceFilter.All)
        {
            yield return Chip(Strings.Source, Source == SourceFilter.Imported ? Strings.Imported : Strings.Custom, () => SetSource(SourceFilter.All));
        }

        if (Usage != UsageFilter.All)
        {
            yield return Chip(Strings.Usage, Usage == UsageFilter.Used ? Strings.UsageUsed : Strings.NotUsed, () => SetUsage(UsageFilter.All));
        }

        if (StatusFilter != StatusFilter.All)
        {
            yield return Chip(Strings.Status, StatusFilter == StatusFilter.Current ? Strings.DetailsCurrent : Strings.StatusDeprecated, () => SetStatus(StatusFilter.All));
        }
    }

    /// <summary>
    /// Re-works out every row's Status (e.g. once the Kind, Domain and Country tables have been read in the background),
    /// keeping the rows, the selection and the filters.
    /// </summary>
    public override void RefreshStatuses()
    {
        foreach (SisoEntryRowViewModel row in Rows.Where(r => r.Entry is not null))
        {
            SetStatusOf(row);
        }

        UpdateStatusLabels();
        CodeFilter.Refresh(); // the names may just have been read
        ApplyFilter();
    }

    public override SisoEntityType? CurrentSisoType => CurrentSisoEntry?.Code;

    /// <summary>The selected row's entry; none once the row is gone (deleted, or replaced by a rebuild).</summary>
    public override SisoEntry? CurrentSisoEntry =>
        CurrentItem is SisoEntryRowViewModel { Entry: { } entry } row && Rows.Contains(row) ? entry : null;

    /// <summary>Selects the entry's code cell, clearing a search or filter that hides it; false when it is not in the list.</summary>
    public bool SelectEntry(SisoEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        SisoEntryRowViewModel? row = Rows.FirstOrDefault(r => r.Entry is { } e && e.Code == entry.Code && e.Source == entry.Source);
        if (row is null)
        {
            return false;
        }

        if (!IsShown(row))
        {
            ShowEverything();
        }

        RequestSelect(row, CodeColumn);
        return true;
    }

    protected override object? RevealRow(int rowIndex)
    {
        SisoEntryRowViewModel? row = Rows.FirstOrDefault(r => r.SheetRow == rowIndex + EntityCheck.FirstDataRow);
        if (row is not null && !IsShown(row))
        {
            ShowEverything();
        }

        return row;
    }

    protected override void OnSearchChanged() => ApplyFilter();

    /// <summary>Clears the search and every filter, so a row the user is sent to (a new entry, a problem) is shown.</summary>
    private void ShowEverything() => ClearFilters();

    /// <summary>Re-applies the filters and the search; while the grid is adding or editing a row, once that edit has ended.</summary>
    private void ApplyFilter()
    {
        _filterAfterEdit = IsEditingRow(RowsView);
        if (!_filterAfterEdit)
        {
            RowsView.Refresh();
            ForgetHiddenCurrentCell(RowsView);
        }

        UpdateSearchCount();
        UpdateStatus();
    }

    private bool IsShown(object item) =>
        item is not SisoEntryRowViewModel row || row.IsPending
        || (MatchesSource(row) && MatchesUsage(row) && MatchesStatus(row) && CodeFilter.Matches(row.Entry?.Code) && row.MatchesSearch(SearchQuery, SearchTerm));

    private bool MatchesStatus(SisoEntryRowViewModel row) => StatusFilter switch
    {
        StatusFilter.Current => !row.IsNotCurrent,
        StatusFilter.Deprecated => row.IsNotCurrent,
        _ => true,
    };

    private bool MatchesSource(SisoEntryRowViewModel row) => Source switch
    {
        SourceFilter.Imported => !row.IsCustom,
        SourceFilter.Custom => row.IsCustom,
        _ => true,
    };

    private bool MatchesUsage(SisoEntryRowViewModel row) => Usage switch
    {
        UsageFilter.Used => row.IsUsed,
        UsageFilter.NotUsed => !row.IsUsed,
        _ => true,
    };

    // ---- Helpers ----

    /// <summary>Recreates every row (sorted by code) and its view in one go, then the counts and texts.</summary>
    [MemberNotNull(nameof(Rows), nameof(RowsView))]
    private void Rebuild()
    {
        UsageIndex usage = UsageIndex.Build(Workbook);
        IReadOnlyList<SisoEntry> entries = Workbook.SisoList.Entries;
        var groups = new SisoGroups(Workbook.SisoList, Workbook.SisoFieldNames);
        var rows = new List<SisoEntryRowViewModel>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            SisoEntry entry = entries[i];
            var row = new SisoEntryRowViewModel(this, null, null);
            row.Update(
                entry,
                i + EntityCheck.FirstDataRow,
                usage.SystemsUsing(entry.Code).Select(s => s.Name).ToList(),
                CustomEntryCheck.Evaluate(entry, Workbook.SisoList, Workbook.CustomExtraMin));
            row.SetGroup(groups.Of(entry.Code), i);
            SetStatusOf(row);
            rows.Add(row);
        }

        // Grouped: the rows in group order (Kind › Domain › Category, then code), so the view only has to group them.
        IEnumerable<SisoEntryRowViewModel> ordered = IsGrouped ? rows.OrderBy(r => r.GroupOrder).ThenBy(r => r.SortRow) : rows;
        Rows = new ObservableCollection<SisoEntryRowViewModel>(ordered);
        RowsView = new ListCollectionView(Rows) { Filter = IsShown };
        ApplyGrouping();
        ForgetHiddenCurrentCell(RowsView); // the rows are new: the old current row is not among them
        _filterAfterEdit = false;

        int custom = rows.Count(r => r.IsCustom);
        SourceAllLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterAll, rows.Count);
        ImportedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterImported, rows.Count - custom);
        CustomLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCustom, custom);
        UsageAllLabel = SourceAllLabel;
        UpdateUsageLabels();
        UpdateStatusLabels();
        CodeFilter.Refresh();
        IsEmpty = rows.Count == 0;
        UpdateSearchCount();
        UpdateStatus();
        OnPropertyChanged(nameof(CurrentSisoType)); // the selected row may be gone (the details pane follows)
    }

    private void UpdateUsageLabels()
    {
        int listed = Rows.Count(r => r.Entry is not null);
        int used = Rows.Count(r => r.IsUsed);
        UsedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterUsed, used);
        NotUsedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterNotUsed, listed - used);
    }

    private void SetStatusOf(SisoEntryRowViewModel row)
    {
        SisoEntry entry = row.Entry!;
        SisoStatus status = Workbook.SisoFieldNames.StatusOf(entry.Code, entry.IsDeprecated);
        row.SetStatus(status, SisoStatusTexts.TipOf(status, entry.Code, Workbook.SisoFieldNames));
    }

    private void UpdateStatusLabels()
    {
        int notCurrent = Rows.Count(r => r.IsNotCurrent);
        int listed = Rows.Count(r => !r.IsPending);
        CurrentLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCurrent, listed - notCurrent);
        DeprecatedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterDeprecated, notCurrent);
    }

    private void UpdateSearchCount()
    {
        int shown = RowsView.OfType<SisoEntryRowViewModel>().Count(r => !r.IsPending);
        int listed = Rows.Count(r => !r.IsPending);
        SearchCountText = SearchCount(shown, listed);
        UpdateActiveFilters(shown, listed);
        NoMatchesText = SearchText.Length > 0 && shown == 0
            ? string.Format(CultureInfo.CurrentCulture, Strings.NoSearchMatches, SearchText.Trim())
            : string.Empty;
    }

    private void UpdateStatus()
    {
        int imported = Rows.Count(r => r.Entry is { IsCustom: false });
        int custom = Rows.Count(r => r.IsCustom);
        int used = Rows.Count(r => r.IsUsed);
        StatusText = string.Format(CultureInfo.CurrentCulture, Strings.StatusSisoEntityList, imported, custom, used);
    }

    // A blank field is 0, as when typing a new code.

    private SisoEntryRowViewModel? FindCustomRow(SisoEntityType code) => Rows.FirstOrDefault(r => r.IsCustom && r.Entry!.Code == code);

    private static (SisoImportResult? Import, string? Error) ReadXml(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            return (SisoRef010XmlImporter.Import(stream, Path.GetFileName(path)), null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SisoImportException)
        {
            return (null, ex.Message);
        }
    }

    private static string ListCodes(IReadOnlyList<SisoEntityType> codes) =>
        string.Join(", ", codes.Take(MaxListedCodes))
        + (codes.Count > MaxListedCodes ? " " + string.Format(CultureInfo.CurrentCulture, Strings.AndMore, codes.Count - MaxListedCodes) : string.Empty);
}
