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
    public const int UsedByColumn = 10;
    public const int CheckColumn = 11;

    private const int MaxListedCodes = 10;

    private static readonly string[] s_fieldNames =
        [Strings.Kind, Strings.Domain, Strings.Country, Strings.Category, Strings.Subcategory, Strings.Specific, Strings.Extra];

    private SisoEntityType? _selectAfterEdit;
    private bool _rebuildAfterEdit;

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
    [NotifyPropertyChangedFor(nameof(CanAddRows))]
    public partial SourceFilter Source { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddRows))]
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

    /// <summary>The add-row hint shows only when the filters allow custom, unused rows.</summary>
    public bool CanAddRows => Source != SourceFilter.Imported && Usage != UsageFilter.Used;

    public SisoEntryRowViewModel CreatePendingRow() => new(this, null, null);

    /// <summary>Whether a cell may be edited: the code of the add row or of an unused custom entry, and custom names.</summary>
    public static bool CanEdit(object? item, int column) => item is SisoEntryRowViewModel row && column switch
    {
        CodeColumn => row.IsPending || (row.IsCustom && !row.IsCodeLocked),
        NameColumn => row.IsCustom,
        _ => false,
    };

    /// <summary>After the grid finished a row edit: re-sorts after an add or code change and moves to the entry's name.</summary>
    public void OnRowEditEnded()
    {
        if (!_rebuildAfterEdit)
        {
            if (Rows.Any(r => r.IsPending))
            {
                Rebuild();
            }

            return;
        }

        _rebuildAfterEdit = false;
        Rebuild();
        if (_selectAfterEdit is SisoEntityType code && Rows.FirstOrDefault(r => r.IsCustom && r.Entry!.Code == code) is { } row)
        {
            RequestSelect(row, NameColumn, beginEdit: true);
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

    protected override IReadOnlyList<object> RowsInViewOrder() =>
        RowsView.OfType<SisoEntryRowViewModel>().Where(r => !r.IsPending).ToList<object>();

    /// <summary>The same cells as typing: custom names, and codes of unused custom entries.</summary>
    protected override bool CanPaste(object item, int column) => CanEdit(item, column);

    protected override void ApplyPastedValue(object item, int column, string value)
    {
        var row = (SisoEntryRowViewModel)item;
        SisoEntityType code = row.Entry!.Code;
        if (column == CodeColumn)
        {
            SisoEntityType newCode = SisoEntityType.Parse(value);
            if (newCode != code)
            {
                Workbook.ChangeCustomEntryCode(code, newCode);
                code = newCode;
            }
        }
        else if (!string.Equals(row.Name, value.Trim(), StringComparison.Ordinal))
        {
            Workbook.RenameCustomEntry(code, value);
        }

        // Later cells of the same row must see the new code or name.
        row.Update(Workbook.SisoList.FindCustom(code)!, row.SheetRow ?? 0, row.UsedBy, row.CheckText);
    }

    protected override void AfterPaste() => Rebuild();

    // ---- Edits ----

    internal void SetCode(SisoEntryRowViewModel row, string? text)
    {
        if (string.Equals(row.Code, text?.Trim(), StringComparison.Ordinal))
        {
            return;
        }

        if (row.Entry is { IsCustom: false } || row.IsCodeLocked || !TryParseCode(text, out SisoEntityType code))
        {
            row.Refresh();
            return;
        }

        bool changed = row.Entry is { } entry
            ? TryChange(() => Workbook.ChangeCustomEntryCode(entry.Code, code))
            : TryChange(() => Workbook.AddCustomEntry(code, Strings.NewCustomEntityName));
        if (changed && Workbook.SisoList.FindCustom(code) is { } updated)
        {
            row.Update(updated, row.SheetRow ?? 0, [], CustomEntryCheck.Evaluate(updated, Workbook.SisoList, Workbook.CustomExtraMin));
            _rebuildAfterEdit = true;
            _selectAfterEdit = code;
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
            if (rows.Any(r => !r.IsPending))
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
        Source = source;
        OnPropertyChanged(nameof(Source)); // re-checks the chip even when it was already the filter
        RowsView.Refresh();
        UpdateStatus();
    }

    [RelayCommand]
    private void SetUsage(UsageFilter usage)
    {
        Usage = usage;
        OnPropertyChanged(nameof(Usage)); // re-checks the chip even when it was already the filter
        RowsView.Refresh();
        UpdateStatus();
    }

    protected override object? RevealRow(int rowIndex)
    {
        SisoEntryRowViewModel? row = Rows.FirstOrDefault(r => r.SheetRow == rowIndex + EntityCheck.FirstDataRow);
        if (row is not null && !IsShown(row))
        {
            Source = SourceFilter.All;
            Usage = UsageFilter.All;
            RowsView.Refresh();
            UpdateStatus();
        }

        return row;
    }

    private bool IsShown(object item) =>
        item is not SisoEntryRowViewModel row || row.IsPending || (MatchesSource(row) && MatchesUsage(row));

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

        int custom = rows.Count(r => r.IsCustom);
        int used = rows.Count(r => r.IsUsed);
        SourceAllLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterAll, rows.Count);
        ImportedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterImported, rows.Count - custom);
        CustomLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCustom, custom);
        UsageAllLabel = SourceAllLabel;
        UsedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterUsed, used);
        NotUsedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterNotUsed, rows.Count - used);
        IsEmpty = rows.Count == 0;
        string version = Workbook.SisoVersion.Length == 0 ? Strings.SisoRef010 : Workbook.SisoVersion;
        InfoText = string.Format(CultureInfo.CurrentCulture, Strings.SisoListInfo, version, Workbook.CustomExtraMin);
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        int imported = Rows.Count(r => !r.IsPending && !r.IsCustom);
        int custom = Rows.Count(r => r.IsCustom);
        int used = Rows.Count(r => r.IsUsed);
        StatusText = string.Format(CultureInfo.CurrentCulture, Strings.StatusSisoEntityList, imported, custom, used);
    }

    private bool TryParseCode(string? text, out SisoEntityType code)
    {
        try
        {
            code = SisoEntityType.Parse(text ?? string.Empty);
            return true;
        }
        catch (FormatException ex)
        {
            Host.Dialogs.ShowMessage(Strings.CannotChangeTitle, ex.Message);
            code = default;
            return false;
        }
    }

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
