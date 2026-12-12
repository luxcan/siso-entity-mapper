using System.Text;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>Writes an <see cref="ExportTable"/> as CSV or Excel, and reads either back as records (the header first).</summary>
public static class TableFiles
{
    /// <summary>UTF-8 with a byte order mark, so Excel reads non-ASCII names in CSV files correctly.</summary>
    public static Encoding CsvEncoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    /// <summary>The file name extension, with the dot.</summary>
    public static string ExtensionOf(TableFileFormat format) => format == TableFileFormat.Xlsx ? ".xlsx" : ".csv";

    /// <summary>The format a file name says, by its extension (.xlsx, else CSV).</summary>
    public static TableFileFormat FormatOf(string path) =>
        string.Equals(Path.GetExtension(path), ".xlsx", StringComparison.OrdinalIgnoreCase) ? TableFileFormat.Xlsx : TableFileFormat.Csv;

    public static void Write(ExportTable table, TableFileFormat format, Stream output)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(output);
        if (format == TableFileFormat.Xlsx)
        {
            XlsxTable.Write(table, output);
            return;
        }

        using var writer = new StreamWriter(output, CsvEncoding, leaveOpen: true);
        writer.Write(ToCsv(table));
    }

    /// <summary>The table as CSV text (header line first, CRLF line ends).</summary>
    public static string ToCsv(ExportTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        using var writer = new StringWriter();
        Rfc4180Csv.WriteRecord(writer, table.Headers);
        foreach (IReadOnlyList<ExportCell> row in table.Rows)
        {
            Rfc4180Csv.WriteRecord(writer, row.Select(c => c.Text));
        }

        return writer.ToString();
    }

    /// <summary>The file's rows as records, the header first, each with its line (CSV) or row (Excel) number.</summary>
    /// <exception cref="FormatException">The file cannot be read as that format; the message says why.</exception>
    internal static List<TableRecord> Read(Stream input, TableFileFormat format)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (format == TableFileFormat.Xlsx)
        {
            return XlsxTable.Read(input);
        }

        using var reader = new StreamReader(input, CsvEncoding, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return Rfc4180Csv.Read(reader);
    }
}
