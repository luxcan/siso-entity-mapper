using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// A system sheet. Code-behind is view glue only: it generates the columns (fixed ones plus one per custom column),
/// creates add-row rows, and passes the Delete key and row-edit endings to the view model.
/// </summary>
public partial class SystemSheetView : UserControl
{
    private readonly SlidingPane _columnsPane;
    private SystemSheetViewModel? _sheet;

    public SystemSheetView()
    {
        InitializeComponent();
        _columnsPane = new SlidingPane(ColumnsHost, ColumnsPanel, ColumnsPanel.Width);
        var glue = new SheetGridGlue(this, Grid);
        glue.RowEditEnded += () => _sheet?.OnRowEditEnded();
        glue.DeletePressed += OnDeletePressed;
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_sheet is not null)
        {
            _sheet.ColumnsChanged -= OnColumnsChanged;
            _sheet.ColumnAdded -= OnColumnAdded;
            _sheet.PropertyChanged -= OnSheetPropertyChanged;
        }

        _sheet = e.NewValue as SystemSheetViewModel;
        if (_sheet is not null)
        {
            _sheet.ColumnsChanged += OnColumnsChanged;
            _sheet.ColumnAdded += OnColumnAdded;
            _sheet.PropertyChanged += OnSheetPropertyChanged;
            BuildColumns(_sheet);
            _columnsPane.Show(_sheet.IsColumnsPanelOpen, animate: false);
        }
    }

    private void OnSheetPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemSheetViewModel.IsColumnsPanelOpen) && _sheet is not null)
        {
            _columnsPane.Show(_sheet.IsColumnsPanelOpen);
        }
    }

    private void OnColumnsChanged(object? sender, EventArgs e)
    {
        if (_sheet is not null)
        {
            Grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
            BuildColumns(_sheet);
        }
    }

    // Once the panel shows the new column, put the cursor in its name with the default text selected.
    private void OnColumnAdded(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (ColumnList.ItemContainerGenerator.ContainerFromIndex(ColumnList.Items.Count - 1) is ContentPresenter item
                && item.ContentTemplate.FindName("NameBox", item) is TextBox name)
            {
                name.Focus();
                name.SelectAll();
            }
        });

    private void BuildColumns(SystemSheetViewModel sheet)
    {
        Grid.Columns.Clear();
        // Entity Name, Entity Type and the custom columns check typed text on the cell (sheet columns 0, 1, 2…).
        Grid.Columns.Add(SheetGridGlue.TextColumn(
            this, new PropertyPath(nameof(EntityRowViewModel.Name)), Header(Strings.EntityName, false), 190, checkColumn: 0, search: SearchMatch.Text));
        Grid.Columns.Add(SheetGridGlue.TextColumn(
            this, new PropertyPath(nameof(EntityRowViewModel.EntityType)), Header(Strings.EntityType, false), 210, "CodeText", "NativeCompletionEditor", checkColumn: 1, search: SearchMatch.Text));

        for (int i = 0; i < sheet.Columns.Count; i++)
        {
            CustomColumnViewModel custom = sheet.Columns[i];
            DataGridTextColumn column = SheetGridGlue.TextColumn(
                this,
                new PropertyPath("[(0)]", custom.Id),
                SheetGridGlue.Header(custom.HeaderText, false, Strings.EditableTip, isCustomColumn: true),
                120,
                custom.IsNumber ? "NumberText" : null,
                custom.IsNumber ? "NumberCellEditor" : null,
                checkColumn: 2 + i);
            column.CellStyle = InvalidValueCellStyle(custom.Id);
            Grid.Columns.Add(column);
        }

        Grid.Columns.Add(new SisoTypeColumn
        {
            Header = Header(Strings.SisoEntityType, false),
            Width = new DataGridLength(190),
        });
        DataGridTextColumn sisoName = SheetGridGlue.TextColumn(
            this, new PropertyPath(nameof(EntityRowViewModel.SisoName)), Header(Strings.SisoName, true), 260, search: SearchMatch.SisoName);
        ((SearchTextColumn)sisoName).SearchedBinding = new Binding(nameof(EntityRowViewModel.SisoFullName)); // the search looks in the whole name
        ((SearchTextColumn)sisoName).ShowsEnd = true;
        sisoName.CellStyle = (Style)FindResource("SisoNameCell");
        Grid.Columns.Add(sisoName);
        DataGridTextColumn status = SheetGridGlue.TextColumn(
            this, new PropertyPath(nameof(EntityRowViewModel.StatusText)), Header(Strings.SisoStatus, true), 150);
        status.CellStyle = (Style)FindResource("SisoStatusCell");
        Grid.Columns.Add(status);
        DataGridTextColumn check = SheetGridGlue.TextColumn(
            this, new PropertyPath(nameof(EntityRowViewModel.CheckText)), Header(Strings.Check, true), 190);
        check.CellStyle = (Style)FindResource("CheckCell");
        Grid.Columns.Add(check);
    }

    /// <summary>Values kept after a Text → Number change that are not numbers show red.</summary>
    private Style InvalidValueCellStyle(long columnId)
    {
        var style = new Style(typeof(DataGridCell), (Style)FindResource("SheetCell"));
        var trigger = new DataTrigger { Binding = new Binding { Path = new PropertyPath("Invalid[(0)]", columnId) }, Value = true };
        trigger.Setters.Add(new Setter(BackgroundProperty, new DynamicResourceExtension("ErrorBackgroundBrush")));
        trigger.Setters.Add(new Setter(ForegroundProperty, new DynamicResourceExtension("ErrorTextBrush")));
        style.Triggers.Add(trigger);
        return style;
    }

    private static SheetColumnHeader Header(string caption, bool isReadOnly) =>
        SheetGridGlue.Header(caption, isReadOnly, isReadOnly ? Strings.CalculatedTip : Strings.EditableTip);

    private void OnAddingNewItem(object? sender, AddingNewItemEventArgs e) => e.NewItem = _sheet?.CreatePendingRow();

    private void OnDeletePressed(IReadOnlyList<object> wholeRows, IReadOnlyList<(object Item, int Column)> cells)
    {
        if (_sheet is null)
        {
            return;
        }

        if (wholeRows.Count > 0)
        {
            _sheet.DeleteRows(wholeRows.OfType<EntityRowViewModel>().ToList());
        }
        else
        {
            _sheet.ClearCells(cells.Where(c => c.Item is EntityRowViewModel).Select(c => ((EntityRowViewModel)c.Item, c.Column)));
        }
    }
}
