using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.App.Views;
using SisoEntityMapper.Infrastructure.Settings;
using SisoEntityMapper.Infrastructure.Storage;

namespace SisoEntityMapper.App.Tests;

/// <summary>The main window keeps the view of every sheet visited, and shows only the active one.</summary>
[Collection(WpfTestGroup.Name)]
public sealed class SheetHostTests(WpfApp app) : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SisoEntityMapperAppTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void GoingBackToTheSisoEntityList_ShowsTheSameGrid_AndHidesTheOtherSheet() => app.Run(() =>
    {
        Directory.CreateDirectory(_folder);
        var dialogs = new FakeDialogService();
        string bundled = Path.Combine(AppContext.BaseDirectory, "Fixtures", "siso-ref-010-excerpt.xml");
        using var shell = new MainViewModel(dialogs, new AppSettingsStore(Path.Combine(_folder, "settings.json")), BundledSisoList.FromFile(bundled), _folder);
        var window = new MainWindow { DataContext = shell, Left = -10000, Top = -10000, Width = 1400, Height = 850, ShowActivated = false, ShowInTaskbar = false };
        window.Show();

        // Opened rather than made with New Workbook: the fake password prompt waits on its callback, which under a
        // dispatcher would wait for itself.
        string path = Path.Combine(_folder, "Exercise.db");
        WorkbookDatabase.Create(path, password: null).Session!.Dispose();
        Task opened = shell.OpenPathAsync(path);
        while (!opened.IsCompleted)
        {
            WpfApp.Pump();
        }

        opened.GetAwaiter().GetResult();

        dialogs.Texts.Enqueue("System A");
        shell.AddSystemCommand.Execute(null);
        shell.ReferenceTabs[1].SelectCommand.Execute(null);
        WpfApp.Pump();
        DataGrid listGrid = VisibleGrid(window);

        shell.SystemTabs[0].SelectCommand.Execute(null);
        WpfApp.Pump();
        Assert.False(listGrid.IsVisible);
        Assert.IsType<SystemSheetView>(Ancestor<UserControl>(VisibleGrid(window)));

        shell.ReferenceTabs[1].SelectCommand.Execute(null);
        WpfApp.Pump();
        Assert.Same(listGrid, VisibleGrid(window));
        window.Close();
    });

    /// <summary>The one sheet grid on screen (a sheet's toolbar and panels hold no grid).</summary>
    private static DataGrid VisibleGrid(DependencyObject root) => Assert.Single(Descendants<DataGrid>(root), g => g.IsVisible);

    private static T? Ancestor<T>(DependencyObject element)
        where T : DependencyObject
    {
        for (DependencyObject? at = VisualTreeHelper.GetParent(element); at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (at is T match)
            {
                return match;
            }
        }

        return null;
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
