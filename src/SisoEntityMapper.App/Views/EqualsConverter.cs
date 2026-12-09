using System.Globalization;
using System.Windows.Data;

namespace SisoEntityMapper.App.Views;

/// <summary>True when the bound value equals the parameter (e.g. which filter chip is checked). One way only.</summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Equals(value, parameter);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
