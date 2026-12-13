namespace SisoEntityMapper.Core.Sheets;

/// <summary>The fixed column positions of each sheet, and how a cell is named (by row number and column name).</summary>
public static class SheetColumns
{
    /// <summary>The SISO code column, on system sheets and the SISO Entity List.</summary>
    public const string SisoEntityTypeName = "SISO Entity Type";

    /// <summary>System sheets: Entity Name, Entity Type, then the custom columns, then SISO Entity Type, SISO Name, Check.</summary>
    public static int SystemSisoEntityTypeIndex(int customColumnCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(customColumnCount);
        return 2 + customColumnCount;
    }

    /// <summary>System sheets: the column of the custom column at <paramref name="customIndex"/> (0 = first custom column).</summary>
    public static int SystemCustomColumnIndex(int customIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(customIndex);
        return 2 + customIndex;
    }

    /// <summary>How a cell is named on screen, e.g. "Row 7 · SISO Entity Type" (rows are counted from 1, the header has no number).</summary>
    public static string CellName(int sheetRow, string columnName)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sheetRow, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(columnName);
        return $"Row {sheetRow} · {columnName}";
    }
}
