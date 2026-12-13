using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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

    [Fact]
    public void Copy_PutsTheSelectedCellsOnTheClipboard_AsTabSeparatedText() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var sheet = new SystemSheetViewModel(new FakeSheetHost(sample.Workbook), sample.System("System B"));
        var view = new SystemSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1400, Height = 400, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        var grid = (DataGrid)view.FindName("Grid");
        object first = sheet.Rows.Single(r => r.Name == "Fighter_Gen4_A");
        object second = sheet.Rows.Single(r => r.Name == "Fighter_Gen4_A_Late");
        grid.CurrentCell = new DataGridCellInfo(first, grid.Columns[0]);
        foreach (object row in new[] { first, second })
        {
            grid.SelectedCells.Add(new DataGridCellInfo(row, grid.Columns[0]));
            grid.SelectedCells.Add(new DataGridCellInfo(row, grid.Columns[1]));
        }

        grid.Focus();
        WpfApp.Pump();
        Clipboard.Clear();

        ApplicationCommands.Copy.Execute(null, grid);
        WpfApp.Pump();

        string tab = "\t", line = "\r\n";
        Assert.Equal(
            "Fighter_Gen4_A" + tab + "20:110:007:003:000:000:000" + line + "Fighter_Gen4_A_Late" + tab + "20:110:007:003:001:000:000" + line,
            Clipboard.GetText());
        string page = Clipboard.GetData(DataFormats.Html) switch
        {
            MemoryStream stream => System.Text.Encoding.UTF8.GetString(stream.ToArray()),
            object other => other.ToString() ?? string.Empty,
            null => string.Empty,
        };
        Assert.Contains(">Fighter_Gen4_A</td>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("\r\n\r\n", page, StringComparison.Ordinal); // the grid's own copy doubled every line break
        window.Close();
    });

    [Fact]
    public void Copy_ListsTheRowsTopToBottom_HoweverTheyWereSelected() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var sheet = new SystemSheetViewModel(new FakeSheetHost(sample.Workbook), sample.System("System B"));
        var view = new SystemSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1400, Height = 400, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        var grid = (DataGrid)view.FindName("Grid");
        List<EntityRowViewModel> shown = sheet.RowsView.OfType<EntityRowViewModel>().ToList(); // not the add-row
        grid.CurrentCell = new DataGridCellInfo(shown[4], grid.Columns[0]);
        int[] selectedOrder = [4, 1, 6]; // not next to each other, and not in sheet order
        foreach (int index in selectedOrder)
        {
            grid.SelectedCells.Add(new DataGridCellInfo(shown[index], grid.Columns[0]));
        }

        grid.Focus();
        WpfApp.Pump();
        Clipboard.Clear();

        ApplicationCommands.Copy.Execute(null, grid);
        WpfApp.Pump();

        Assert.Equal(string.Concat(selectedOrder.Order().Select(i => shown[i].Name + "\r\n")), Clipboard.GetText());
        window.Close();
    });

    [Fact]
    public void Copy_OnSisoMapping_IncludesTheEntitiesOfEachSystem() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var sheet = new SisoMappingSheetViewModel(new FakeSheetHost(sample.Workbook));
        var view = new SisoMappingSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1600, Height = 400, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        var grid = (DataGrid)view.FindName("Grid");
        object fighter = sheet.Rows.Single(r => r.CodeText == "1:2:222:1:3:0:0");
        grid.CurrentCell = new DataGridCellInfo(fighter, grid.Columns[0]);
        grid.SelectedCells.Add(new DataGridCellInfo(fighter, grid.Columns[0]));
        grid.SelectedCells.Add(new DataGridCellInfo(fighter, grid.Columns[SisoMappingSheetViewModel.FirstSystemColumn + 1]));
        grid.Focus();
        WpfApp.Pump();
        Clipboard.Clear();

        ApplicationCommands.Copy.Execute(null, grid);
        WpfApp.Pump();

        // The columns between the two cells come out empty, as a rectangle (as Excel copies).
        Assert.Equal("1:2:222:1:3:0:0" + "\t\t\t\t\t\tFighter_Gen4_A, Fighter_Gen4_A_Late\r\n", Clipboard.GetText());
        window.Close();
    });
}
