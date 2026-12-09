using System.Windows;
using System.Windows.Controls;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.App.Views;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// Loads every window's XAML, and lays out every sheet view with the sample workbook, on an STA thread, without showing them.
/// Catches XAML that compiles but fails at runtime (e.g. a style setting a non-dependency property).
/// </summary>
public class ViewSmokeTests
{
    [Fact]
    public void EveryWindowAndSheet_LoadsItsXaml()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = new App();
                app.InitializeComponent();
                const string path = @"C:\Exercises\Exercise.db";
                Window[] windows =
                [
                    new MainWindow(),
                    new PasswordDialog(new PasswordPrompt("Enter Password", path, string.Empty, "Open", IsDanger: false, AllowOpenAnother: true), _ => Task.FromResult<string?>(null)),
                    new PasswordDialog(new PasswordPrompt("Remove The Password?", path, "Message", "Remove Password", IsDanger: true, AllowOpenAnother: false), _ => Task.FromResult<string?>(null)),
                    new NewPasswordDialog(new NewPasswordPrompt("New Workbook", path, AskCurrentPassword: false, OfferNoPassword: true, "Create Workbook"), (_, _) => Task.FromResult<string?>(null)),
                    new NewPasswordDialog(new NewPasswordPrompt("Change Password", path, AskCurrentPassword: true, OfferNoPassword: false, "Change Password"), (_, _) => Task.FromResult<string?>(null)),
                    new TextPromptDialog("New System", "System Name", "Hint", string.Empty, "Add System", _ => null),
                    new MessageDialog("Title", "Message", confirmText: null, isDanger: false),
                    new MessageDialog("Delete?", "Message", "Delete System", isDanger: true),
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

                app.Shutdown();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
    }
}
