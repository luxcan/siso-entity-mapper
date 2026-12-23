namespace SisoEntityMapper.Core.Sheets;

/// <summary>How a cell is named (by row number and column name).</summary>
public static class SheetColumns
{
    /// <summary>The SISO code column, on system sheets and the SISO Entity List.</summary>
    public const string SisoEntityTypeName = "SISO Entity Type";

    /// <summary>How a cell is named on screen, e.g. "Row 7 · SISO Entity Type" (rows are counted from 1, the header has no number).</summary>
    public static string CellName(int sheetRow, string columnName)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sheetRow, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
        return $"Row {sheetRow} · {columnName}";
    }
}
