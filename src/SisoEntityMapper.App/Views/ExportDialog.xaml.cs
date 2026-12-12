using System.Windows;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>The Export dialog of a system sheet (see <see cref="ExportDialogViewModel"/>).</summary>
public partial class ExportDialog : Window
{
    public ExportDialog(ExportDialogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
