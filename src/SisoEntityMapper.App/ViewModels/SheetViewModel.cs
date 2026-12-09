using CommunityToolkit.Mvvm.ComponentModel;
using SisoEntityMapper.Core;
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
    }

    public event EventHandler<SelectCellRequestedEventArgs>? SelectCellRequested;

    public SheetKind Kind { get; }

    public long? SystemId { get; }

    public string Title { get; }

    [ObservableProperty]
    public partial string StatusText { get; protected set; } = string.Empty;

    /// <summary>The grey text at the end of the toolbar.</summary>
    [ObservableProperty]
    public partial string InfoText { get; protected set; } = string.Empty;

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

    /// <summary>The sheet row number of an item (the header is row 1), or null for rows that are not data (e.g. section rows).</summary>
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

    /// <summary>Asks the view to show a row and select one of its cells, optionally editing it (e.g. the name of an entry just added).</summary>
    protected void RequestSelect(object item, int column, bool beginEdit = false)
    {
        OnCurrentCellChanged(item, column);
        SelectCellRequested?.Invoke(this, new SelectCellRequestedEventArgs(item, column) { BeginEdit = beginEdit });
    }
}
