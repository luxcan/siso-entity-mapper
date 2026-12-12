using System.Windows;
using System.Windows.Controls;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.App.Views;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// The SISO Entity List in a real grid. The grid writes cell values to the row only when the whole row is committed,
/// so these check that a refused value is caught on the cell itself: the cell stays open with the text as typed.
/// </summary>
[Collection(WpfTestGroup.Name)]
public class SisoListSheetViewTests(WpfApp app)
{
    private const string Decoy = "1:1:222:28:1:0:200";

    [Fact]
    public void RefusedField_StaysInItsCellWithTheReason_AndAFixedOneChangesTheCode() => app.Run(() =>
    {
        (Window window, DataGrid grid, SampleWorkbook sample) = Show();
        TextBox editor = Edit(grid, Decoy, SisoListSheetViewModel.FirstFieldColumn + 1);

        editor.Text = "300";
        Assert.False(grid.CommitEdit(DataGridEditingUnit.Cell, exitEditingMode: true));
        WpfApp.Pump();

        Assert.True(Validation.GetHasError(editor));
        Assert.Equal("Domain must be 0–255.", Validation.GetErrors(editor)[0].ErrorContent);
        Assert.Equal("300", editor.Text);
        Assert.NotNull(sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse(Decoy)));

        editor.Text = "9";
        Assert.True(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump();

        Assert.Equal("SAM Launcher (Decoy)", sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("1:9:222:28:1:0:200"))!.Name);
        window.Close();
    });

    [Fact]
    public void BlankName_StaysInItsCellWithTheReason() => app.Run(() =>
    {
        (Window window, DataGrid grid, SampleWorkbook sample) = Show();
        TextBox editor = Edit(grid, Decoy, SisoListSheetViewModel.NameColumn);

        editor.Text = " ";
        Assert.False(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump(); // with the editor refusing its value, the grid's deferred row commit must not retry it endlessly

        Assert.Equal("A SISO Name Is Required.", Validation.GetErrors(editor)[0].ErrorContent);
        Assert.Equal("SAM Launcher (Decoy)", sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse(Decoy))!.Name);
        window.Close();
    });

    private static (Window Window, DataGrid Grid, SampleWorkbook Sample) Show()
    {
        var sample = new SampleWorkbook();
        var sheet = new SisoListSheetViewModel(new FakeSheetHost(sample.Workbook));
        sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        var view = new SisoListSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1400, Height = 400, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        return (window, (DataGrid)view.FindName("Grid"), sample);
    }

    private static TextBox Edit(DataGrid grid, string code, int column)
    {
        object row = grid.Items.Cast<SisoEntryRowViewModel>().Single(r => r.Code == code);
        grid.CurrentCell = new DataGridCellInfo(row, grid.Columns[column]);
        Assert.True(grid.BeginEdit());
        WpfApp.Pump();
        return Assert.IsType<TextBox>(grid.Columns[column].GetCellContent(row));
    }
}
