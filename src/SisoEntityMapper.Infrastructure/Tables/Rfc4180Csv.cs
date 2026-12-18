using System.Text;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// Minimal RFC 4180 CSV: comma separator, fields in double quotes may contain commas, quotes ("") and line breaks.
/// Reading accepts CRLF or LF; writing uses CRLF. Blank lines are skipped unless asked otherwise.
/// The same rules with a tab separator read the text Excel puts on the clipboard.
/// </summary>
internal static class Rfc4180Csv
{
    /// <param name="reader">The text.</param>
    /// <param name="separator">',' for CSV files, '\t' for clipboard text.</param>
    /// <param name="keepBlankLines">Keep blank lines as records with one empty field (a final line break ends the last record only).</param>
    /// <exception cref="FormatException">A quoted field is not closed, or a quote appears inside an unquoted field.</exception>
    public static List<TableRecord> Read(TextReader reader, char separator = ',', bool keepBlankLines = false)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var records = new List<TableRecord>();
        var fields = new List<string>();
        var field = new StringBuilder();
        int line = 1;
        int recordLine = 1;
        bool inQuotes = false;
        bool fieldWasQuoted = false;

        int next;
        while ((next = reader.Read()) != -1)
        {
            char c = (char)next;
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (reader.Peek() == '"')
                    {
                        reader.Read();
                        field.Append('"');
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    if (c == '\n')
                    {
                        line++;
                    }

                    field.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"' when field.Length == 0 && !fieldWasQuoted:
                    inQuotes = true;
                    fieldWasQuoted = true;
                    break;
                case '"':
                    throw new FormatException($"Line {line}: a quote (\") can only start a value. Inside a quoted value, write it twice (\"\").");
                case var s when s == separator:
                    fields.Add(field.ToString());
                    field.Clear();
                    fieldWasQuoted = false;
                    break;
                case '\r':
                    break;
                case '\n':
                    EndRecord(atEnd: false);
                    line++;
                    recordLine = line;
                    break;
                default:
                    if (fieldWasQuoted)
                    {
                        throw new FormatException($"Line {line}: there is text after a closing quote. Put the whole value in quotes.");
                    }

                    field.Append(c);
                    break;
            }
        }

        if (inQuotes)
        {
            throw new FormatException($"Line {recordLine}: a quoted value has no closing quote.");
        }

        EndRecord(atEnd: true);
        return records;

        void EndRecord(bool atEnd)
        {
            fields.Add(field.ToString());
            field.Clear();
            bool blank = fields.Count == 1 && fields[0].Length == 0 && !fieldWasQuoted;
            fieldWasQuoted = false;
            if (!blank || (keepBlankLines && !atEnd))
            {
                records.Add(new TableRecord(recordLine, [.. fields]));
            }

            fields.Clear();
        }
    }

    /// <summary>Writes one record, quoting only the fields that need it, ending with CRLF.</summary>
    public static void WriteRecord(TextWriter writer, IEnumerable<string> fields)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.Write(string.Join(',', fields.Select(Escape)));
        writer.Write("\r\n");
    }

    private static string Escape(string field) =>
        field.AsSpan().IndexOfAny(",\"\r\n") >= 0 || field != field.Trim()
            ? "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : field;
}
