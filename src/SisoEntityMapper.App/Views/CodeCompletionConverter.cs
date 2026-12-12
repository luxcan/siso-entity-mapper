using System.Globalization;
using System.Windows.Data;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Typed code text → the grey ":0" fields that would complete it, e.g. "1:1:0:80:2" → ":0:0". Values: the text, and
/// the editor's Tag: <see cref="Native"/> for a system's own entity type, anything else for a SISO entity type.
/// </summary>
public sealed class CodeCompletionConverter : IMultiValueConverter
{
    /// <summary>Tag of an editor for a system's own entity type (no '.' separators, no SISO field ranges).</summary>
    public const string Native = "NativeEntityType";

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(values);
        string? text = values.Length > 0 ? values[0] as string : null;
        bool native = values.Length > 1 && Equals(values[1], Native);
        return native ? NativeEntityType.CompletionOf(text) : SisoEntityType.CompletionOf(text);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException("The completion is display only.");
}
