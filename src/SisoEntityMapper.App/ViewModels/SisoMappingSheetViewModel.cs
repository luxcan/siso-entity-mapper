using System.Collections.ObjectModel;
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
/// The SISO Mapping sheet: per SISO type that a system uses, what every system shows it as, then the fallback rules.
/// Columns come in pairs per system (Entity Name, Entity Type). The resolver runs once per committed change.
/// </summary>
public sealed partial class SisoMappingSheetViewModel : SheetViewModel
{
    public const int CodeColumn = 0;
    public const int NameColumn = 1;
    public const int FirstSystemColumn = 2;

    private readonly Dictionary<long, IReadOnlyList<EntityChoice>> _typeChoices = [];
    private readonly Dictionary<long, IReadOnlyList<EntityChoice>> _ruleChoices = [];
    private bool _rebuildAfterEdit;
    private bool _filterAfterEdit;

    public SisoMappingSheetViewModel(ISheetHost host)
        : base(host, SheetKind.SisoMapping, null, Strings.SisoMapping)
    {
        Rebuild();
    }

    /// <summary>The systems, in tab order; each has an Entity Name and an Entity Type column.</summary>
    public IReadOnlyList<SimulationSystem> Systems => Workbook.Systems;

    [ObservableProperty]
    public partial ObservableCollection<MappingRowViewModel> Rows { get; private set; }

    [ObservableProperty]
    public partial ListCollectionView RowsView { get; private set; }

    [ObservableProperty]
    public partial SourceFilter Source { get; private set; }

    [ObservableProperty]
    public partial string SourceAllLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ImportedLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CustomLabel { get; private set; } = string.Empty;

    /// <summary>No system maps any SISO type yet: the sheet says where mappings come from.</summary>
    [ObservableProperty]
    public partial bool HasNoMappedTypes { get; private set; }

    /// <summary>The system column index of the Entity Name cell of system <paramref name="systemIndex"/>.</summary>
    public static int EntityNameColumn(int systemIndex) => FirstSystemColumn + (2 * systemIndex);

    public MappingRowViewModel CreatePendingRow()
    {
        var row = new MappingRowViewModel(this, MappingRowKind.Pending);
        row.Cells = Systems.Select(s => new MappingCellViewModel(this, row, s.Id, _ruleChoices[s.Id])).ToList();
        return row;
    }

    /// <summary>Whether a cell may be edited: system Entity Name cells, and a rule's pattern and description.</summary>
    public static bool CanEdit(object? item, int column) => item is MappingRowViewModel row && row.Kind switch
    {
        MappingRowKind.Type => IsEntityNameColumn(column),
        MappingRowKind.Rule => column is CodeColumn or NameColumn || IsEntityNameColumn(column),
        MappingRowKind.Pending => column == CodeColumn,
        _ => false,
    };

    /// <summary>After the grid finished a row edit: shows a newly added rule in its place, and applies a filter chosen during the edit.</summary>
    public void OnRowEditEnded()
    {
        if (_rebuildAfterEdit || Rows.Any(r => r.Kind == MappingRowKind.Pending))
        {
            _rebuildAfterEdit = false;
            Rebuild();
        }
        else if (_filterAfterEdit)
        {
            ApplyFilter();
        }
    }

    public override int? SheetRowOf(object item) => (item as MappingRowViewModel)?.SheetRow;

    public override string ColumnName(int column)
    {
        if (column == CodeColumn)
        {
            return Strings.SisoEntityType;
        }

        if (column == NameColumn)
        {
            return Strings.SisoName;
        }

        string system = Systems[(column - FirstSystemColumn) / 2].Name;
        return string.Format(
            CultureInfo.CurrentCulture, IsEntityNameColumn(column) ? Strings.SystemEntityNameFormat : Strings.SystemEntityTypeFormat, system);
    }

    public override string CellText(object item, int column)
    {
        if (item is not MappingRowViewModel row)
        {
            return string.Empty;
        }

        if (column == CodeColumn)
        {
            return row.CodeText;
        }

        if (column == NameColumn)
        {
            return row.NameText;
        }

        int index = (column - FirstSystemColumn) / 2;
        if (index >= row.Cells.Count)
        {
            return string.Empty;
        }

        return IsEntityNameColumn(column) ? row.Cells[index].DisplayText : row.Cells[index].EntityTypeText;
    }

    // ---- Paste ----

    public override int ColumnCount => FirstSystemColumn + (2 * Systems.Count);

    protected override IReadOnlyList<object> RowsInViewOrder() =>
        RowsView.OfType<MappingRowViewModel>().Where(r => r.Kind != MappingRowKind.Pending).ToList<object>();

    /// <summary>The same cells as typing: system Entity Name cells, and a rule's pattern and description.</summary>
    protected override bool CanPaste(object item, int column) => CanEdit(item, column);

    protected override void ApplyPastedValue(object item, int column, string value)
    {
        var row = (MappingRowViewModel)item;
        if (column == CodeColumn)
        {
            if (!SisoPattern.TryParse(value, out SisoPattern? pattern))
            {
                throw new FormatException(Strings.InvalidPatternMessage);
            }

            if (!pattern!.Equals(row.Rule!.Pattern))
            {
                Workbook.ChangeFallbackPattern(row.Rule.Id, pattern);
            }
        }
        else if (column == NameColumn)
        {
            Workbook.SetFallbackDescription(row.Rule!.Id, value);
        }
        else
        {
            PasteEntity(row.Cells[(column - FirstSystemColumn) / 2], value);
        }
    }

    protected override void AfterPaste() => RefreshCells();

    /// <summary>
    /// A pasted entity name sets the override (or rule target); blank, "Not Mapped", "(Default)" or "(None)" clears it.
    /// Text copied from this sheet works too: the "  (Chosen Of 2)" style suffix is ignored, and a cell that already
    /// shows the entity is left as it is (so pasting a column back does not turn every cell into an override).
    /// </summary>
    private void PasteEntity(MappingCellViewModel cell, string value)
    {
        SimulationSystem system = Systems.First(s => s.Id == cell.SystemId);
        string name = value.Trim();
        int suffix = name.IndexOf("  (", StringComparison.Ordinal);
        if (suffix > 0)
        {
            name = name[..suffix];
        }

        long? entityId = null;
        if (name.Length > 0 && name != MappingCell.NotMapped.DisplayText && name != Strings.DefaultChoice && name != Strings.NoneChoice)
        {
            entityId = system.Entities.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))?.Id
                ?? throw new DomainRuleException(string.Format(CultureInfo.CurrentCulture, Strings.NoEntityNamed, system.Name, name));
        }

        if (entityId is not null && cell.Cell?.Entity?.Id == entityId && !cell.IsCollision)
        {
            return;
        }

        if (cell.Row.Rule is { } rule)
        {
            Workbook.SetFallbackTarget(rule.Id, system.Id, entityId);
        }
        else if (entityId is long id)
        {
            Workbook.SetOverride(cell.Row.Source!.Code!.Value, system.Id, id);
        }
        else
        {
            Workbook.ClearOverride(cell.Row.Source!.Code!.Value, system.Id);
        }
    }

    // ---- Edits ----

    internal void Choose(MappingCellViewModel cell, EntityChoice? choice)
    {
        long? entityId = choice?.EntityId;
        MappingRowViewModel row = cell.Row;
        if (row.Kind == MappingRowKind.Type && row.Source?.Code is SisoEntityType code)
        {
            TryChange(() =>
            {
                if (entityId is long id)
                {
                    Workbook.SetOverride(code, cell.SystemId, id);
                }
                else
                {
                    Workbook.ClearOverride(code, cell.SystemId);
                }
            });
        }
        else if (row.Rule is { } rule)
        {
            TryChange(() => Workbook.SetFallbackTarget(rule.Id, cell.SystemId, entityId));
        }

        RefreshCells();
    }

    internal void SetPattern(MappingRowViewModel row, string? text)
    {
        if (row.Kind is not (MappingRowKind.Rule or MappingRowKind.Pending) || string.Equals(row.CodeText, text?.Trim(), StringComparison.Ordinal))
        {
            return;
        }

        if (!SisoPattern.TryParse(text, out SisoPattern? pattern))
        {
            Host.Dialogs.ShowMessage(Strings.CannotChangeTitle, Strings.InvalidPatternMessage);
            row.Refresh();
            return;
        }

        if (row.Rule is { } rule)
        {
            TryChange(() => Workbook.ChangeFallbackPattern(rule.Id, pattern!));
            RefreshCells();
        }
        else if (TryChange(() => Workbook.AddFallbackRule(pattern!)))
        {
            _rebuildAfterEdit = true;
        }

        row.Refresh();
    }

    internal void SetDescription(MappingRowViewModel row, string? text)
    {
        if (row.Rule is { } rule && !string.Equals(rule.Description, text?.Trim() ?? string.Empty, StringComparison.Ordinal))
        {
            TryChange(() => Workbook.SetFallbackDescription(rule.Id, text));
        }

        row.Refresh();
    }

    /// <summary>Removes a fallback rule after a red confirmation that says how many cells it currently resolves.</summary>
    public void DeleteRule(MappingRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Rule is not { } rule)
        {
            return;
        }

        int usedBy = Rows.Where(r => r.Kind == MappingRowKind.Type)
            .SelectMany(r => r.Cells)
            .Count(c => c.Kind == MappingKind.Fallback && rule.Pattern.Equals(c.Cell!.ViaRule));
        string title = string.Format(CultureInfo.CurrentCulture, Strings.DeleteRuleTitle, rule.Pattern.ToShortString());
        string message = string.Format(CultureInfo.CurrentCulture, Strings.DeleteRuleMessage, usedBy) + Environment.NewLine + Environment.NewLine + Strings.CannotBeUndone;
        if (Host.Dialogs.Confirm(title, message, Strings.DeleteRule, isDanger: true) && TryChange(() => Workbook.RemoveFallbackRule(rule.Id)))
        {
            Rebuild();
        }
    }

    /// <summary>Removes the override on the selected Entity Name cell.</summary>
    [RelayCommand(CanExecute = nameof(CanResetCell))]
    private void ResetCell()
    {
        if (CurrentOverrideCell() is { } cell)
        {
            Choose(cell, null);
            if (CurrentItem is { } item)
            {
                CellValue = CellText(item, CurrentColumn);
            }
        }
    }

    private bool CanResetCell() => CurrentOverrideCell() is not null;

    protected override void OnCurrentCellChanged() => ResetCellCommand.NotifyCanExecuteChanged();

    /// <summary>The row of a problem; a search or filter that hides it is cleared first.</summary>
    protected override object? RevealRow(int rowIndex)
    {
        MappingRowViewModel? row = Rows.FirstOrDefault(r => r.SheetRow == rowIndex + Core.Checks.EntityCheck.FirstDataRow);
        if (row is not null && !IsShown(row))
        {
            Source = SourceFilter.All;
            if (SearchText.Length > 0)
            {
                SearchText = string.Empty; // re-applies the filter
            }
            else
            {
                ApplyFilter();
            }
        }

        return row;
    }

    protected override void OnSearchChanged() => ApplyFilter();

    // ---- Source filter ----

    [RelayCommand]
    private void SetSource(SourceFilter source)
    {
        RequestEndEdit();
        Source = source;
        OnPropertyChanged(nameof(Source)); // re-checks the chip even when it was already the filter
        ApplyFilter();
    }

    /// <summary>Re-applies the filter and the search; while the grid is adding or editing a row, once that edit has ended.</summary>
    private void ApplyFilter()
    {
        _filterAfterEdit = IsEditingRow(RowsView);
        if (!_filterAfterEdit)
        {
            RowsView.Refresh();
        }

        List<MappingRowViewModel> typeRows = Rows.Where(r => r.Kind == MappingRowKind.Type).ToList();
        SearchCountText = SearchCount(typeRows.Count(IsShown), typeRows.Count);
        UpdateStatus();
    }

    // Sections and fallback rules always show; the filter and the search pick SISO type rows.
    private bool IsShown(object item) =>
        item is not MappingRowViewModel { Kind: MappingRowKind.Type } row
        || (Source switch
        {
            SourceFilter.Imported => row.Source?.Code is SisoEntityType code && Workbook.SisoList.IsImported(code),
            SourceFilter.Custom => row.Source?.Code is SisoEntityType code && !Workbook.SisoList.IsImported(code) && Workbook.SisoList.IsCustom(code),
            _ => true,
        } && row.MatchesSearch(SearchQuery));

    // ---- Helpers ----

    private MappingCellViewModel? CurrentOverrideCell()
    {
        if (CurrentItem is not MappingRowViewModel { Kind: MappingRowKind.Type } row || !IsEntityNameColumn(CurrentColumn))
        {
            return null;
        }

        int index = (CurrentColumn - FirstSystemColumn) / 2;
        return index < row.Cells.Count && row.Cells[index].Kind == MappingKind.Override ? row.Cells[index] : null;
    }

    private static bool IsEntityNameColumn(int column) => column >= FirstSystemColumn && (column - FirstSystemColumn) % 2 == 0;

    /// <summary>Recreates the rows (sections, SISO types, rules) and the drop-down choices.</summary>
    [MemberNotNull(nameof(Rows), nameof(RowsView))]
    private void Rebuild()
    {
        _typeChoices.Clear();
        _ruleChoices.Clear();
        foreach (SimulationSystem system in Systems)
        {
            List<EntityChoice> entities = system.Entities.Select(e => new EntityChoice(e.Id, e.Name)).ToList();
            _typeChoices[system.Id] = [new EntityChoice(null, Strings.DefaultChoice), .. entities];
            _ruleChoices[system.Id] = [new EntityChoice(null, Strings.NoneChoice), .. entities];
        }

        IReadOnlyList<MappingRow> resolved = MappingResolver.BuildRows(Workbook, UsageIndex.Build(Workbook));
        var rows = new List<MappingRowViewModel> { new(this, MappingRowKind.Section, Strings.MappedTypesSection) };
        rows.AddRange(resolved.Where(r => !r.IsRule).Select(NewRow));
        rows.Add(new MappingRowViewModel(this, MappingRowKind.Section, Strings.FallbackRulesSection));
        rows.AddRange(resolved.Where(r => r.IsRule).Select(NewRow));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].SheetRow = i + Core.Checks.EntityCheck.FirstDataRow;
        }

        Rows = new ObservableCollection<MappingRowViewModel>(rows);
        RowsView = new ListCollectionView(Rows) { Filter = IsShown };
        _filterAfterEdit = false;

        List<MappingRowViewModel> typeRows = rows.Where(r => r.Kind == MappingRowKind.Type).ToList();
        HasNoMappedTypes = typeRows.Count == 0;
        SearchCountText = SearchCount(typeRows.Count(IsShown), typeRows.Count);
        int imported = typeRows.Count(r => r.Source!.Code is SisoEntityType c && Workbook.SisoList.IsImported(c));
        int custom = typeRows.Count(r => r.Source!.Code is SisoEntityType c && !Workbook.SisoList.IsImported(c) && Workbook.SisoList.IsCustom(c));
        SourceAllLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterAll, typeRows.Count);
        ImportedLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterImported, imported);
        CustomLabel = string.Format(CultureInfo.CurrentCulture, Strings.FilterCustom, custom);
        UpdateStatus();
    }

    /// <summary>Re-resolves every cell in place after an override, rule target or pattern change (the rows stay the same).</summary>
    private void RefreshCells()
    {
        IReadOnlyList<MappingRow> resolved = MappingResolver.BuildRows(Workbook, UsageIndex.Build(Workbook));
        var byCode = resolved.Where(r => !r.IsRule).ToDictionary(r => r.Code!.Value);
        var byRule = resolved.Where(r => r.IsRule).ToDictionary(r => r.Rule!.Id);
        foreach (MappingRowViewModel row in Rows)
        {
            MappingRow? fresh = row.Kind switch
            {
                MappingRowKind.Type => byCode.GetValueOrDefault(row.Source!.Code!.Value),
                MappingRowKind.Rule => byRule.GetValueOrDefault(row.Rule!.Id),
                _ => null,
            };
            if (fresh is not null)
            {
                row.Update(fresh);
            }
        }

        UpdateStatus();
        ResetCellCommand.NotifyCanExecuteChanged();
    }

    private MappingRowViewModel NewRow(MappingRow source)
    {
        var row = new MappingRowViewModel(this, source.IsRule ? MappingRowKind.Rule : MappingRowKind.Type);
        Dictionary<long, IReadOnlyList<EntityChoice>> choices = source.IsRule ? _ruleChoices : _typeChoices;
        row.Cells = Systems.Select(s => new MappingCellViewModel(this, row, s.Id, choices[s.Id])).ToList();
        row.Update(source);
        return row;
    }

    /// <summary>Counts Entity Name cells of the visible SISO type rows.</summary>
    private void UpdateStatus() =>
        StatusText = MappingSummary.For(Rows.Where(r => r.Kind == MappingRowKind.Type && IsShown(r)).Select(r => r.Source!)).Text;
}
