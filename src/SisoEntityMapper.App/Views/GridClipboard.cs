using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Ctrl+C on a sheet. The grid's own copy writes an "HTML Format" whose header offsets do not match its text (its line
/// breaks come out doubled), and Excel then refuses the whole paste ("Microsoft Excel cannot paste the data"). This
/// writes the selection itself: tab-separated text for any program, and an HTML table for Excel with correct byte
/// offsets. The only formatting is marking cells as text (all but plain numbers), so "01:002:045…" keeps its zeros and
/// "1:2:3" is not read as a time; wrapping, widths and fonts are left to the program it is pasted into.
/// </summary>
internal static partial class GridClipboard
{
    private const string HtmlHeader = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
    private const string HtmlStart = "<html><body>\r\n<!--StartFragment-->";
    private const string HtmlEnd = "<!--EndFragment-->\r\n</body></html>";

    /// <summary>
    /// The selected cells as a rectangle in sheet order: each row with a selected cell, from the leftmost to the rightmost
    /// selected column; a cell in between that is not selected comes out empty (as Excel copies). Values are the sheet's
    /// own text for each cell (what the formula bar shows). Empty when nothing is selected.
    /// </summary>
    public static List<List<string>> Selection(DataGrid grid, Func<object, int, string> cellText)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(cellText);
        var cells = grid.SelectedCells
            .Where(c => c.Column is not null && c.Item is not null && c.Item != CollectionView.NewItemPlaceholder)
            .Select(c => (c.Item, Column: c.Column.DisplayIndex))
            .ToList();
        if (cells.Count == 0)
        {
            return [];
        }

        int first = cells.Min(c => c.Column), last = cells.Max(c => c.Column);
        var selected = cells.ToHashSet();
        var order = new Dictionary<object, int>(); // one pass over the rows: IndexOf per row would be slow on a large selection
        foreach (object item in grid.Items)
        {
            order.TryAdd(item, order.Count);
        }

        return cells.Select(c => c.Item).Distinct()
            .OrderBy(item => order.GetValueOrDefault(item, int.MaxValue))
            .Select(item => Enumerable.Range(first, last - first + 1)
                .Select(column => selected.Contains((item, column)) ? cellText(item, column) : string.Empty)
                .ToList())
            .ToList();
    }

    /// <summary>Tab-separated, one line per row; a value with a tab, line break or quote is quoted (as Excel reads it).</summary>
    public static string ToText(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var text = new StringBuilder();
        foreach (IReadOnlyList<string> row in rows)
        {
            text.Append(string.Join('\t', row.Select(QuoteForText))).Append("\r\n");
        }

        return text.ToString();
    }

    /// <summary>
    /// The clipboard's "HTML Format" (UTF-8 bytes): a header whose offsets count bytes, then a table. A cell that is not a
    /// plain number (<see cref="IsPlainNumber"/>, by <paramref name="format"/>: this computer's) is marked as text
    /// (Excel's "@" format); nothing else is formatted.
    /// </summary>
    public static byte[] ToHtml(IReadOnlyList<IReadOnlyList<string>> rows, NumberFormatInfo format)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(format);
        var table = new StringBuilder("<table>");
        foreach (IReadOnlyList<string> row in rows)
        {
            table.Append("<tr>");
            foreach (string value in row)
            {
                table.Append(IsPlainNumber(value, format) || value.Length == 0 ? "<td>" : "<td style=\"mso-number-format:'\\@'\">")
                    .Append(WebUtility.HtmlEncode(value))
                    .Append("</td>");
            }

            table.Append("</tr>");
        }

        table.Append("</table>");
        byte[] start = Encoding.UTF8.GetBytes(HtmlStart);
        byte[] fragment = Encoding.UTF8.GetBytes(table.ToString());
        byte[] end = Encoding.UTF8.GetBytes(HtmlEnd);
        int headerLength = Encoding.UTF8.GetByteCount(string.Format(CultureInfo.InvariantCulture, HtmlHeader, 0, 0, 0, 0));
        int startHtml = headerLength;
        int startFragment = startHtml + start.Length;
        int endFragment = startFragment + fragment.Length;
        int endHtml = endFragment + end.Length;
        byte[] header = Encoding.UTF8.GetBytes(string.Format(CultureInfo.InvariantCulture, HtmlHeader, startHtml, endHtml, startFragment, endFragment));
        return [.. header, .. start, .. fragment, .. end];
    }

    /// <summary>
    /// Puts the rows on the clipboard as text and HTML, kept there after the app closes. Another program can hold the
    /// clipboard for a moment, so it tries a few times; null when copied, else why not.
    /// </summary>
    public static string? Copy(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, ToText(rows));
        data.SetData(DataFormats.Html, new MemoryStream(ToHtml(rows, NumberFormatInfo.CurrentInfo)));
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(data, copy: true);
                return null;
            }
            catch (ExternalException) when (attempt < 5)
            {
                Thread.Sleep(50); // another program has the clipboard open for a moment: try again
            }
            catch (ExternalException ex)
            {
                return ex.Message;
            }
        }
    }

    private static string QuoteForText(string value) =>
        value.IndexOfAny(['\t', '\r', '\n', '"']) < 0 ? value : "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    /// <summary>
    /// "12", "-3.5", "0.25": a number Excel shows exactly as written in a cell with no format of its own (General). Not
    /// "007", "12.50", "-0", "1e5" or "1,000"; not more than 11 characters, since General shows longer numbers in
    /// scientific notation or rounded ("123456789012" as 1.23457E+11); and no decimals when this computer does not write
    /// them with a point, where Excel could read "12.5" as a date. Those paste as text.
    /// </summary>
    internal static bool IsPlainNumber(string value, NumberFormatInfo format)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(format);
        return value.Length <= MaxGeneralLength
            && PlainNumber().IsMatch(value)
            && (!value.Contains('.', StringComparison.Ordinal) || format.NumberDecimalSeparator == ".");
    }

    [GeneratedRegex(@"^(?!-0\z)-?(0|[1-9][0-9]*)(\.[0-9]*[1-9])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex PlainNumber();

    /// <summary>The most characters Excel's General format shows a number with before it rounds it or uses E notation.</summary>
    private const int MaxGeneralLength = 11;
}
