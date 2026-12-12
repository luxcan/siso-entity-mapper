using System.Windows.Controls;
using System.Windows.Threading;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>The SISO Entity List sheet. Code-behind is view glue only: per-cell editability, Esc on a new row, Delete key.</summary>
public partial class SisoListSheetView : UserControl
{
    public SisoListSheetView()
    {
        InitializeComponent();
        var glue = new SheetGridGlue(this, Grid);
        glue.RowEditEnded += () => Sheet?.OnRowEditEnded();
        glue.DeletePressed += (wholeRows, _) => Sheet?.DeleteEntries(wholeRows.OfType<SisoEntryRowViewModel>().ToList());

        // Esc in a new row's code cell removes the whole row at once (the grid alone would need a second Esc).
        Grid.CellEditEnding += (_, e) =>
        {
            if (e.EditAction == DataGridEditAction.Cancel && e.Row.Item is SisoEntryRowViewModel { IsPending: true })
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Grid.CancelEdit(DataGridEditingUnit.Row));
            }
        };
    }

    private SisoListSheetViewModel? Sheet => DataContext as SisoListSheetViewModel;

    // A new row's code, custom names, and Kind … Extra of unused custom entries; everything else is read-only.
    private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e) =>
        e.Cancel = !SisoListSheetViewModel.CanEdit(e.Row.Item, e.Column.DisplayIndex);
}
