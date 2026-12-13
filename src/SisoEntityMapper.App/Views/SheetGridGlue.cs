using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// View glue shared by the sheet views: reports the current cell to the sheet, selects a cell when the sheet asks,
/// tells the sheet when a row edit ended, and turns the Delete key into "delete rows" or "clear cells".
/// </summary>
internal sealed class SheetGridGlue
{
    private readonly DataGrid _grid;
    private SheetViewModel? _sheet;
    private DataGridCellInfo? _lastCell;

    public SheetGridGlue(FrameworkElement view, DataGrid grid)
    {
        _grid = grid;
        view.DataContextChanged += OnDataContextChanged;
        grid.CurrentCellChanged += (_, _) => OnCurrentCellChanged();
        ((INotifyCollectionChanged)grid.Items).CollectionChanged += OnItemsChanged;
        grid.RowEditEnding += (_, _) => grid.Dispatcher.BeginInvoke(DispatcherPriority.Background, () => RowEditEnded?.Invoke());
        grid.PreviewKeyDown += OnPreviewKeyDown;
        CommandManager.AddPreviewExecutedHandler(grid, OnPreviewExecuted);
        grid.SetBinding(SearchHighlight.QueryProperty, new Binding(nameof(SheetViewModel.SearchText))); // the cells highlight it

        // Like Excel, a cell's value is applied as soon as the cell is committed (the grid would hold it until the row ends).
        // Not while a message box is open: that is the cell's own commit showing why it was rejected, and committing
        // again from inside the box would apply the value (and show the message) a second time.
        // A cell that refused its value (the reason shows beside it) keeps the cursor, even after a click elsewhere,
        // until it is fixed or Esc cancels it; committing it again would only refuse it again, endlessly.
        grid.CellEditEnding += (_, e) =>
        {
            if (e.EditAction != DataGridEditAction.Commit)
            {
                // Esc: the formula bar may still show what was typed (the SISO type editor publishes it); show the kept value.
                grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, OnCurrentCellChanged);
                return;
            }

            FrameworkElement editor = e.EditingElement;
            var cell = new DataGridCellInfo(e.Row.Item, e.Column);
            grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                if (Validation.GetHasError(editor))
                {
                    if (editor.IsVisible)
                    {
                        grid.CurrentCell = cell;
                        grid.SelectedCells.Clear();
                        grid.SelectedCells.Add(cell);
                        editor.Focus();
                    }
                }
                else if (!ComponentDispatcher.IsThreadModal)
                {
                    grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
                }
            });
        };
    }

    /// <summary>After the grid committed or cancelled a row edit (raised once the grid is done with the row).</summary>
    public event Action? RowEditEnded;

    /// <summary>Delete pressed outside an editor: the whole rows selected (if any), else the selected cells (item, column).</summary>
    public event Action<IReadOnlyList<object>, IReadOnlyList<(object Item, int Column)>>? DeletePressed;

    public static SheetColumnHeader Header(string caption, bool isReadOnly, string toolTip, bool isCustomColumn = false) => new()
    {
        Caption = caption,
        IsReadOnly = isReadOnly,
        IsCustomColumn = isCustomColumn,
        ToolTip = caption + " " + toolTip,
    };

    /// <summary>
    /// A text column bound to <paramref name="path"/>; read-only columns get the grey cell style. With
    /// <paramref name="checkColumn"/> (its sheet column), typed text is checked by the row before the cell commits
    /// (<see cref="CellTextRule"/>), so a refused value stays in its cell with the reason beside it. A
    /// column the search looks in (<paramref name="search"/>: how) highlights what it matched (<see cref="SearchTextColumn"/>).
    /// </summary>
    public static DataGridTextColumn TextColumn(
        FrameworkElement resources, PropertyPath path, SheetColumnHeader header, double width, string? elementStyle = null, string? editorStyle = null,
        int? checkColumn = null, SearchMatch? search = null)
    {
        var binding = new Binding { Path = path, Mode = header.IsReadOnly ? BindingMode.OneWay : BindingMode.TwoWay };
        if (checkColumn is int sheetColumn)
        {
            binding.ValidationRules.Add(new CellTextRule { Column = sheetColumn });
        }

        DataGridTextColumn column = search is { } match ? new SearchTextColumn { Match = match } : new DataGridTextColumn();
        column.Header = header;
        column.Binding = binding;
        column.IsReadOnly = header.IsReadOnly;
        column.Width = new DataGridLength(width);
        column.EditingElementStyle = (Style)resources.FindResource(editorStyle ?? "CellEditor");
        if (elementStyle is not null)
        {
            column.ElementStyle = (Style)resources.FindResource(elementStyle);
        }

        if (header.IsReadOnly)
        {
            column.CellStyle = (Style)resources.FindResource("ReadOnlyCell");
        }

        return column;
    }

    private void OnCurrentCellChanged()
    {
        DataGridCellInfo cell = _grid.CurrentCell;

        // Focus moving to another control (outside the toolbars' own focus scopes) leaves an "unset" cell, not a real change.
        if (cell.Item == DependencyProperty.UnsetValue)
        {
            return;
        }
        if (cell.Item is not null && cell.Column is not null)
        {
            _lastCell = cell;
        }

        _sheet?.OnCurrentCellChanged(cell.Item == CollectionView.NewItemPlaceholder ? null : cell.Item, cell.Column?.DisplayIndex ?? -1);
    }

    // A filter refresh resets the grid's items and with them its current cell; put it back when its row is still shown.
    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Reset || _lastCell is not { } last)
        {
            return;
        }

        _grid.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (_grid.CurrentCell.Item is null && _grid.Items.Contains(last.Item) && _grid.Columns.Contains(last.Column))
            {
                _grid.CurrentCell = last;
                _grid.SelectedCells.Clear();
                _grid.SelectedCells.Add(last);
            }
        });
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_sheet is not null)
        {
            _sheet.SelectCellRequested -= OnSelectCellRequested;
            _sheet.EndEditRequested -= OnEndEditRequested;
        }

        _sheet = e.NewValue as SheetViewModel;
        if (_sheet is not null)
        {
            _sheet.SelectCellRequested += OnSelectCellRequested;
            _sheet.EndEditRequested += OnEndEditRequested;
            if (_sheet.TakePendingSelect() is { } pending)
            {
                OnSelectCellRequested(_sheet, pending);
            }
        }
    }

    // Commits the cell and its row, like clicking another cell; the row edit's end is reported as usual (RowEditEnded).
    private void OnEndEditRequested(object? sender, EventArgs e) => _grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);

    // Deferred: the sheet may just have replaced its rows, which the grid picks up first.
    private void OnSelectCellRequested(object? sender, SelectCellRequestedEventArgs e) =>
        _grid.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            DataGridColumn? column = _grid.Columns.FirstOrDefault(c => c.DisplayIndex == e.Column);
            if (column is null || !_grid.Items.Contains(e.Item))
            {
                return;
            }

            _grid.ScrollIntoView(e.Item, column);
            _grid.SelectedCells.Clear();
            var cell = new DataGridCellInfo(e.Item, column);
            _grid.CurrentCell = cell;
            _grid.SelectedCells.Add(cell);
            _grid.Focus();
            if (e.BeginEdit)
            {
                _grid.BeginEdit();
            }
        });

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && e.OriginalSource is DataGridCell)
        {
            PasteIntoSelection();
            e.Handled = true;
            return;
        }

        if (e.Key != Key.Delete || e.OriginalSource is not DataGridCell || DeletePressed is null)
        {
            return;
        }

        var cells = _grid.SelectedCells
            .Where(c => c.Item != CollectionView.NewItemPlaceholder && c.Column is not null)
            .Select(c => (c.Item, c.Column.DisplayIndex))
            .ToList();
        var wholeRows = cells.GroupBy(c => c.Item)
            .Where(g => g.Count() == _grid.Columns.Count)
            .Select(g => g.Key)
            .ToList();
        DeletePressed(wholeRows, cells);
        e.Handled = true;
    }

    /// <summary>
    /// Ctrl+C (and any other Copy) on selected cells: the sheet's own copy (<see cref="GridClipboard"/>), which Excel can
    /// paste. Inside a cell being edited the editor copies its own selected text, as usual.
    /// </summary>
    private void OnPreviewExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        if (e.Command != ApplicationCommands.Copy || e.OriginalSource is TextBoxBase || _sheet is null)
        {
            return;
        }

        List<List<string>> rows = GridClipboard.Selection(_grid, _sheet.CellText);
        if (rows.Count > 0 && GridClipboard.Copy(rows) is { } problem)
        {
            _sheet.ShowCopyFailed(problem);
        }

        e.Handled = true;
    }

    /// <summary>Ctrl+V on selected cells: the sheet pastes the clipboard's cells from the top-left selected cell, like Excel.</summary>
    private void PasteIntoSelection()
    {
        if (_sheet is null || !Clipboard.ContainsText())
        {
            return;
        }

        List<(object? Item, int Column)> selection = _grid.SelectedCells
            .Where(c => c.Column is not null)
            .Select(c => (c.Item == CollectionView.NewItemPlaceholder ? null : c.Item, c.Column.DisplayIndex))
            .ToList();
        if (selection.Count == 0 && _grid.CurrentCell.Column is { } column)
        {
            object? item = _grid.CurrentCell.Item;
            selection.Add((item == CollectionView.NewItemPlaceholder ? null : item, column.DisplayIndex));
        }

        _sheet.PasteText(Clipboard.GetText(), selection);
    }
}
