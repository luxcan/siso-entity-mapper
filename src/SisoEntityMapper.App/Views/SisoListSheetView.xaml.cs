using System.Windows.Controls;
using System.Windows.Data;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>The SISO Entity List sheet. Code-behind is view glue only: per-cell editability, add rows, Delete key.</summary>
public partial class SisoListSheetView : UserControl
{
    public SisoListSheetView()
    {
        InitializeComponent();
        var glue = new SheetGridGlue(this, Grid);
        glue.RowEditEnded += () => Sheet?.OnRowEditEnded();
        glue.DeletePressed += (wholeRows, _) => Sheet?.DeleteEntries(wholeRows.OfType<SisoEntryRowViewModel>().ToList());
    }

    private SisoListSheetViewModel? Sheet => DataContext as SisoListSheetViewModel;

    private void OnAddingNewItem(object? sender, AddingNewItemEventArgs e) => e.NewItem = Sheet?.CreatePendingRow();

    // The add row only takes a code; other rows follow the sheet's rules (custom, and unused for the code).
    private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e) =>
        e.Cancel = e.Row.Item == CollectionView.NewItemPlaceholder
            ? e.Column.DisplayIndex != SisoListSheetViewModel.CodeColumn
            : !SisoListSheetViewModel.CanEdit(e.Row.Item, e.Column.DisplayIndex);
}
