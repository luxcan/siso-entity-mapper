using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// The SISO Entity Type cell editor: the typed text is the value, and the popup offers codes to replace it.
/// Up/Down move the highlight; Enter or Tab take the highlighted code (the grid then commits); Esc closes the popup
/// and keeps the text (a second Esc cancels the edit); clicking a row takes it and commits.
/// </summary>
public partial class SisoTypeEditor : UserControl
{
    private SisoAutocompleteViewModel? _autocomplete;
    private bool _settingText;
    private Point _mouseAt;
    private Window? _window;
    private ScrollViewer? _gridScroller;

    public SisoTypeEditor()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public string Text => Input.Text;

    /// <summary>Starts the edit: with the character that started it, or with the current value selected (F2, double-click).</summary>
    public void BeginEdit(RoutedEventArgs startedBy)
    {
        if (DataContext is EntityRowViewModel row)
        {
            _autocomplete = row.Sheet.CreateAutocomplete();
            Suggestions.DataContext = _autocomplete;
        }

        SetText((DataContext as EntityRowViewModel)?.SisoText ?? string.Empty);
        Input.Focus();
        if (startedBy is TextCompositionEventArgs typed)
        {
            Input.Text = typed.Text;
            Input.CaretIndex = Input.Text.Length;
        }
        else
        {
            Input.SelectAll();
        }
    }

    /// <summary>The grid commits the cell: the text becomes the cell value.</summary>
    public void Commit()
    {
        _autocomplete?.Close();
        if (DataContext is EntityRowViewModel row && !string.Equals(row.SisoText, Input.Text.Trim(), StringComparison.Ordinal))
        {
            row.SisoText = Input.Text;
        }
    }

    public void Cancel() => _autocomplete?.Close();

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_settingText)
        {
            _mouseAt = Mouse.GetPosition(Input);
            _autocomplete?.Update(Input.Text);
            SuggestionScroller.ScrollToTop(); // a new search starts at its best match
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (_autocomplete is not { IsOpen: true } popup)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                MoveHighlight(popup, 1);
                e.Handled = true;
                break;
            case Key.Up:
                MoveHighlight(popup, -1);
                e.Handled = true;
                break;
            case Key.Escape:
                popup.Close();
                e.Handled = true;
                break;
            case Key.Enter or Key.Tab:
                if (popup.HighlightedCode is { } code)
                {
                    SetText(code);
                }

                popup.Close();
                break;
        }
    }

    /// <summary>Up/Down: moves the highlight and scrolls it into view.</summary>
    private void MoveHighlight(SisoAutocompleteViewModel popup, int delta)
    {
        _mouseAt = Mouse.GetPosition(Input);
        popup.MoveHighlight(delta);
        (SuggestionList.ItemContainerGenerator.ContainerFromIndex(popup.HighlightIndex) as FrameworkElement)?.BringIntoView();
    }

    private void OnSuggestionHovered(object sender, MouseEventArgs e)
    {
        // Rows scrolling under a mouse at rest raise this too: only a mouse that moved takes the highlight.
        Point at = e.GetPosition(Input);
        if (at == _mouseAt)
        {
            return;
        }

        _mouseAt = at;
        if ((sender as FrameworkElement)?.DataContext is SuggestionItemViewModel item)
        {
            _autocomplete?.Highlight(item);
        }
    }

    private void OnSuggestionClicked(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SuggestionItemViewModel item)
        {
            SetText(item.Code);
            CommitGrid();
        }

        e.Handled = true;
    }

    private void OnAddAsCustomClicked(object sender, MouseButtonEventArgs e)
    {
        if (_autocomplete?.AddTypedAsCustom() == true)
        {
            CommitGrid();
        }

        e.Handled = true;
    }

    private void SetText(string text)
    {
        _settingText = true;
        Input.Text = text;
        Input.CaretIndex = text.Length;
        _settingText = false;
    }

    private void CommitGrid()
    {
        _autocomplete?.Close();
        FindAncestor<DataGrid>(this)?.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
    }

    // The popup closes when the window loses focus or the grid scrolls, so it never floats away from its cell.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window is not null)
        {
            _window.Deactivated += OnCloseSuggestions;
        }

        _gridScroller = FindAncestor<ScrollViewer>(this);
        if (_gridScroller is not null)
        {
            _gridScroller.ScrollChanged += OnGridScrolled;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _autocomplete?.Close();
        if (_window is not null)
        {
            _window.Deactivated -= OnCloseSuggestions;
        }

        if (_gridScroller is not null)
        {
            _gridScroller.ScrollChanged -= OnGridScrolled;
        }
    }

    private void OnCloseSuggestions(object? sender, EventArgs e) => _autocomplete?.Close();

    private void OnGridScrolled(object sender, ScrollChangedEventArgs e)
    {
        // The event bubbles: the suggestions scrolling (or a long text in the box) is not the grid scrolling.
        if (ReferenceEquals(e.OriginalSource, _gridScroller) && (e.VerticalChange != 0 || e.HorizontalChange != 0))
        {
            _autocomplete?.Close();
        }
    }

    private static T? FindAncestor<T>(DependencyObject start)
        where T : DependencyObject
    {
        for (DependencyObject? node = VisualTreeHelper.GetParent(start); node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is T match)
            {
                return match;
            }
        }

        return null;
    }
}
