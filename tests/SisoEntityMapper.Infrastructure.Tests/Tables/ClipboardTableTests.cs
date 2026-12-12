using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.Infrastructure.Tests.Tables;

public class ClipboardTableTests
{
    [Fact]
    public void ExcelBlock_GivesRowsOfCells_AndDropsOnlyTheFinalLineBreak()
    {
        IReadOnlyList<IReadOnlyList<string>> rows = ClipboardTable.Parse("Tank\t01:001\r\nTruck\t\r\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal(["Tank", "01:001"], rows[0]);
        Assert.Equal(["Truck", ""], rows[1]);
    }

    [Fact]
    public void BlankCellsInOneColumn_KeepTheirRows()
    {
        IReadOnlyList<IReadOnlyList<string>> rows = ClipboardTable.Parse("a\r\n\r\nc\r\n");

        Assert.Equal([["a"], [""], ["c"]], rows);
    }

    [Fact]
    public void QuotedValues_MayHoldTabsQuotesAndLineBreaks()
    {
        IReadOnlyList<IReadOnlyList<string>> rows = ClipboardTable.Parse("\"two\nlines\"\t\"say \"\"hi\"\"\"\tx");

        Assert.Equal(["two\nlines", "say \"hi\"", "x"], Assert.Single(rows));
    }

    [Fact]
    public void OneValueWithoutLineBreak_IsOneCell()
    {
        Assert.Equal([["1:2:222:1:3:0:0"]], ClipboardTable.Parse("1:2:222:1:3:0:0"));
        Assert.Empty(ClipboardTable.Parse(string.Empty));
    }
}
