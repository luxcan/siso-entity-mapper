using System.Collections.ObjectModel;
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
    public const int SourceColumn = 2;
    public const int FirstFieldColumn = 3;
    public const int LastFieldColumn = 9;
    public const int UsedByColumn = 10;
    public const int CheckColumn = 11;

    private const int MaxListedCodes = 10;
    private const int ExtraField = 6;

    private static readonly string[] s_fieldNames =
        [Strings.Kind, Strings.Domain, Strings.Country, Strings.Category, Strings.Subcategory, Strings.Specific, Strings.Extra];

    private (SisoEntityType Code, int Column)? _selectAfterEdit;
    private bool _rebuildAfterEdit;
    private bool _filterAfterEdit;

    public SisoListSheetViewModel(ISheetHost host)
        : base(host, SheetKind.SisoEntityList, null, Strings.SisoEntityList)
    {
        Rebuild();
    }

    [ObservableProperty]
    public partial ObservableCollection<SisoEntryRowViewModel> Rows { get; private set; }

    [ObservableProperty]
    public partial ListCollectionView RowsView { get; private set; }

    [ObservableProperty]
    public partial SourceFilter Source { get; private set; }

    [ObservableProperty]
    public partial UsageFilter Usage { get; private set; }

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

    /// <summary>Whether a cell may be edited: Kind … Extra of an unused custom entry (the code is made from them), and custom names.</summary>
    public static bool CanEdit(object? item, int column) => item is SisoEntryRowViewModel row && column switch
    {
        NameColumn => row.IsCustom,
        >= FirstFieldColumn and <= LastFieldColumn => row.IsCustom && !row.IsCodeLocked,
        _ => false,
    };

    /// <summary>The code the Add Custom Entity fields make, a blank field being 0, e.g. "1:2:222:3:0:0:200".</summary>
    public static string CodeTextFromFields(IReadOnlyList<string> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return string.Join(':', fields.Select(FieldText));
    }

    /// <summary>
    /// After the grid finished a row edit: re-sorts after a code change and keeps the same field of the entry selected,
    /// and applies a filter chosen during the edit.
    /// </summary>
    public void OnRowEditEnded()
    {
        if (!_rebuildAfterEdit)
        {
            if (_filterAfterEdit)
            {
                ApplyFilter();
            }

            return;
        }

        _rebuildAfterEdit = false;
        Rebuild();
        if (_selectAfterEdit is { } target && FindCustomRow(target.Code) is { } row)
        {
            RequestSelect(row, target.Column);
        }

        _selectAfterEdit = null;
    }

    public override int? SheetRowOf(object item) => (item as SisoEntryRowViewModel)?.SheetRow;

    public override string ColumnName(int column) => column switch
    {
        CodeColumn => Strings.SisoEntityType,
        NameColumn => Strings.SisoName,
        SourceColumn => Strings.Source,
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
            NameColumn => row.Name,
            SourceColumn => row.SourceText,
            UsedByColumn => row.UsedByText,
            CheckColumn => row.CheckText,
            _ => row.Entry.Code.FieldAt(column - FirstFieldColumn).ToString(CultureInfo.InvariantCulture),
        };
    }

    // ---- Paste ----

    public override int ColumnCount => CheckColumn + 1;

    protected override IReadOnlyList<object> RowsInViewOrder() => RowsView.OfType<SisoEntryRowViewModel>().ToList<object>();

    /// <summary>The same cells as typing: custom names, and Kind … Extra of unused custom entries.</summary>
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
            int index = column - FirstFieldColumn;
            string field = FieldText(value);
            if (SisoEntityType.FieldProblem(index, field) is { } problem)
            {
                throw new FormatException(problem);
            }

            SisoEntityType newCode = code.WithField(index, int.Parse(field, CultureInfo.InvariantCulture));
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
    /// Asks for a new custom entity. From a row (right-click, or the current row for the toolbar button) the fields start
    /// as that row's code with the first free custom Extra; otherwise blank. The new entry is then selected, clearing
    /// filters that would hide it.
    /// </summary>
    [RelayCommand]
    private void AddCustomEntity(SisoEntryRowViewModel? near)
    {
        RequestEndEdit();
        SisoEntityType? from = (near ?? CurrentItem as SisoEntryRowViewModel)?.Entry?.Code;
        string hint = string.Format(CultureInfo.CurrentCulture, Strings.CustomEntityHint, Workbook.CustomExtraMin);
        SisoEntityType? added = null;
        Host.Dialogs.PromptCustomEntity(InitialFields(from), hint, (fields, name) =>
        {
            try
            {
                SisoEntityType code = SisoEntityType.Parse(CodeTextFromFields(fields));
                Workbook.AddCustomEntry(code, name);
                added = code;
            }
            catch (Exception ex) when (ex is FormatException or DomainRuleException)
            {
                return ex.Message;
            }

            Host.CommitChanges(); // a failed save is reported by the host
            return null;
        });

        if (added is not { } addedCode)
        {
            return;
        }

        Rebuild();
        if (FindCustomRow(addedCode) is not { } row)
        {
            return;
        }

        if (!IsShown(row))
        {
            ShowEverything();
        }

        RequestSelect(row, NameColumn);
    }

    /// <summary>The dialog's starting fields: blank, or <paramref name="from"/> with the first free Extra of the custom range.</summary>
    private List<string> InitialFields(SisoEntityType? from)
    {
        if (from is not { } code)
        {
            return Enumerable.Repeat(string.Empty, s_fieldNames.Length).ToList();
        }

        List<string> fields = Enumerable.Range(0, s_fieldNames.Length).Select(i => code.FieldAt(i).ToString(CultureInfo.InvariantCulture)).ToList();
        int maxExtra = SisoEntityType.MaxValueOf(ExtraField);
        int freeExtra = Enumerable.Range(Workbook.CustomExtraMin, maxExtra - Workbook.CustomExtraMin + 1)
            .FirstOrDefault(extra => !Workbook.SisoList.Contains(code.WithField(ExtraField, extra)), -1);
        fields[ExtraField] = freeExtra < 0 ? string.Empty : freeExtra.ToString(CultureInfo.InvariantCulture);
        return fields;
    }

    // ---- Edits ----

    /// <summary>Why typed cell text cannot go in, shown beside the cell (which stays open); null when it can.</summary>
    internal string? CheckCellText(SisoEntryRowViewModel row, int column, string? text)
    {
        if (row.Entry is not { } entry)
        {
            return null;
        }

        if (column == NameColumn)
        {
            return SisoEntityList.NameProblem(text);
        }

        if (column is < FirstFieldColumn or > LastFieldColumn)
        {
            return null;
        }

        int index = column - FirstFieldColumn;
        string field = FieldText(text);
        if (SisoEntityType.FieldProblem(index, field) is { } problem)
        {
            return problem;
        }

        SisoEntityType code = entry.Code.WithField(index, int.Parse(field, CultureInfo.InvariantCulture));
        return code == entry.Code ? null : Workbook.SisoList.NewCodeProblem(code);
    }

    /// <summary>A field (Kind … Extra) typed into an unused custom entry: its code changes, and the row moves to its sorted place.</summary>
    internal void SetField(SisoEntryRowViewModel row, int index, int? value)
    {
        int field = value ?? 0;
        if (row.Entry is not { IsCustom: true } entry || row.IsCodeLocked || field < 0 || field > SisoEntityType.MaxValueOf(index)
            || entry.Code.FieldAt(index) == field)
        {
            row.Refresh();
            return;
        }

        SisoEntityType code = entry.Code.WithField(index, field);
        if (TryChange(() => Workbook.ChangeCustomEntryCode(entry.Code, code)) && Workbook.SisoList.FindCustom(code) is { } updated)
        {
            row.Update(updated, row.SheetRow ?? 0, row.UsedBy, CustomEntryCheck.Evaluate(updated, Workbook.SisoList, Workbook.CustomExtraMin));
            _rebuildAfterEdit = true;
            _selectAfterEdit = (code, FirstFieldColumn + index);
            return;
        }

        row.Refresh();
    }

    internal void Rename(SisoEntryRowViewModel row, string? name)
    {
        if (row.Entry is not { IsCustom: true } entry || string.Equals(entry.Name, name?.Trim(), StringComparison.Ordinal))
        {
            row.Refresh();
            return;
        }

        if (TryChange(() => Workbook.RenameCustomEntry(entry.Code, name ?? string.Empty)) && Workbook.SisoList.FindCustom(entry.Code) is { } renamed)
        {
            row.Update(renamed, row.SheetRow ?? 0, row.UsedBy, row.CheckText);
            CellValue = renamed.Name;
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
            lines.Add(string.Format(CultureInfo.CurrentCulture, Strings.ImportRemovedButUsed, summary.RemovedButUsed.Count, ListCodes(summary.RemovedButUsed)));
        }

        if (summary.NowConflicting.Count > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, Strings.ImportNowConflicting, summary.NowConflicting.Count, ListCodes(summary.NowConflicting)));
        }

        if (warnings.Count > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, Strings.ImportWarnings, warnings.Count)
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

    /// <summary>Clears the search and both filters, so a row the user is sent to (a new entry, a problem) is shown.</summary>
    private void ShowEverything()
    {
        Source = SourceFilter.All;
        Usage = UsageFilter.All;
        if (SearchText.Length > 0)
        {
            SearchText = string.Empty; // re-applies the filters
        }
        else
        {
            ApplyFilter();
        }
    }

    /// <summary>Re-applies the filters and the search; while the grid is adding or editing a row, once that edit has ended.</summary>
    private void ApplyFilter()
    {
        _filterAfterEdit = IsEditingRow(RowsView);
        if (!_filterAfterEdit)
        {
            RowsView.Refresh();
        }

        SearchCountText = SearchCount(RowsView.Count, Rows.Count);
        UpdateStatus();
    }

    private bool IsShown(object item) =>
        item is not SisoEntryRowViewModel row || (MatchesSource(row) && MatchesUsage(row) && row.MatchesSearch(SearchQuery));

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
            rows.Add(row);
        }

        Rows = new ObservableCollection<SisoEntryRowViewModel>(rows);
        RowsView = new ListCollectionView(Rows) { Filter = IsShown };
        _filterAfterEdit = false;

        int custom = rows.Count(r => r.IsCustom);
        int used = rows.Count(r => r.IsUsed);
        SourceAllLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterAll, rows.Count);
        ImportedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterImported, rows.Count - custom);
        CustomLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCustom, custom);
        UsageAllLabel = SourceAllLabel;
        UsedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterUsed, used);
        NotUsedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterNotUsed, rows.Count - used);
        IsEmpty = rows.Count == 0;
        SearchCountText = SearchCount(RowsView.Count, rows.Count);
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        int imported = Rows.Count(r => !r.IsCustom);
        int custom = Rows.Count(r => r.IsCustom);
        int used = Rows.Count(r => r.IsUsed);
        StatusText = string.Format(CultureInfo.CurrentCulture, Strings.StatusSisoEntityList, imported, custom, used);
    }

    // A blank field is 0, as in the Add Custom Entity dialog.
    private static string FieldText(string? text) => string.IsNullOrWhiteSpace(text) ? "0" : text.Trim();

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
        string.Join(", ", codes.Take(MaxListedCodes)) + (codes.Count > MaxListedCodes ? ", …" : string.Empty);
}
