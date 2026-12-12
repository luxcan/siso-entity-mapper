using System.Windows;
using System.Windows.Controls;

namespace SisoEntityMapper.App.Views;

/// <summary>A sheet's Filters button and its panel (see the XAML); the sheet's own filters go in <see cref="ShowContent"/>.</summary>
public partial class FiltersButton : UserControl
{
    public static readonly DependencyProperty ShowContentProperty =
        DependencyProperty.Register(nameof(ShowContent), typeof(object), typeof(FiltersButton));

    public FiltersButton()
    {
        InitializeComponent();
    }

    /// <summary>The sheet's own filters, shown under "Show" (Source, Usage, Status; SISO Tag …).</summary>
    public object? ShowContent
    {
        get => GetValue(ShowContentProperty);
        set => SetValue(ShowContentProperty, value);
    }
}
