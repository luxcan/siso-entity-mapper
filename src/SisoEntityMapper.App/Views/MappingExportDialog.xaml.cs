using System.Windows;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>The Export Mapping dialog (see <see cref="MappingExportDialogViewModel"/>).</summary>
public partial class MappingExportDialog : Window
{
    public MappingExportDialog(MappingExportDialogViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
