using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// The SISO Mapping sheet. Code-behind is view glue only: two columns per system (generated from the systems),
/// per-cell editability, add-rule rows and the Delete key.
/// </summary>
public partial class SisoMappingSheetView : UserControl
{
    public SisoMappingSheetView()
    {
        InitializeComponent();
        var glue = new SheetGridGlue(this, Grid);
        glue.RowEditEnded += () => Sheet?.OnRowEditEnded();
        glue.DeletePressed += (wholeRows, _) =>
        {
            foreach (MappingRowViewModel row in wholeRows.OfType<MappingRowViewModel>().Where(r => r.IsRule))
            {
                Sheet?.DeleteRule(row);
            }
        };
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

        DataGridTextColumn code = SheetGridGlue.TextColumn(
            this,
            new PropertyPath(nameof(MappingRowViewModel.CodeText)),
            SheetGridGlue.Header(Strings.SisoEntityType, true, Strings.EditableOnRulesTip),
            250,
            "CodeText",
            "CodeCellEditor");
        code.IsReadOnly = false;
        code.Binding = new Binding(nameof(MappingRowViewModel.CodeText)) { Mode = BindingMode.TwoWay };
        code.CellStyle = (Style)FindResource("CodeCell");
        Grid.Columns.Add(code);

        DataGridTextColumn name = SheetGridGlue.TextColumn(
            this,
            new PropertyPath(nameof(MappingRowViewModel.NameText)),
            SheetGridGlue.Header(Strings.SisoName, true, Strings.EditableOnRulesTip),
            260);
        name.IsReadOnly = false;
        name.Binding = new Binding(nameof(MappingRowViewModel.NameText)) { Mode = BindingMode.TwoWay };
        name.CellStyle = (Style)FindResource("NameCell");
        Grid.Columns.Add(name);

        for (int i = 0; i < sheet.Systems.Count; i++)
        {
            string system = sheet.Systems[i].Name;
            Grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = SheetGridGlue.Header(
                    string.Format(CultureInfo.CurrentCulture, Strings.SystemEntityNameFormat, system), false, Strings.EditableOverrideTip),
                CellTemplate = CellTemplate(i, "MappingNameCell"),
                CellEditingTemplate = CellTemplate(i, "MappingNameEditor"),
                Width = new DataGridLength(220),
            });
            Grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = SheetGridGlue.Header(
                    string.Format(CultureInfo.CurrentCulture, Strings.SystemEntityTypeFormat, system), true, Strings.CalculatedTip),
                CellTemplate = CellTemplate(i, "MappingTypeCell"),
                IsReadOnly = true,
                Width = new DataGridLength(230),
            });
        }
    }

    /// <summary>A cell showing system <paramref name="systemIndex"/>'s cell view model through a shared template.</summary>
    private DataTemplate CellTemplate(int systemIndex, string templateKey)
    {
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.ContentProperty, new Binding($"Cells[{systemIndex}]"));
        presenter.SetValue(ContentPresenter.ContentTemplateProperty, FindResource(templateKey));
        return new DataTemplate { VisualTree = presenter };
    }

    private void OnAddingNewItem(object? sender, AddingNewItemEventArgs e) => e.NewItem = Sheet?.CreatePendingRow();

    private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e) =>
        e.Cancel = e.Row.Item == CollectionView.NewItemPlaceholder
            ? e.Column.DisplayIndex != SisoMappingSheetViewModel.CodeColumn
            : !SisoMappingSheetViewModel.CanEdit(e.Row.Item, e.Column.DisplayIndex);
}
