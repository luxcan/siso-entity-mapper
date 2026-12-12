using System.IO;
using System.Windows;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Infrastructure.Settings;

namespace SisoEntityMapper.App;

/// <summary>Composition root: builds the shell view model, shows the window, then opens the last workbook.</summary>
public partial class App : Application
{
    private async void OnStartup(object sender, StartupEventArgs e)
    {
        var shell = new MainViewModel(
            new DialogService(),
            new AppSettingsStore(AppSettingsStore.DefaultFilePath),
            Path.Combine(AppContext.BaseDirectory, "Data", "SISO-REF-010.xml"),
            AppContext.BaseDirectory);
        Exit += (_, _) => shell.Dispose();
        ThemeResources.Apply(shell.IsDarkTheme);
        shell.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.IsDarkTheme))
            {
                ThemeResources.Apply(shell.IsDarkTheme);
            }
        };
        var window = new MainWindow { DataContext = shell };
        MainWindow = window;
        window.Show();
        await shell.StartAsync();
    }
}
