using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// The one-sheet Excel files the app writes and reads: a bold, frozen header row, then the rows. Text is written inline
/// (no shared string table); numbers marked as such are written as numbers.
/// </summary>
internal static class XlsxTable
{
    private const string SheetName = "Sheet1";

    public static void Write(ExportTable table, Stream output)
    {
        using var document = SpreadsheetDocument.Create(output, SpreadsheetDocumentType.Workbook, autoSave: true);
        WorkbookPart workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        WorkbookStylesPart styles = workbookPart.AddNewPart<WorkbookStylesPart>();
        styles.Stylesheet = Stylesheet();

        WorksheetPart sheetPart = workbookPart.AddNewPart<WorksheetPart>();
        var data = new SheetData();
        data.Append(Row(1, table.Headers.Select(h => new ExportCell(h)), styleIndex: 1));
        for (int i = 0; i < table.Rows.Count; i++)
        {
            data.Append(Row((uint)(i + 2), table.Rows[i], styleIndex: 0));
        }

        sheetPart.Worksheet = new Worksheet(
            new SheetViews(new SheetView(new Pane
            {
                VerticalSplit = 1,
                TopLeftCell = "A2",
                ActivePane = PaneValues.BottomLeft,
                State = PaneStateValues.Frozen,
            }) { WorkbookViewId = 0 }),
            Columns(table),
            data);
        workbookPart.Workbook.AppendChild(new Sheets(new Sheet { Id = workbookPart.GetIdOfPart(sheetPart), SheetId = 1, Name = SheetName }));
    }

    /// <exception cref="FormatException">The file is not an Excel workbook, or it has no worksheet.</exception>
    public static List<TableRecord> Read(Stream input)
    {
        SpreadsheetDocument document;
        try
        {
            document = SpreadsheetDocument.Open(input, isEditable: false);
        }
        catch (Exception ex) when (ex is OpenXmlPackageException or InvalidDataException or IOException or FormatException)
        {
            throw new FormatException("The File Is Not An Excel Workbook (.xlsx).", ex);
        }

        using (document)
        {
            WorkbookPart workbookPart = document.WorkbookPart ?? throw new FormatException("The Excel File Has No Workbook.");
            Sheet sheet = workbookPart.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault() ?? throw new FormatException("The Excel File Has No Worksheet.");
            var sheetPart = (WorksheetPart)workbookPart.GetPartById(sheet.Id!.Value!);
            SharedStringTable? shared = workbookPart.SharedStringTablePart?.SharedStringTable;
            var records = new List<TableRecord>();
            foreach (Row row in sheetPart.Worksheet?.GetFirstChild<SheetData>()?.Elements<Row>() ?? [])
            {
                var fields = new List<string>();
                foreach (Cell cell in row.Elements<Cell>())
                {
                    int column = ColumnIndex(cell.CellReference?.Value) ?? fields.Count;
                    while (fields.Count < column)
                    {
                        fields.Add(string.Empty);
                    }

                    fields.Add(TextOf(cell, shared));
                }

                if (fields.Any(f => f.Length > 0))
                {
                    records.Add(new TableRecord((int)(row.RowIndex?.Value ?? (uint)(records.Count + 1)), fields));
                }
            }

            return records;
        }
    }

    private static Row Row(uint index, IEnumerable<ExportCell> cells, uint styleIndex)
    {
        var row = new Row { RowIndex = index };
        int column = 0;
        foreach (ExportCell value in cells)
        {
            string reference = ColumnName(column++) + index.ToString(CultureInfo.InvariantCulture);
            bool number = value.IsNumber && double.TryParse(value.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
            row.Append(number
                ? new Cell { CellReference = reference, DataType = CellValues.Number, CellValue = new CellValue(value.Text), StyleIndex = styleIndex }
                : new Cell { CellReference = reference, DataType = CellValues.InlineString, InlineString = new InlineString(new Text(value.Text)), StyleIndex = styleIndex });
        }

        return row;
    }

    /// <summary>Column widths from the longest value in each, so the file opens readable.</summary>
    private static Columns Columns(ExportTable table)
    {
        var columns = new Columns();
        for (int i = 0; i < table.Headers.Count; i++)
        {
            int longest = table.Rows.Select(r => i < r.Count ? r[i].Text.Length : 0).Append(table.Headers[i].Length).Max();
            columns.Append(new Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = Math.Clamp(longest + 2, 8, 60), CustomWidth = true });
        }

        return columns;
    }

    /// <summary>Style 0: plain; style 1: bold (the header row).</summary>
    private static Stylesheet Stylesheet() => new(
        new Fonts(new Font(), new Font(new Bold())),
        new Fills(new Fill(new PatternFill { PatternType = PatternValues.None }), new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
        new Borders(new Border()),
        new CellFormats(new CellFormat(), new CellFormat { FontId = 1, ApplyFont = true }));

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

    /// <summary>"A" → 0, "B" → 1, "AA" → 26, from a reference like "AA12"; null without one.</summary>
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

        return index - 1;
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
