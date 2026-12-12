using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SisoEntityMapper.App.Views;

namespace SisoEntityMapper.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    // Ctrl+F: the search box of the current sheet's toolbar, when it has one.
    private void OnFind(object sender, ExecutedRoutedEventArgs e) => FindSearchBox(this)?.FocusInput();

    private static SearchBox? FindSearchBox(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is SearchBox { IsVisible: true } box)
            {
                return box;
            }

            if (FindSearchBox(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
