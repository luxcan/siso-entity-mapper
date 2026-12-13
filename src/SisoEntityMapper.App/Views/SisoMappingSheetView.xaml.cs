using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// The SISO Mapping sheet, read-only. Code-behind is view glue only: the fixed columns, then one column per system
/// (generated from the systems) that lists the entities mapping to the row's type.
/// </summary>
public partial class SisoMappingSheetView : UserControl
{
    public SisoMappingSheetView()
    {
        InitializeComponent();
        _ = new SheetGridGlue(this, Grid);
        Grid.PreviewKeyDown += OnPreviewKeyDown;
        DataContextChanged += (_, _) => BuildColumns();
    }

    private SisoMappingSheetViewModel? Sheet => DataContext as SisoMappingSheetViewModel;

    private void BuildColumns()
    {
        Grid.Columns.Clear();
        if (Sheet is not { } sheet)
        {
            return;
        }

        AddText(nameof(MappingRowViewModel.CodeText), Strings.SisoEntityType, Strings.CalculatedTip, 150, "CodeCell", "CodeText", SearchMatch.Code);
        AddText(nameof(MappingRowViewModel.NameText), Strings.SisoName, Strings.CalculatedTip, 260, "NameCell", search: SearchMatch.SisoName);
        AddText(nameof(MappingRowViewModel.SourceText), Strings.Source, Strings.CalculatedTip, 90, "ReadOnlyCell");
        AddText(nameof(MappingRowViewModel.StatusText), Strings.SisoStatus, Strings.CalculatedTip, 130, "StatusCell");
        AddText(nameof(MappingRowViewModel.CoverageText), Strings.CoverageHeader, Strings.CoverageTip, 90, "CoverageCell");

        for (int i = 0; i < sheet.Systems.Count; i++)
        {
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetBinding(ContentPresenter.ContentProperty, new Binding($"{nameof(MappingRowViewModel.Entities)}[{i}]"));
            presenter.SetValue(ContentPresenter.ContentTemplateProperty, FindResource("SystemCell"));
            Grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = SheetGridGlue.Header(sheet.Systems[i].Name, true, Strings.MappingSystemTip),
                CellTemplate = new DataTemplate { VisualTree = presenter },
                CellStyle = (Style)FindResource("SystemCellStyle"),
                IsReadOnly = true,
                Width = new DataGridLength(220),
            });
        }
    }

    /// <summary>Enter on a system's cell opens its first entity (the links themselves are for the mouse).</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && Sheet?.OpenEntityInCurrentCell() == true)
        {
            e.Handled = true;
        }
    }

    private void AddText(string property, string caption, string toolTip, double width, string cellStyle, string? elementStyle = null, SearchMatch? search = null)
    {
        DataGridTextColumn column = SheetGridGlue.TextColumn(
            this, new PropertyPath(property), SheetGridGlue.Header(caption, true, toolTip), width, elementStyle, search: search);
        column.CellStyle = (Style)FindResource(cellStyle);
        Grid.Columns.Add(column);
    }
}
