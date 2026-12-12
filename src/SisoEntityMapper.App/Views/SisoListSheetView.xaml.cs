using System.Windows.Controls;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>The SISO Entity List sheet. Code-behind is view glue only: per-cell editability, Delete key.</summary>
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

    // Custom names, and Kind … Extra of unused custom entries; everything else is read-only.
    private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e) =>
        e.Cancel = !SisoListSheetViewModel.CanEdit(e.Row.Item, e.Column.DisplayIndex);
}
