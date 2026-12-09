using SisoEntityMapper.Core.Checks;

namespace SisoEntityMapper.Core.Tests.Checks;

public class CustomEntryCheckTests
{
    private static string Check(Workbook workbook, string code)
    {
        SisoEntry entry = workbook.SisoList.Entries.Last(e => e.Code == SisoEntityType.Parse(code));
        return CustomEntryCheck.Evaluate(entry, workbook.SisoList, workbook.CustomExtraMin);
    }

    [Fact]
    public void Evaluate_CustomCodeInRangeIsOk()
    {
        Assert.Equal("OK", Check(new SampleWorkbook().Workbook, "1:2:222:1:3:0:200"));
    }

    [Fact]
    public void Evaluate_ExtraBelowCustomRangeIsFlagged()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:3:0:90"), "Old Variant");

        Assert.Equal("Outside Custom Range", Check(sample.Workbook, "1:2:222:1:3:0:90"));
    }

    [Fact]
    public void Evaluate_CodeThatBecameOfficialConflictsWithSiso()
    {
        var sample = new SampleWorkbook();
        List<SisoEntry> release = sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom).ToList();
        release.Add(new SisoEntry(SisoEntityType.Parse("1:2:222:1:3:0:200"), "Official Variant", SisoSource.Imported));
        sample.Workbook.ReplaceImported(release, "v31");

        Assert.Equal("Conflicts With SISO", Check(sample.Workbook, "1:2:222:1:3:0:200"));
    }

    [Fact]
    public void Evaluate_ImportedEntryHasNoCheck()
    {
        var sample = new SampleWorkbook();
        SisoEntry imported = sample.Workbook.SisoList.Entries.First(e => !e.IsCustom);

        Assert.Equal(string.Empty, CustomEntryCheck.Evaluate(imported, sample.Workbook.SisoList, 200));
    }

    [Fact]
    public void Evaluate_UsesTheWorkbookCustomRange()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.SetCustomExtraMin(250);

        Assert.Equal("Outside Custom Range", Check(sample.Workbook, "1:2:222:1:3:0:200"));
    }
}
