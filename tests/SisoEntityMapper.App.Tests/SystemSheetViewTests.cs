using System.Windows;
using System.Windows.Controls;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.App.Views;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

/// <summary>A system sheet in a real grid: a refused value stays in its cell with the reason beside it, as typed.</summary>
[Collection(WpfTestGroup.Name)]
public class SystemSheetViewTests(WpfApp app)
{
    [Fact]
    public void RefusedEntityType_StaysInItsCellWithTheReason_AndAFixedOneIsApplied() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var sheet = new SystemSheetViewModel(new FakeSheetHost(sample.Workbook), sample.System("System B"));
        var view = new SystemSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1400, Height = 400, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        var grid = (DataGrid)view.FindName("Grid");
        object row = sheet.Rows.Single(r => r.Name == "Fighter_Gen4_A");
        NativeEntity entity = sample.Entity("System B", "Fighter_Gen4_A");
        string before = entity.EntityType.Value;

        grid.CurrentCell = new DataGridCellInfo(row, grid.Columns[1]);
        Assert.True(grid.BeginEdit());
        WpfApp.Pump();
        TextBox editor = Assert.IsType<TextBox>(grid.Columns[1].GetCellContent(row));

        editor.Text = "1::3";
        Assert.False(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump();

        Assert.Equal("Part 2 is empty. Type a number, or 0.", ((CellProblem)Validation.GetErrors(editor)[0].ErrorContent).Reason);
        Assert.Equal("1::3", editor.Text);
        Assert.Equal(before, entity.EntityType.Value);

        editor.Text = "20:110:007";
        Assert.True(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump();

        Assert.Equal("20:110:007:0:0:0:0", entity.EntityType.Value); // missing parts saved as 0
        window.Close();
    });
}
