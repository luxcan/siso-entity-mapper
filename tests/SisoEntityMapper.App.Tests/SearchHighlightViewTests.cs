using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.App.Views;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

/// <summary>Each sheet in a real grid: its cells highlight what the search matched, by the rule the sheet searches with.</summary>
[Collection(WpfTestGroup.Name)]
public class SearchHighlightViewTests(WpfApp app)
{
    [Fact]
    public void SystemSheet_HighlightsNamesAndCodes_AndClearingTheSearchRemovesIt() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var sheet = new SystemSheetViewModel(new FakeSheetHost(sample.Workbook), sample.System("System B"));
        Window window = Show(new SystemSheetView { DataContext = sheet });

        sheet.SearchText = "gen4";
        WpfApp.Pump();
        Assert.Equal("Fighter_[Gen4]_A", Marked(Cell(window, "Fighter_Gen4_A")));

        sheet.SearchText = "1.2.222";
        WpfApp.Pump();
        Assert.Equal("[1:2:222]:1:3:0:0", Marked(Cell(window, "1:2:222:1:3:0:0")));

        sheet.SearchText = string.Empty;
        WpfApp.Pump();
        Assert.Equal("Fighter_Gen4_A", Marked(Cell(window, "Fighter_Gen4_A")));
        window.Close();
    });

    [Fact]
    public void SisoList_AMatchAcrossTheParentAndTheName_LightsUpEachOnesShare() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:3:0:5"), "Low Extra");
        var sheet = new SisoListSheetViewModel(new FakeSheetHost(sample.Workbook));
        Window window = Show(new SisoListSheetView { DataContext = sheet });
        SisoEntryRowViewModel extra = sheet.Rows.Single(r => r.Name == "Low Extra");

        sheet.SearchText = "type 1 › low"; // as the SISO name is copied: the whole of it, parents first
        WpfApp.Pump();

        Assert.Equal("Fighter, [Type 1]", Marked(Cell(window, extra.Parent)));
        Assert.Equal("[Low] Extra", Marked(Cell(window, "Low Extra")));

        sheet.SearchText = "1.2.222.1.3.0.5";
        WpfApp.Pump();
        Assert.Equal("[1:2:222:1:3:0:5]", Marked(Cell(window, extra.Code)));
        window.Close();
    });

    [Fact]
    public void Mapping_HighlightsCodesNamesAndTheEntitiesInEachSystem_WhoseNamesStillShow() => app.Run(() =>
    {
        var sample = new SampleWorkbook();
        var sheet = new SisoMappingSheetViewModel(new FakeSheetHost(sample.Workbook));
        Window window = Show(new SisoMappingSheetView { DataContext = sheet });

        TextBlock entity = Cell(window, "Fighter_Gen4_A");
        Assert.Equal("Fighter_Gen4_A", entity.Text); // drawn by a template, not left blank

        sheet.SearchText = "gen4";
        WpfApp.Pump();
        Assert.Equal("Fighter_[Gen4]_A", Marked(Cell(window, "Fighter_Gen4_A")));

        sheet.SearchText = "1.2.222.1.3";
        WpfApp.Pump();
        Assert.Equal("[1:2:222:1:3]:0:0", Marked(Cell(window, "1:2:222:1:3:0:0")));

        sheet.SearchText = "type 1";
        WpfApp.Pump();
        Assert.Equal("Fighter, [Type 1]", Marked(Cell(window, "Fighter, Type 1")));
        window.Close();
    });

    private static Window Show(UserControl view)
    {
        var window = new Window { Content = view, Width = 1600, Height = 500, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        WpfApp.Pump();
        return window;
    }

    /// <summary>The first TextBlock that shows the text with its search highlighting on.</summary>
    private static TextBlock Cell(DependencyObject root, string text) =>
        FindCell(root, text) ?? throw new InvalidOperationException($"No cell shows \"{text}\".");

    private static TextBlock? FindCell(DependencyObject root, string text)
    {
        if (root is TextBlock block && SearchHighlight.GetText(block) == text)
        {
            return block;
        }

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (FindCell(VisualTreeHelper.GetChild(root, i), text) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>The TextBlock's text with each highlighted run in brackets; a highlight has the theme's brush.</summary>
    private static string Marked(TextBlock block)
    {
        var brush = (Brush)Application.Current.FindResource("SearchHighlightBrush");
        return string.Concat(block.Inlines.OfType<Run>().Select(r => r.Background == brush ? "[" + r.Text + "]" : r.Text));
    }
}
