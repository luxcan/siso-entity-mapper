namespace SisoEntityMapper.Core.Tests;

public class SisoReimportSummaryTests
{
    [Fact]
    public void SameRelease_ChangesNothing()
    {
        var sample = new SampleWorkbook();
        List<SisoEntry> same = sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom).ToList();

        SisoReimportSummary summary = SisoReimportSummary.Compare(sample.Workbook, same, "v30");

        Assert.Equal((0, 0, 18), (summary.Added, summary.Removed, summary.Unchanged));
        Assert.Empty(summary.RemovedButUsed);
        Assert.Empty(summary.NowConflicting);
    }

    [Fact]
    public void NewRelease_CountsAddedRemovedAndUsedRemovals_AndCustomCodesItNowContains()
    {
        var sample = new SampleWorkbook();
        SisoEntry[] release =
        [
            Imported("1:1:222:1:1:0:0"),
            Imported("1:2:222:1:3:0:200"),
            Imported("9:1:1:1:1:1:1"),
        ];

        SisoReimportSummary summary = SisoReimportSummary.Compare(sample.Workbook, release, "v38");

        Assert.Equal(("v38", 2, 17, 1), (summary.Version, summary.Added, summary.Removed, summary.Unchanged));
        Assert.Equal(7, summary.RemovedButUsed.Count);
        Assert.Equal(SisoEntityType.Parse("1:1:222:28:1:0:0"), summary.RemovedButUsed[0]);
        Assert.Equal([SisoEntityType.Parse("1:2:222:1:3:0:200")], summary.NowConflicting);
    }

    private static SisoEntry Imported(string code) => new(SisoEntityType.Parse(code), "Name", SisoSource.Imported);
}
