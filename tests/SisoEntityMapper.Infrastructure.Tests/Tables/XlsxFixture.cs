using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace SisoEntityMapper.Infrastructure.Tests.Tables;

/// <summary>Excel files written the way Excel itself writes text: through the shared string table.</summary>
internal static class XlsxFixture
{
    /// <summary>A header row and one data row; a null value leaves its cell out (as Excel does for a blank cell).</summary>
    public static void WriteWithSharedStrings(Stream output, string[] headers, string?[] values)
    {
        using var document = SpreadsheetDocument.Create(output, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook);
        WorkbookPart workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        var strings = new SharedStringTable();
        workbookPart.AddNewPart<SharedStringTablePart>().SharedStringTable = strings;
        WorksheetPart sheetPart = workbookPart.AddNewPart<WorksheetPart>();
        var data = new SheetData(Row(1, headers, strings), Row(2, values, strings));
        sheetPart.Worksheet = new Worksheet(data);
        workbookPart.Workbook.AppendChild(new Sheets(new Sheet { Id = workbookPart.GetIdOfPart(sheetPart), SheetId = 1, Name = "Entities" }));
    }

    /// <summary>A workbook whose only sheet entry points at a part that does not exist (a damaged file).</summary>
    public static void WriteWithMissingSheetPart(Stream output)
    {
        using var document = SpreadsheetDocument.Create(output, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook);
        WorkbookPart workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new Workbook(new Sheets(new Sheet { Id = "rId999", SheetId = 1, Name = "Entities" }));
    }

    /// <summary>One row whose cells are listed out of order (C before A), as some tools write them.</summary>
    public static void WriteCellsOutOfOrder(Stream output)
    {
        using var document = SpreadsheetDocument.Create(output, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook);
        WorkbookPart workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        WorksheetPart sheetPart = workbookPart.AddNewPart<WorksheetPart>();
        sheetPart.Worksheet = new Worksheet(new SheetData(
            new Row(Inline("C1", "SISO Entity Type"), Inline("A1", "Entity Name"), Inline("B1", "Entity Type")) { RowIndex = 1 },
            new Row(Inline("C2", "1:2:222:1:3:0:0"), Inline("A2", "Reordered_E")) { RowIndex = 2 }));
        workbookPart.Workbook.AppendChild(new Sheets(new Sheet { Id = workbookPart.GetIdOfPart(sheetPart), SheetId = 1, Name = "Entities" }));
    }

    private static Cell Inline(string reference, string text) =>
        new() { CellReference = reference, DataType = CellValues.InlineString, InlineString = new InlineString(new Text(text)) };

    private static Row Row(uint index, string?[] values, SharedStringTable strings)
    {
        var row = new Row { RowIndex = index };
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] is not { } value)
            {
                continue;
            }

            strings.AppendChild(new SharedStringItem(new Text(value)));
            int id = strings.Elements<SharedStringItem>().Count() - 1;
            row.Append(new Cell { CellReference = $"{(char)('A' + i)}{index}", DataType = CellValues.SharedString, CellValue = new CellValue(id) });
        }

        return row;
    }
}
