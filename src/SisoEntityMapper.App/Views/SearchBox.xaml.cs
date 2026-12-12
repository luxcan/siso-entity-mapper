using System.Windows;
using System.Windows.Controls;

namespace SisoEntityMapper.App.Views;

/// <summary>The search box of a sheet's toolbar; binds to the sheet's SearchText and ClearSearchCommand.</summary>
public partial class SearchBox : UserControl
{
    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(SearchBox), new PropertyMetadata(string.Empty));

    public SearchBox()
    {
        InitializeComponent();
    }

    /// <summary>The hint shown while the box is empty; also the box's accessible name.</summary>
    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>Ctrl+F: puts the cursor in the box with its text selected.</summary>
    public void FocusInput()
    {
        Input.Focus();
        Input.SelectAll();
    }
}
