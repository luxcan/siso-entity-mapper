namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// Cells copied from Excel (or a sheet) as text: rows separated by line breaks, cells by tabs, values with tabs,
/// quotes or line breaks in double quotes. Blank rows are kept so pasted values stay on their rows.
/// </summary>
public static class ClipboardTable
{
    /// <summary>The rows of cell values; empty when the text is empty.</summary>
    /// <exception cref="FormatException">A quoted value is not closed or is followed by more text.</exception>
    public static IReadOnlyList<IReadOnlyList<string>> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var reader = new StringReader(text);
        return Rfc4180Csv.Read(reader, '\t', keepBlankLines: true).Select(r => (IReadOnlyList<string>)r.Fields).ToList();
    }
}
