using System.Globalization;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using CustomColumnDefinition = SisoEntityMapper.Core.CustomColumnDefinition;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// The one-sheet Excel files the app writes and reads: a bold, frozen header row, then the rows. Text is written inline
/// (no shared string table); numbers marked as such are written as numbers.
/// </summary>
internal static class XlsxTable
{
    private const string SheetName = "Sheet1";

    /// <summary>Excel's column limit (XFD).</summary>
    private const int MaxColumns = 16384;

    public static void Write(ExportTable table, Stream output)
    {
        using var document = SpreadsheetDocument.Create(output, SpreadsheetDocumentType.Workbook, autoSave: true);
        WorkbookPart workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        WorkbookStylesPart styles = workbookPart.AddNewPart<WorkbookStylesPart>();
        styles.Stylesheet = Stylesheet();

        WorksheetPart sheetPart = workbookPart.AddNewPart<WorksheetPart>();
        var data = new SheetData();
        IReadOnlySet<int> textColumns = table.TextColumns ?? new HashSet<int>();
        data.Append(Row(1, table.Headers.Select(h => new ExportCell(h)), _ => BoldStyle));
        for (int i = 0; i < table.Rows.Count; i++)
        {
            data.Append(Row((uint)(i + 2), table.Rows[i], c => textColumns.Contains(c) ? TextStyle : PlainStyle));
        }

        sheetPart.Worksheet = new Worksheet(
            new SheetViews(new SheetView(new Pane
            {
                VerticalSplit = 1,
                TopLeftCell = "A2",
                ActivePane = PaneValues.BottomLeft,
                State = PaneStateValues.Frozen,
            }) { WorkbookViewId = 0 }),
            Columns(table, textColumns),
            data);
        workbookPart.Workbook.AppendChild(new Sheets(new Sheet { Id = workbookPart.GetIdOfPart(sheetPart), SheetId = 1, Name = SheetName }));
    }

    /// <exception cref="FormatException">
    /// The file is not an Excel workbook, its first sheet is not a worksheet (e.g. a chart), or its content is damaged.
    /// </exception>
    public static List<TableRecord> Read(Stream input)
    {
        try
        {
            using SpreadsheetDocument document = SpreadsheetDocument.Open(input, isEditable: false);
            return ReadFirstSheet(document);
        }
        // FileFormatException is the package's "corrupted data"; the FormatExceptions ReadFirstSheet throws already explain themselves.
        catch (Exception ex) when (ex is OpenXmlPackageException or InvalidDataException or IOException or FileFormatException or XmlException
            or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            throw new FormatException("The file is not an Excel workbook (.xlsx), or it is damaged.", ex);
        }
    }

    private static List<TableRecord> ReadFirstSheet(SpreadsheetDocument document)
    {
        WorkbookPart workbookPart = document.WorkbookPart ?? throw new FormatException("The Excel file has no workbook in it.");
        Sheet sheet = workbookPart.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault() ?? throw new FormatException("The Excel file has no worksheet.");
        string relationshipId = sheet.Id?.Value ?? throw new FormatException("The Excel file's first sheet has no content.");
        if (workbookPart.GetPartById(relationshipId) is not WorksheetPart sheetPart)
        {
            throw new FormatException("The first sheet of the Excel file is not a worksheet (it may be a chart). Move the data to the first sheet.");
        }

        SharedStringTable? shared = workbookPart.SharedStringTablePart?.SharedStringTable;
        var records = new List<TableRecord>();
        uint rowNumber = 0;
        foreach (Row row in sheetPart.Worksheet?.GetFirstChild<SheetData>()?.Elements<Row>() ?? [])
        {
            rowNumber = row.RowIndex?.Value ?? rowNumber + 1; // a row without its number follows the one before, as in Excel
            var fields = new List<string>();
            foreach (Cell cell in row.Elements<Cell>())
            {
                // By its reference ("C2" goes in the third field), whatever order the file lists the cells in.
                int column = ColumnIndex(cell.CellReference?.Value) ?? fields.Count;
                if (column >= MaxColumns)
                {
                    throw new FormatException($"Excel row {rowNumber}: a cell is past Excel's last column, so the file is damaged.");
                }

                while (fields.Count <= column)
                {
                    fields.Add(string.Empty);
                }

                fields[column] = TextOf(cell, shared);
            }

            if (fields.Any(f => f.Length > 0))
            {
                records.Add(new TableRecord((int)rowNumber, fields));
            }
        }

        return records;
    }

    private static Row Row(uint index, IEnumerable<ExportCell> cells, Func<int, uint> styleOf)
    {
        var row = new Row { RowIndex = index };
        int column = 0;
        foreach (ExportCell value in cells)
        {
            uint style = styleOf(column);
            string reference = ColumnName(column++) + index.ToString(CultureInfo.InvariantCulture);
            row.Append(value.IsNumber && CustomColumnDefinition.TryParseNumber(value.Text, out double number)
                ? new Cell { CellReference = reference, DataType = CellValues.Number, CellValue = new CellValue(number.ToString("R", CultureInfo.InvariantCulture)), StyleIndex = style }
                : new Cell
                {
                    CellReference = reference,
                    DataType = CellValues.InlineString,
                    InlineString = new InlineString(new Text(value.Text) { Space = SpaceProcessingModeValues.Preserve }),
                    StyleIndex = style,
                });
        }

        return row;
    }

    /// <summary>
    /// Column widths from the longest value in each, so the file opens readable. Code columns are formatted as text
    /// for the whole column, so rows typed in later keep "1:2:3" and "01" as typed.
    /// </summary>
    private static Columns Columns(ExportTable table, IReadOnlySet<int> textColumns)
    {
        var columns = new Columns();
        for (int i = 0; i < table.Headers.Count; i++)
        {
            int longest = table.Rows.Select(r => i < r.Count ? r[i].Text.Length : 0).Append(table.Headers[i].Length).Max();
            var column = new Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = Math.Clamp(longest + 2, 8, 60), CustomWidth = true };
            if (textColumns.Contains(i))
            {
                column.Style = TextStyle;
            }

            columns.Append(column);
        }

        return columns;
    }

    private const uint PlainStyle = 0;
    private const uint BoldStyle = 1;
    private const uint TextStyle = 2;
    private const uint TextNumberFormat = 49; // Excel's built-in "@" (Text) format

    /// <summary>Styles by index: <see cref="PlainStyle"/>, <see cref="BoldStyle"/> (the header row), <see cref="TextStyle"/>.</summary>
    private static Stylesheet Stylesheet() => new(
        new Fonts(new Font(), new Font(new Bold())),
        new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
        new Borders(new Border()),
        new CellFormats(
            new CellFormat(),
            new CellFormat { FontId = 1, ApplyFont = true },
            new CellFormat { NumberFormatId = TextNumberFormat, ApplyNumberFormat = true }));

    private static string TextOf(Cell cell, SharedStringTable? shared)
    {
        if (cell.DataType?.Value == CellValues.InlineString)
        {
            return cell.InlineString?.InnerText ?? string.Empty;
        }

        string raw = cell.CellValue?.Text ?? string.Empty;
        if (cell.DataType?.Value == CellValues.SharedString && shared is not null
            && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int index))
        {
            return shared.Elements<SharedStringItem>().ElementAtOrDefault(index)?.InnerText ?? string.Empty;
        }

        if (cell.DataType?.Value == CellValues.Boolean)
        {
            return raw == "1" ? "true" : "false";
        }

        return raw;
    }

    /// <summary>"A" → 0, "B" → 1, "AA" → 26, from a reference like "AA12"; null without one or without column letters.</summary>
    private static int? ColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return null;
        }

        int index = 0;
        foreach (char c in reference.TakeWhile(char.IsAsciiLetter))
        {
            index = (index * 26) + (char.ToUpperInvariant(c) - 'A' + 1);
        }

        return index > 0 ? index - 1 : null; // no column letters: place it after the last field
    }

    private static string ColumnName(int index)
    {
        string name = string.Empty;
        for (int n = index + 1; n > 0; n = (n - 1) / 26)
        {
            name = (char)('A' + ((n - 1) % 26)) + name;
        }

        return name;
    }
}
