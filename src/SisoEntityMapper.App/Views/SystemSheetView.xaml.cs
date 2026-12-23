using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// A system sheet. Code-behind is view glue only: it generates the columns (fixed ones plus one per custom column, in the
/// system's order), reports a dragged column, creates add-row rows, and passes the Delete key and row-edit endings to the view model.
/// </summary>
public partial class SystemSheetView : UserControl
{
    private readonly SlidingPane _columnsPane;
    private readonly Dictionary<DataGridColumn, SystemColumn> _shown = [];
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
        _shown.Clear();
        foreach (SystemColumn shown in sheet.ShownColumns)
        {
            DataGridColumn column = BuildColumn(sheet, shown);
            _shown[column] = shown;
            Grid.Columns.Add(column);
        }
    }

    private DataGridColumn BuildColumn(SystemSheetViewModel sheet, SystemColumn shown)
    {
        string name = sheet.ColumnName(shown);
        switch (shown.Kind)
        {
            // Entity Name, Entity Type and the custom columns check typed text on the cell.
            case SystemColumnKind.EntityName:
                return SheetGridGlue.TextColumn(
                    this, new PropertyPath(nameof(EntityRowViewModel.Name)), Header(name, false), 190, checksText: true, search: SearchMatch.Text);
            case SystemColumnKind.EntityType:
                return SheetGridGlue.TextColumn(
                    this, new PropertyPath(nameof(EntityRowViewModel.EntityType)), Header(name, false), 210, "CodeText", "NativeCompletionEditor", checksText: true, search: SearchMatch.Text);
            case SystemColumnKind.Custom:
                CustomColumnViewModel custom = sheet.Columns.First(c => c.Id == shown.CustomColumnId);
                DataGridTextColumn column = SheetGridGlue.TextColumn(
                    this,
                    new PropertyPath("[(0)]", custom.Id),
                    SheetGridGlue.Header(name, false, Strings.EditableTip, isCustomColumn: true),
                    120,
                    custom.IsNumber ? "NumberText" : null,
                    custom.IsNumber ? "NumberCellEditor" : null,
                    checksText: true);
                column.CellStyle = InvalidValueCellStyle(custom.Id);
                return column;
            case SystemColumnKind.SisoEntityType:
                return new SisoTypeColumn { Header = Header(name, false), Width = new DataGridLength(190) };
            case SystemColumnKind.SisoName:
                var sisoName = (SearchTextColumn)SheetGridGlue.TextColumn(
                    this, new PropertyPath(nameof(EntityRowViewModel.SisoName)), Header(name, true), 260, search: SearchMatch.SisoName);
                sisoName.SearchedBinding = new Binding(nameof(EntityRowViewModel.SisoFullName)); // the search looks in the whole name
                sisoName.ShowsEnd = true;
                sisoName.CellStyle = (Style)FindResource("SisoNameCell");
                return sisoName;
            case SystemColumnKind.SisoStatus:
                DataGridTextColumn status = SheetGridGlue.TextColumn(this, new PropertyPath(nameof(EntityRowViewModel.StatusText)), Header(name, true), 150);
                status.CellStyle = (Style)FindResource("SisoStatusCell");
                return status;
            default:
                DataGridTextColumn check = SheetGridGlue.TextColumn(this, new PropertyPath(nameof(EntityRowViewModel.CheckText)), Header(name, true), 190);
                check.CellStyle = (Style)FindResource("CheckCell");
                return check;
        }
    }

    // A cell still being edited is committed first; one that refused its value keeps its column where it is.
    private void OnColumnReordering(object? sender, DataGridColumnReorderingEventArgs e) => e.Cancel = _sheet?.RequestEndEdit() == false;

    // The grid has moved the column itself (widths kept); the sheet takes over the order and saves it.
    private void OnColumnReordered(object? sender, DataGridColumnEventArgs e) =>
        _sheet?.MoveColumns(Grid.Columns.OrderBy(c => c.DisplayIndex).Select(c => _shown[c]));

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
