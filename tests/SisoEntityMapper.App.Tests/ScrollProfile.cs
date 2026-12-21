using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Infrastructure.Settings;
using Xunit.Abstractions;

namespace SisoEntityMapper.App.Tests;

// Profiling harness (skipped in normal runs): scrolls each tab of a COPY of the user's workbook page by page and times the layout
// (building/recycling and measuring the rows) per page, in several grid settings.
[Collection(WpfTestGroup.Name)]
public class ScrollProfile(WpfApp app, ITestOutputHelper output)
{
    /// <summary>The workbook to profile (a copy is opened, never the file itself): set SISO_PROFILE_DB.</summary>
    private static string Source => Environment.GetEnvironmentVariable("SISO_PROFILE_DB") ?? string.Empty;

    [Fact(Skip = "Profiling harness: remove Skip, set SISO_PROFILE_DB to a workbook, run in Release; results in %TEMP%.")]
    public void Profile() => app.Run(() =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "siso-scroll-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string copy = Path.Combine(folder, "Profile.db");
        File.Copy(Source, copy);
        var log = new List<string>();
        var settings = new AppSettingsStore(Path.Combine(folder, "settings.json"));
        using var shell = new MainViewModel(new FakeDialogService(), settings, BundledSisoList.Embedded(), folder);
        var window = new MainWindow { DataContext = shell, Left = -10000, Top = -10000, Width = 1400, Height = 850, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        Task open = shell.OpenPathAsync(copy);
        while (!open.IsCompleted)
        {
            WpfApp.Pump();
        }

        WpfApp.Pump();
        List<SheetTabViewModel> tabs = [.. shell.SystemTabs, .. shell.ReferenceTabs];
        foreach (SheetTabViewModel tab in tabs)
        {
            foreach ((string label, bool columnVirtualization, bool grouped) in new[] { ("as shipped", false, true), ("col virt on", true, true), ("ungrouped", false, false), ("ungrouped+col virt", true, false) })
            {
                shell.ActivateTab(tab);
                WpfApp.Pump();
                SetGrouped(shell.ActiveSheet!, grouped);
                WpfApp.Pump();
                DataGrid grid = Descendants<DataGrid>(window).First(g => g.IsVisible);
                grid.EnableColumnVirtualization = columnVirtualization;
                WpfApp.Pump();
                ScrollViewer viewer = Descendants<ScrollViewer>(grid).First();
                viewer.ScrollToTop();
                window.UpdateLayout();
                var times = new List<double>();
                int pages = 0;
                while (pages < 40 && viewer.VerticalOffset + viewer.ViewportHeight < viewer.ExtentHeight - 0.5)
                {
                    var watch = Stopwatch.StartNew();
                    viewer.PageDown();
                    window.UpdateLayout();
                    times.Add(watch.Elapsed.TotalMilliseconds);
                    pages++;
                }

                // A rendering pass too (the composition the user sees): pump at Render priority after each step.
                var withRender = new List<double>();
                viewer.ScrollToTop();
                WpfApp.Pump();
                for (int i = 0; i < Math.Min(pages, 15); i++)
                {
                    var watch = Stopwatch.StartNew();
                    viewer.PageDown();
                    WpfApp.Pump();
                    withRender.Add(watch.Elapsed.TotalMilliseconds);
                }

                int rows = Descendants<DataGridRow>(grid).Count();
                int cells = Descendants<DataGridCell>(grid).Count();
                int visuals = Descendants<DependencyObject>(grid).Count();
                log.Add($"{tab.Title,-18} {label,-20} pages {pages,3}  layout avg {Avg(times),6:F1} max {Max(times),6:F1} ms | +render avg {Avg(withRender),6:F1} max {Max(withRender),6:F1} ms | rows {rows,3} cells {cells,4} visuals {visuals,6}");
            }
        }

        window.Close();
        output.WriteLine(string.Join(Environment.NewLine, log));
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "siso-scroll.txt"), log);
        try { Directory.Delete(folder, true); } catch (IOException) { }
    });

    private static double Avg(List<double> values) => values.Count == 0 ? 0 : values.Skip(1).DefaultIfEmpty(values[0]).Average();

    private static double Max(List<double> values) => values.Count == 0 ? 0 : values.Max();

    private static void SetGrouped(SheetViewModel sheet, bool grouped)
    {
        switch (sheet)
        {
            case SystemSheetViewModel s: s.IsGrouped = grouped; break;
            case SisoListSheetViewModel s: s.IsGrouped = grouped; break;
            case SisoMappingSheetViewModel s: s.IsGrouped = grouped; break;
        }
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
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
}
