using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.App.Views;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// Loads every window's XAML, and lays out every sheet view with the sample workbook, without showing them.
/// Catches XAML that compiles but fails at runtime (e.g. a style setting a non-dependency property).
/// </summary>
[Collection(WpfTestGroup.Name)]
public class ViewSmokeTests(WpfApp app)
{
    [Fact]
    public void EveryWindowAndSheet_LoadsItsXaml() => app.Run(() =>
    {
        const string path = @"C:\Exercises\Exercise.db";
        var exportSample = new SampleWorkbook();
        Window[] windows =
        [
            new MainWindow(),
            new PasswordDialog(new PasswordPrompt("Enter Password", path, string.Empty, "Open", IsDanger: false, AllowOpenAnother: true), _ => Task.FromResult<string?>(null)),
            new PasswordDialog(new PasswordPrompt("Remove the Password?", path, "Message", "Remove Password", IsDanger: true, AllowOpenAnother: false), _ => Task.FromResult<string?>(null)),
            new NewPasswordDialog(new NewPasswordPrompt("New Workbook", path, AskCurrentPassword: false, OfferNoPassword: true, "Create Workbook"), (_, _) => Task.FromResult<string?>(null)),
            new NewPasswordDialog(new NewPasswordPrompt("Change Password", path, AskCurrentPassword: true, OfferNoPassword: false, "Change Password"), (_, _) => Task.FromResult<string?>(null)),
            new TextPromptDialog("New System", "System Name", "Hint", string.Empty, "Add System", _ => null),
            new MessageDialog("Title", "Message", confirmText: null, isDanger: false),
            new MessageDialog("Delete?", "Message", "Delete System", isDanger: true),
            new ExportDialog(new ExportDialogViewModel(exportSample.Workbook, exportSample.System("System B"))),
            new AboutDialog(),
            new NoticesDialog("Notices"),
        ];
        foreach (Window window in windows)
        {
            window.Close();
        }

        var sample = new SampleWorkbook();
        var host = new FakeSheetHost(sample.Workbook);
        (UserControl View, SheetViewModel Sheet)[] sheets =
        [
            (new SystemSheetView(), new SystemSheetViewModel(host, sample.System("System B")) { IsColumnsPanelOpen = true }),
            (new SisoListSheetView(), new SisoListSheetViewModel(host)),
            (new SisoMappingSheetView(), new SisoMappingSheetViewModel(host)),
        ];
        foreach ((UserControl view, SheetViewModel sheet) in sheets)
        {
            view.DataContext = sheet;
            view.Measure(new Size(1400, 900));
            view.Arrange(new Rect(0, 0, 1400, 900));
            view.UpdateLayout();
        }
    });

    [Fact]
    public void AboutDialog_ShowsTheLargestIconFrame() => app.Run(() =>
    {
        var dialog = new AboutDialog();

        Assert.Equal(256, Assert.IsAssignableFrom<BitmapSource>(dialog.AppIcon.Source).PixelWidth);

        dialog.Close();
    });

    [Fact]
    public void Themes_SwapEveryColour_AndBack() => app.Run(() =>
    {
        var text = new TextBlock();
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var window = new Window { Content = text, Width = 200, Height = 100, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            ThemeResources.Apply(isDark: true);
            Assert.Equal("#FFE8E8E8", text.Foreground.ToString(CultureInfo.InvariantCulture));
            Assert.Equal("#FF252526", ((SolidColorBrush)Application.Current.FindResource(SystemColors.WindowBrushKey)).Color.ToString(CultureInfo.InvariantCulture));

            ThemeResources.Apply(isDark: false);
            Assert.Equal("#FF1B1B1B", text.Foreground.ToString(CultureInfo.InvariantCulture));
        }
        finally
        {
            ThemeResources.Apply(isDark: false);
            window.Close();
        }
    });

    [Fact]
    public void BothThemes_DefineTheSameColours() => app.Run(() =>
    {
        static HashSet<string> Keys(string name) =>
            new ResourceDictionary { Source = new Uri($"pack://application:,,,/SisoEntityMapper;component/Themes/{name}.xaml") }
                .Keys.OfType<string>().ToHashSet();

        Assert.Equal(Keys("Light").Order(), Keys("Dark").Order());
    });

    [Fact]
    public void Menus_ShowTheirItems() => app.Run(() =>
    {
        // A menu's templates load only when it opens: a missing resource there crashes the app on the first click.
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Header = "Import CSV", InputGestureText = "Ctrl+I" });
        menu.Items.Add(new Separator());
        menu.Items.Add(new MenuItem { Header = "Details", IsChecked = true });
        var bar = new Menu();
        var file = new MenuItem { Header = "_File" };
        file.Items.Add(new MenuItem { Header = "Open" });
        bar.Items.Add(file);
        var window = new Window { Content = bar, ContextMenu = menu, Width = 400, Height = 300, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();

        menu.PlacementTarget = window;
        menu.IsOpen = true;
        WpfApp.Pump();

        Assert.True(menu.IsOpen);
        Assert.True(((MenuItem)menu.Items[0]).IsLoaded);

        // A menu bar's drop-down only opens in an active window; build its templates directly (the drop-down card too).
        Assert.NotNull(((ControlTemplate)Application.Current.FindResource("MenuItemTemplate")).LoadContent());
        Assert.NotNull(((ControlTemplate)Application.Current.FindResource("MenuHeaderTemplate")).LoadContent());

        menu.IsOpen = false;
        window.Close();
    });
}
