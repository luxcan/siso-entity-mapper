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
    public void ADraggedColumn_StaysWhereItWasDropped_ChecksItsOwnText_AndIsThereWhenOpenedAgain() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var host = new FakeSheetHost(sample.Workbook);
        var sheet = new SystemSheetViewModel(host, sample.System("System B"));
        var view = new SystemSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1700, Height = 700, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        var grid = (DataGrid)view.FindName("Grid");
        Assert.True(grid.CanUserReorderColumns);
        DataGridColumn rcs = grid.Columns[2];
        rcs.Width = 77;

        // What the grid does when a header is dropped: it moves the column, then says so.
        rcs.DisplayIndex = grid.Columns.Count - 1;
        typeof(DataGrid).GetMethod("OnColumnReordered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(grid, [new DataGridColumnEventArgs(rcs)]);
        WpfApp.Pump();

        Assert.Equal("RCS (dBsm)", sheet.ColumnName(8));
        Assert.Equal(1, host.Commits);
        Assert.Equal((8, 77d), (rcs.DisplayIndex, rcs.ActualWidth)); // the column itself moved: its width stays
        EntityRowViewModel row = sheet.Rows.Single(r => r.Name == "Fighter_Gen4_A");
        Assert.Equal("5", sheet.CellText(row, rcs.DisplayIndex));

        grid.CurrentCell = new DataGridCellInfo(row, rcs);
        Assert.True(grid.BeginEdit());
        WpfApp.Pump();
        TextBox editor = Assert.IsType<TextBox>(rcs.GetCellContent(row));
        editor.Text = "big";
        Assert.False(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump();
        Assert.Equal("RCS must be a number.", ((CellProblem)Validation.GetErrors(editor)[0].ErrorContent).Reason);
        editor.Text = "7";
        Assert.True(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
        WpfApp.Pump();
        Assert.Equal("7", row[sample.Rcs.Id]);

        view.DataContext = new SystemSheetViewModel(host, sample.System("System B"));
        WpfApp.Pump();
        Assert.Equal("RCS (dBsm)", ((SheetColumnHeader)grid.Columns.Single(c => c.DisplayIndex == 8).Header).Caption);
        view.DataContext = new SystemSheetViewModel(host, sample.System("System A"));
        WpfApp.Pump();
        Assert.Equal("Check", ((SheetColumnHeader)grid.Columns.Single(c => c.DisplayIndex == 8).Header).Caption); // only System B's moved
        window.Close();
    });

    [Fact]
    public void ADivider_CollapsesAndExpandsItsGroup_AndRemembersIt() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var host = new FakeSheetHost(sample.Workbook);
        var sheet = new SystemSheetViewModel(host, sample.System("System B"));
        var view = new SystemSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1400, Height = 700, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        var grid = (DataGrid)view.FindName("Grid");
        object fighter = sheet.Rows.Single(r => r.Name == "Fighter_Gen4_A");
        string key = Workbook.GroupStateKey(Core.Sheets.SheetKind.System, sample.System("System B").Id);
        GroupHeaderButton Divider(string name) => Descendants<GroupHeaderButton>(grid).Single(b => b.GroupName == name);

        Assert.Equal(
            ["Kind 1", "Domain 1:2", "Category 1:2:*:1", "Category 1:2:*:20", "Category 1:2:*:21", "No SISO type in the list"],
            Descendants<GroupHeaderButton>(grid).Where(b => b.IsVisible).Select(b => b.GroupName));
        Assert.True(((FrameworkElement)grid.ItemContainerGenerator.ContainerFromItem(fighter)).IsVisible);

        ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(Divider("Category 1:2:*:1"))).Toggle();
        WpfApp.Pump();

        Assert.Equal(["Category 1:2:*:1"], sheet.GroupState!.Toggled);
        Assert.Equal(["Category 1:2:*:1"], sample.Workbook.GroupStates[key]); // kept with the workbook
        Assert.Equal(1, host.GroupStateCommits); // and saved
        Assert.False(grid.ItemContainerGenerator.ContainerFromItem(fighter) is FrameworkElement { IsVisible: true });

        // Regrouping (here: off and on) keeps the group collapsed.
        sheet.IsGrouped = false;
        sheet.IsGrouped = true;
        WpfApp.Pump();
        Assert.False(Divider("Category 1:2:*:1").IsChecked);

        ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(Divider("Category 1:2:*:1"))).Toggle();
        WpfApp.Pump();
        Assert.Empty(sheet.GroupState!.Toggled);
        Assert.False(sample.Workbook.GroupStates.ContainsKey(key));
        Assert.True(((FrameworkElement)grid.ItemContainerGenerator.ContainerFromItem(fighter)).IsVisible);

        // A sheet opened again (the workbook reopened) starts as it was left.
        sample.Workbook.SetGroupState(key, ["Domain 1:2"]);
        var reopened = new SystemSheetViewModel(host, sample.System("System B"));
        Assert.False(reopened.GroupState!.IsExpanded("Domain 1:2"));
        Assert.True(reopened.GroupState.IsExpanded("Kind 1"));
        window.Close();
    });

    [Fact]
    public void SisoEntityListAndMapping_ShowTheirDividers_AllOpen() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var host = new FakeSheetHost(sample.Workbook);
        var list = new SisoListSheetView { DataContext = new SisoListSheetViewModel(host) };
        var mapping = new SisoMappingSheetView { DataContext = new SisoMappingSheetViewModel(host) };
        var window = new Window
        {
            Content = new StackPanel { Children = { list, mapping } },
            Width = 1400, Height = 900, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false,
        };
        window.Show();
        WpfApp.Pump();

        // The list opens with every group open, as the other tabs do.
        List<GroupHeaderButton> listDividers = Descendants<GroupHeaderButton>(list).Where(b => b.IsVisible).ToList();
        Assert.Contains(listDividers, b => b.GroupName.StartsWith("Category ", StringComparison.Ordinal));
        Assert.All(listDividers, b => Assert.True(b.IsChecked));

        // An open group's rows are shown from the start, never hidden first: rows hidden and then shown make the grid lay
        // out the whole group unvirtualized (half a minute for the SISO Entity List's 27,000 rows).
        Assert.All(
            Descendants<GroupItem>(list).Select(g => (ItemsPresenter)g.Template.FindName("ItemsPresenter", g)),
            presenter => Assert.Equal(BaseValueSource.Default, DependencyPropertyHelper.GetValueSource(presenter, UIElement.VisibilityProperty).BaseValueSource));

        // Closed all the way up, it shows its Kinds alone, and still its column headers.
        var listSheet = (SisoListSheetViewModel)list.DataContext;
        foreach (GroupHeaderButton kind in listDividers.Where(b => b.GroupName.StartsWith("Kind ", StringComparison.Ordinal)).ToList())
        {
            listSheet.GroupState!.Set(kind.GroupName, expanded: false);
        }

        WpfApp.Pump();
        Assert.All(Descendants<GroupHeaderButton>(list).Where(b => b.IsVisible), b => Assert.StartsWith("Kind ", b.GroupName, StringComparison.Ordinal));
        Assert.Contains(Descendants<System.Windows.Controls.Primitives.DataGridColumnHeader>(list), h => h.Column is not null && h.IsVisible && h.ActualWidth > 0);

        // SISO Mapping opens with every group open.
        List<GroupHeaderButton> mappingDividers = Descendants<GroupHeaderButton>(mapping).Where(b => b.IsVisible).ToList();
        Assert.Contains(mappingDividers, b => b.GroupName.StartsWith("Category ", StringComparison.Ordinal));
        Assert.All(mappingDividers, b => Assert.True(b.IsChecked));
        window.Close();
    });

    [Fact]
    public void AGroupOfTwentyThousandRows_OpensQuickly_AndBuildsOnlyTheRowsOnScreen() => app.Run(() =>
    {
        // As big as the SISO Entity List's Platform: 20,000 types over 5 Domains and 200 Categories, every group open.
        var workbook = new Workbook();
        for (int i = 0; i < 20_000; i++)
        {
            workbook.AddCustomEntry(new SisoEntityType(1, (byte)(1 + (i / 4000)), 1, (byte)(1 + ((i / 20) % 200)), (byte)(1 + (i % 20)), 0, 0), $"Type {i}");
        }

        var sheet = new SisoListSheetViewModel(new FakeSheetHost(workbook));
        var view = new SisoListSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1280, Height = 760, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        window.Show();
        WpfApp.Pump();
        long shown = watch.ElapsedMilliseconds;
        int built = Descendants<DataGridRow>(view).Count();
        window.Close();

        Assert.True(built < 200, $"{built} rows built");
        Assert.True(shown < 8_000, $"took {shown} ms (was about 30 s when the grid laid out whole groups)");
    });

    [Fact]
    public void ALongMessage_Scrolls_AndTheButtonStaysOnScreen() => app.Run(() =>
    {
        string message = string.Join(Environment.NewLine, Enumerable.Range(2, 2000).Select(i => $"Excel row {i}: Entity Type \"abc\" is not valid. Part 1 is not a number."));
        var dialog = new MessageDialog("Import Entities", message, confirmText: null, isDanger: false) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000, ShowActivated = false };
        dialog.Show();
        WpfApp.Pump();
        var scroller = (ScrollViewer)dialog.FindName("MessageScroller");
        var ok = (Button)dialog.FindName("ConfirmButton");
        double bottom = ok.TranslatePoint(new Point(0, ok.ActualHeight), dialog).Y;

        Assert.True(scroller.ScrollableHeight > 0);
        Assert.True(dialog.ActualHeight < SystemParameters.WorkArea.Height, $"{dialog.ActualHeight} high");
        Assert.True(bottom < dialog.ActualHeight, $"button ends at {bottom} of {dialog.ActualHeight}");
        dialog.Close();
    });

    [Fact]
    public void Suggestions_ScrollWithTheHighlight_AndStayOpen() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        for (int i = 1; i <= 30; i++)
        {
            sample.Workbook.AddCustomEntry(SisoEntityType.Parse($"1:1:77:1:{i}:0:0"), $"Type {i}");
        }

        var sheet = new SystemSheetViewModel(new FakeSheetHost(sample.Workbook), sample.System("System B"));
        var view = new SystemSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1400, Height = 400, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        var grid = (DataGrid)view.FindName("Grid");
        object row = sheet.Rows.Single(r => r.Name == "Fighter_Gen4_A");
        DataGridColumn column = grid.Columns.Single(c => c is SisoTypeColumn);
        grid.ScrollIntoView(row, column);
        WpfApp.Pump();
        grid.CurrentCell = new DataGridCellInfo(row, column);
        Assert.True(grid.BeginEdit());
        WpfApp.Pump();
        SisoTypeEditor editor = Descendants<SisoTypeEditor>(grid).Single();
        var input = (TextBox)editor.FindName("Input");
        var popup = (System.Windows.Controls.Primitives.Popup)editor.FindName("Suggestions");
        var scroller = (ScrollViewer)editor.FindName("SuggestionScroller");

        input.Text = "1:1:77:";
        WpfApp.Pump();
        var suggestions = (SisoAutocompleteViewModel)popup.DataContext;
        Assert.Equal((true, 25, 0d), (popup.IsOpen, suggestions.Items.Count, scroller.VerticalOffset));
        Assert.True(scroller.ScrollableHeight > 0);

        for (int i = 0; i < 24; i++)
        {
            input.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(input)!, 0, Key.Down) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            WpfApp.Pump();
        }

        // The last row is in view, and the scrolling did not pass for the sheet's own, which closes the popup.
        Assert.Equal((true, 24), (popup.IsOpen, suggestions.HighlightIndex));
        Assert.Equal(scroller.ScrollableHeight, scroller.VerticalOffset, 1);

        input.Text = "1:1:77:1";
        WpfApp.Pump();
        Assert.Equal((true, 0, 0d), (popup.IsOpen, suggestions.HighlightIndex, scroller.VerticalOffset));
        window.Close();
    });

    [Fact]
    public void ImportingThousandsOfRows_IntoAGroupedSheetOnScreen_GroupsThemOnce_AndQuickly() => app.Run(() =>
    {
        var workbook = new Workbook();
        SimulationSystem system = workbook.AddSystem("System E");
        var host = new FakeSheetHost(workbook);
        var sheet = new SystemSheetViewModel(host, system);
        var view = new SystemSheetView { DataContext = sheet };
        var window = new Window { Content = view, Width = 1280, Height = 760, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        string file = Path.Combine(Path.GetTempPath(), $"siso-many-{Guid.NewGuid():N}.csv");
        File.WriteAllLines(file, ["Entity Name,Entity Type,SISO Entity Type", .. Enumerable.Range(0, 8000).Select(i => $"Unit {i:D5},,")]);
        host.FakeDialogs.FilesToOpen.Enqueue(file);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            sheet.ImportCommand.Execute(null);
            WpfApp.Pump();
        }
        finally
        {
            File.Delete(file);
            window.Close();
        }

        // Added one by one to the grouped view, each row went into its group past the rows before it, and the grid
        // handled each: seconds, growing with the square of the rows.
        Assert.True(watch.ElapsedMilliseconds < 2_500, $"took {watch.ElapsedMilliseconds} ms");
        Assert.Equal(8000, sheet.Rows.Count);
        Assert.Equal("Unit 00000", sheet.RowsView.OfType<EntityRowViewModel>().First().Name); // in name order, in its group
    });

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                yield return match;
            }

            foreach (T inner in Descendants<T>(child))
            {
                yield return inner;
            }
        }
    }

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
