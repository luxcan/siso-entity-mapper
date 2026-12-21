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
    public void RefusedCode_StaysInItsCellWithTheReason_AndAFixedOneChangesTheCode() => app.Run(() =>
    {
        (Window window, DataGrid grid, SampleWorkbook sample) = Show();
        TextBox editor = Edit(grid, Decoy, SisoListSheetViewModel.CodeColumn);

        editor.Text = "1:300";
        Assert.False(grid.CommitEdit(DataGridEditingUnit.Cell, exitEditingMode: true));
        WpfApp.Pump();

        Assert.True(Validation.GetHasError(editor));
        Assert.Equal("Domain must be 0–255.", ((CellProblem)Validation.GetErrors(editor)[0].ErrorContent).Reason);
        Assert.Equal("1:300", editor.Text);
        Assert.NotNull(sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse(Decoy)));

        editor.Text = "1:9:222:28:1:0:200";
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

        Assert.Equal("A SISO name is required.", ((CellProblem)Validation.GetErrors(editor)[0].ErrorContent).Reason);
        Assert.Equal("SAM Launcher (Decoy)", sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse(Decoy))!.Name);
        window.Close();
    });

    [Fact]
    public void RightClickAdd_OpensANewRowBelow_RefusesAListedCodeInItsCell_AndSavesANewOne() => app.Run(() =>
    {
        (Window window, DataGrid grid, SampleWorkbook sample) = Show(SourceFilter.All);
        var sheet = (SisoListSheetViewModel)grid.DataContext;
        SisoEntryRowViewModel near = sheet.Rows.Single(r => r.Code == "1:2:222:1:3:0:0");

        near.AddCustomEntityCommand.Execute(null);
        WpfApp.Pump();

        SisoEntryRowViewModel added = sheet.Rows[sheet.Rows.IndexOf(near) + 1];
        Assert.True(added.IsPending);
        TextBox editor = Assert.IsType<TextBox>(grid.Columns[SisoListSheetViewModel.CodeColumn].GetCellContent(added));

        editor.Text = "1.2.222.1.3";
        Assert.False(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump();
        var shown = (CellProblem)Validation.GetErrors(editor)[0].ErrorContent;
        Assert.Equal(("Entity Type Already Exists", "1:2:222:1:3:0:0 is already in the SISO Entity List:"), (shown.Title, shown.Reason));
        Assert.Equal("1.2.222.1.3", editor.Text);

        editor.Text = "9:9";
        Assert.True(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump();

        Assert.Equal("New Custom Entity", sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("9:9:0:0:0:0:0"))!.Name);
        Assert.DoesNotContain(sheet.Rows, r => r.IsPending);
        window.Close();
    });

    private static (Window Window, DataGrid Grid, SampleWorkbook Sample) Show(SourceFilter source = SourceFilter.Custom)
    {
        var sample = new SampleWorkbook();
        // Ungrouped: these test editing cells, in code order.
        var sheet = new SisoListSheetViewModel(new FakeSheetHost(sample.Workbook)) { IsGrouped = false };
        sheet.SetSourceCommand.Execute(source);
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
