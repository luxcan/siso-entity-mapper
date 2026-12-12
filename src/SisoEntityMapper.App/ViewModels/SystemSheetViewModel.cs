using System.Collections.ObjectModel;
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
using SisoEntityMapper.Infrastructure.Csv;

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
        InfoText = string.Format(CultureInfo.CurrentCulture, Strings.SystemInfo, system.Name);
        BuildColumns();
        RefreshChecks();
    }

    /// <summary>The custom columns were added, removed, renamed or retyped: the view regenerates its columns.</summary>
    public event EventHandler? ColumnsChanged;

    /// <summary>Add Column made a column: the view focuses its name.</summary>
    public event EventHandler? ColumnAdded;

    public ObservableCollection<EntityRowViewModel> Rows { get; }

    /// <summary>The rows the grid shows (SISO Tag filter applied); the grid adds new rows through it.</summary>
    public ListCollectionView RowsView { get; }

    public ObservableCollection<CustomColumnViewModel> Columns { get; } = [];

    public int SisoTypeColumn => SheetColumns.SystemSisoEntityTypeIndex(Columns.Count);

    public int SisoNameColumn => SisoTypeColumn + 1;

    public int CheckColumn => SisoTypeColumn + 2;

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

    public override string ColumnName(int column)
    {
        if (column == 0)
        {
            return Strings.EntityName;
        }

        if (column == 1)
        {
            return Strings.EntityType;
        }

        if (column < SisoTypeColumn)
        {
            return Columns[column - 2].HeaderText;
        }

        return column == SisoTypeColumn ? Strings.SisoEntityType : column == SisoNameColumn ? Strings.SisoName : Strings.Check;
    }

    public override string CellText(object item, int column)
    {
        if (item is not EntityRowViewModel row)
        {
            return string.Empty;
        }

        if (column == 0)
        {
            return row.Name;
        }

        if (column == 1)
        {
            return row.EntityType;
        }

        if (column < SisoTypeColumn)
        {
            return row[Columns[column - 2].Id];
        }

        return column == SisoTypeColumn ? row.SisoText : column == SisoNameColumn ? row.SisoName : row.CheckText;
    }

    // ---- Paste ----

    public override int ColumnCount => CheckColumn + 1;

    protected override IReadOnlyList<object> RowsInViewOrder() =>
        RowsView.OfType<EntityRowViewModel>().Where(r => !r.IsPending).ToList<object>();

    /// <summary>Every editable cell: Entity Name, Entity Type, the custom columns and SISO Entity Type.</summary>
    protected override bool CanPaste(object item, int column) => item is EntityRowViewModel { Entity: not null } && column <= SisoTypeColumn;

    protected override void ApplyPastedValue(object item, int column, string value)
    {
        NativeEntity entity = ((EntityRowViewModel)item).Entity!;
        if (column == 0)
        {
            if (!string.Equals(entity.Name, value.Trim(), StringComparison.Ordinal))
            {
                Workbook.RenameEntity(_system.Id, entity.Id, value);
            }
        }
        else if (column == 1)
        {
            Workbook.SetEntityType(_system.Id, entity.Id, value);
        }
        else if (column == SisoTypeColumn)
        {
            Workbook.SetEntitySiso(_system.Id, entity.Id, value);
        }
        else
        {
            Workbook.SetCustomValue(_system.Id, entity.Id, Columns[column - 2].Id, value);
        }
    }

    protected override void AfterPaste()
    {
        RefreshChecks();
        ApplyFilter();
    }

    /// <summary>Rows pasted below the last entity become new entities, named by the first pasted column (Entity Name).</summary>
    private protected override object? AddRowForPaste(IReadOnlyList<string> values, int firstColumn, PasteOutcome outcome)
    {
        string name = values.Count > 0 ? values[0].Trim() : string.Empty;
        if (firstColumn != 0 || name.Length == 0)
        {
            outcome.Errors.Add(Strings.PasteNameNeeded);
            return null;
        }

        try
        {
            var row = new EntityRowViewModel(this, Workbook.AddEntity(_system.Id, name));
            Rows.Add(row);
            outcome.RowsAdded++;
            return row;
        }
        catch (DomainRuleException ex)
        {
            outcome.Errors.Add(ex.Message);
            return null;
        }
    }

    // ---- Cell edits (called by the row setters) ----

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
        && Workbook.CustomColumns.FirstOrDefault(c => c.Id == columnId) is { } column
        && !CustomColumnDefinition.IsValidValue(column.Type, value);

    /// <summary>Delete key on cells that are not whole rows: empties the editable ones (Entity Name is required and stays).</summary>
    public void ClearCells(IEnumerable<(EntityRowViewModel Row, int Column)> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var editable = cells.Where(c => c.Row.Entity is not null && c.Column > 0 && c.Column <= SisoTypeColumn).ToList();
        if (editable.Count == 0)
        {
            return;
        }

        TryChange(() =>
        {
            foreach ((EntityRowViewModel row, int column) in editable)
            {
                long entityId = row.Entity!.Id;
                if (column == 1)
                {
                    Workbook.SetEntityType(_system.Id, entityId, null);
                }
                else if (column == SisoTypeColumn)
                {
                    Workbook.SetEntitySiso(_system.Id, entityId, null);
                }
                else
                {
                    Workbook.SetCustomValue(_system.Id, entityId, Columns[column - 2].Id, null);
                }
            }
        });
        RefreshChecks();
    }

    // ---- Row commands ----

    /// <summary>Deletes rows after a red confirmation that names any overrides and fallback rules pointing at them.</summary>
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
        message.AddRange(entities.Select(DescribeReferences).OfType<string>());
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

        RefreshChecks();
    }

    internal void ToggleFallbackTarget(EntityRowViewModel row) =>
        EditEntity(row, entity => Workbook.SetFallbackTarget(_system.Id, entity.Id, !entity.IsFallbackTarget));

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
        _stickyRow = null;
        Filter = filter;
        OnPropertyChanged(nameof(Filter)); // re-checks the chip even when it was already the filter
        ApplyFilter();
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

    protected override object? RevealRow(int rowIndex)
    {
        EntityRowViewModel? row = Rows.FirstOrDefault(r => r.SheetRow == rowIndex + EntityCheck.FirstDataRow);
        if (row is not null && !IsShown(row))
        {
            SetFilter(TagFilter.All);
        }

        return row;
    }

    private bool IsShown(object item) =>
        item is not EntityRowViewModel row
        || row.IsPending
        || ReferenceEquals(row, _stickyRow)
        || Filter switch
        {
            TagFilter.Tagged => row.Tag == TagState.Tagged,
            TagFilter.NotTagged => row.Tag == TagState.Untagged,
            _ => true,
        };

    /// <summary>Re-applies the filter, except while the grid is in the middle of a row edit (it re-applies afterwards).</summary>
    private void ApplyFilter()
    {
        // With All, every row shows already; a refresh would only cost the grid its current cell.
        if ((Filter != TagFilter.All || RowsView.OfType<EntityRowViewModel>().Count() < Rows.Count) && !IsEditingRow(RowsView))
        {
            RowsView.Refresh();
        }

        UpdateStatus();
    }

    // ---- Custom columns panel ----

    [RelayCommand]
    private void ToggleColumnsPanel() => IsColumnsPanelOpen = !IsColumnsPanelOpen;

    [RelayCommand]
    private void AddColumn()
    {
        int number = 1;
        while (Workbook.CustomColumns.Any(c => string.Equals(c.Name, NewColumnName(number), StringComparison.OrdinalIgnoreCase)))
        {
            number++;
        }

        if (TryChange(() => Workbook.AddCustomColumn(NewColumnName(number), null, CustomColumnType.Text)))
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
            string message = string.Format(CultureInfo.CurrentCulture, Strings.ChangeToNumberMessage, invalid, column.Name);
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

    /// <summary>Always asks first (red), with the number of values the column holds across all systems.</summary>
    internal void RemoveColumn(CustomColumnViewModel column)
    {
        string title = string.Format(CultureInfo.CurrentCulture, Strings.RemoveColumnTitle, column.Name);
        string message = string.Format(CultureInfo.CurrentCulture, Strings.RemoveColumnMessage, Workbook.CountValues(column.Id));
        if (Host.Dialogs.Confirm(title, message, Strings.RemoveColumn, isDanger: true)
            && TryChange(() => Workbook.RemoveCustomColumn(column.Id)))
        {
            OnColumnsChanged();
        }
    }

    // ---- CSV ----

    [RelayCommand]
    private void ImportCsv()
    {
        string? path = Host.Dialogs.ChooseFileToOpen(Strings.ImportCsv, Strings.CsvFileFilter);
        if (path is null)
        {
            return;
        }

        EntityCsvImportResult result;
        try
        {
            using FileStream stream = File.OpenRead(path);
            result = EntityCsvImporter.Read(stream, Workbook, _system.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Host.Dialogs.ShowMessage(Strings.CsvImportFailedTitle, ex.Message);
            return;
        }

        if (!result.IsValid)
        {
            string message = string.Format(CultureInfo.CurrentCulture, Strings.CsvImportFailedMessage, Path.GetFileName(path))
                + Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, result.Errors);
            Host.Dialogs.ShowMessage(Strings.CsvImportFailedTitle, message);
            return;
        }

        if (TryChange(() => EntityCsvImporter.Apply(Workbook, _system.Id, result)))
        {
            ReloadRows();
            Host.Dialogs.ShowMessage(Strings.ImportCsv, string.Format(CultureInfo.CurrentCulture, Strings.CsvImportedMessage, result.Rows.Count));
        }
    }

    [RelayCommand]
    private void ExportCsv() => WriteCsv(Strings.ExportCsv, SafeFileName(_system.Name) + ".csv", () => EntityCsvExporter.Export(Workbook, _system.Id), null);

    [RelayCommand]
    private void ExportCsvTemplate() =>
        WriteCsv(Strings.ExportCsvTemplate, Strings.CsvTemplateFileName, () => EntityCsvExporter.ExportTemplate(Workbook), Strings.CsvTemplateSavedMessage);

    private void WriteCsv(string title, string fileName, Func<string> content, string? doneMessage)
    {
        string? path = Host.Dialogs.ChooseFileToSave(title, Strings.CsvFileFilter, fileName);
        if (path is null)
        {
            return;
        }

        try
        {
            File.WriteAllText(path, content(), EntityCsvColumns.FileEncoding);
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

    /// <summary>After a committed edit: one new usage index, then every row's Check and SISO Name, the counts and the status.</summary>
    private void RefreshChecks()
    {
        _usage = UsageIndex.Build(Workbook);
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
                row.Update(index + EntityCheck.FirstDataRow, checks[index], entry);
            }
            else
            {
                row.Update(null, null, null);
            }
        }

        AllLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterAll, checks.Count);
        TaggedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterTagged, checks.Count(c => c.TagState == TagState.Tagged));
        NotTaggedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterNotTagged, checks.Count(c => c.TagState == TagState.Untagged));
        UpdateStatus();
        if (CurrentItem is { } current && CurrentColumn >= 0)
        {
            CellValue = CellText(current, CurrentColumn);
        }
    }

    private void UpdateStatus()
    {
        int shown = Rows.Count(r => !r.IsPending && IsShown(r));
        StatusText = string.Format(CultureInfo.CurrentCulture, Strings.StatusSystem, shown, _system.Entities.Count, Columns.Count);
    }

    private void ReloadRows()
    {
        Rows.Clear();
        foreach (NativeEntity entity in _system.Entities)
        {
            Rows.Add(new EntityRowViewModel(this, entity));
        }

        RefreshChecks();
        ApplyFilter();
    }

    private void BuildColumns()
    {
        Columns.Clear();
        for (int i = 0; i < Workbook.CustomColumns.Count; i++)
        {
            Columns.Add(new CustomColumnViewModel(this, Workbook.CustomColumns[i], i));
        }
    }

    private void OnColumnsChanged()
    {
        BuildColumns();
        OnPropertyChanged(nameof(SisoTypeColumn));
        OnPropertyChanged(nameof(SisoNameColumn));
        OnPropertyChanged(nameof(CheckColumn));
        RefreshChecks();
        ColumnsChanged?.Invoke(this, EventArgs.Empty);
    }

    private string? DescribeReferences(NativeEntity entity)
    {
        int overrides = Workbook.Overrides.Count(o => o.SystemId == _system.Id && o.EntityId == entity.Id);
        int rules = Workbook.FallbackRules.Count(r => r.EntityBySystem.TryGetValue(_system.Id, out long id) && id == entity.Id);
        return overrides + rules == 0
            ? null
            : string.Format(CultureInfo.CurrentCulture, Strings.DeleteRowReferences, entity.Name, overrides, rules);
    }

    private static string NewColumnName(int number) => string.Format(CultureInfo.CurrentCulture, Strings.NewColumnName, number);

    private static string SafeFileName(string name) =>
        string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
}
