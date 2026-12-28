using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.App.Views;

namespace SisoEntityMapper.App;

public partial class MainWindow : Window
{
    /// <summary>Width of the details pane.</summary>
    public const double DetailsWidth = 380;

    /// <summary>Below this window width only one side pane (Details or Problems) stays open, so the sheet keeps its room.</summary>
    private const double OnePaneBelowWidth = 1200;

    private readonly SlidingPane _details;
    private MainViewModel? _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _details = new SlidingPane(DetailsHost, DetailsPane, DetailsWidth);
        _ = new TabDrag(SystemTabStrip, (tab, target) => _viewModel?.MoveSystem(tab, target));
        DataContextChanged += OnDataContextChanged;
        // A cell still being edited is saved, not dropped; one that refused its value keeps the window open, showing why.
        Closing += (_, e) => e.Cancel = _viewModel?.EndActiveEdit() == false;
    }

    // A toolbar button with a menu (e.g. CSV): a click opens its menu under it, with the sheet's commands.
    private void OnMenuButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { ContextMenu: { } menu } button)
        {
            menu.DataContext = button.DataContext;
            menu.PlacementTarget = button;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Custom;
            menu.CustomPopupPlacementCallback = PopupPlacement.BelowLeft;
            menu.IsOpen = true;
        }
    }

    // Help › About: the version and where new versions are published; it needs no workbook.
    private void OnAbout(object sender, RoutedEventArgs e) => new AboutDialog { Owner = this }.ShowDialog();

    // Ctrl+F: the search box of the current sheet's toolbar, when it has one.
    private void OnFind(object sender, ExecutedRoutedEventArgs e) => FindSearchBox(this)?.FocusInput();

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = e.NewValue as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _details.Show(_viewModel.IsDetailsOpen, animate: false);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.IsDetailsOpen):
                if (_viewModel!.IsDetailsOpen && ActualWidth < OnePaneBelowWidth)
                {
                    _viewModel.IsProblemsOpen = false;
                }

                _details.Show(_viewModel.IsDetailsOpen);
                break;
            case nameof(MainViewModel.IsProblemsOpen) when _viewModel!.IsProblemsOpen && ActualWidth < OnePaneBelowWidth:
                _viewModel.IsDetailsOpen = false;
                break;
        }
    }

    // F6: into the details pane and back to the sheet (like moving between panes in Office).
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.F6 || Keyboard.Modifiers != ModifierKeys.None || _viewModel is not { IsDetailsOpen: true })
        {
            return;
        }

        if (DetailsPane.IsKeyboardFocusWithin)
        {
            FindChild<DataGrid>(SheetHost)?.Focus();
        }
        else
        {
            DetailsPane.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }

        e.Handled = true;
    }

    private static SearchBox? FindSearchBox(DependencyObject parent) => FindChild<SearchBox>(parent);

    /// <summary>The first visible element of type <typeparamref name="T"/> under <paramref name="parent"/>, depth first.</summary>
    private static T? FindChild<T>(DependencyObject parent)
        where T : UIElement
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is T { IsVisible: true } match)
            {
                return match;
            }

            if (FindChild<T>(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
