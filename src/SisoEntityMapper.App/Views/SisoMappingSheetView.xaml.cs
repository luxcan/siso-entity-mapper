using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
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

        AddText(nameof(MappingRowViewModel.CodeText), Strings.SisoEntityType, Strings.CalculatedTip, 150, "CodeCell", "CodeText");
        AddText(nameof(MappingRowViewModel.NameText), Strings.SisoName, Strings.CalculatedTip, 260, "NameCell");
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

    private void AddText(string property, string caption, string toolTip, double width, string cellStyle, string? elementStyle = null)
    {
        DataGridTextColumn column = SheetGridGlue.TextColumn(this, new PropertyPath(property), SheetGridGlue.Header(caption, true, toolTip), width, elementStyle);
        column.CellStyle = (Style)FindResource(cellStyle);
        Grid.Columns.Add(column);
    }
}
