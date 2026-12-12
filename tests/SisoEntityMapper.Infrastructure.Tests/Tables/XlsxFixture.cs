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
