using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Core.Tests.Checks;

public class WorkbookValidatorTests
{
    [Fact]
    public void SharedTypesAndUnmappedEntities_AreNotProblems()
    {
        Assert.Empty(WorkbookValidator.Validate(new SampleWorkbook().Workbook));
    }

    [Fact]
    public void UnknownCodes_AreListedInTabOrder()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.SetEntitySiso(sample.System("System C").Id, sample.Entity("System C", "GND_TRUCK_01").Id, "1:9:9:9:9:9:9");
        sample.Workbook.SetEntitySiso(sample.System("System B").Id, sample.Entity("System B", "Truck_Cargo_B").Id, "1:9:9");

        IReadOnlyList<Problem> problems = WorkbookValidator.Validate(sample.Workbook);

        Assert.Equal(
            [
                "System B | Row 7 · SISO Entity Type | Not in SISO Entity List | Truck_Cargo_B | Error",
                "System C | Row 8 · SISO Entity Type | Not in SISO Entity List | GND_TRUCK_01 | Error",
            ],
            problems.Select(p => $"{p.SheetName} | {p.Cell} | {p.Text} | {p.Subject} | {p.Severity}"));
    }

    [Fact]
    public void UnknownCodeAndCustomEntryIssues_AreListed()
    {
        var sample = new SampleWorkbook();
        SimulationSystem systemA = sample.System("System A");
        sample.Workbook.SetEntitySiso(systemA.Id, systemA.Entities[0].Id, "9:9:9:9:9:9:9");
        sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:3:0:5"), "Low Extra");

        IReadOnlyList<Problem> problems = WorkbookValidator.Validate(sample.Workbook);

        Problem unknown = problems[0];
        Assert.Equal(("System A", "Row 1 · SISO Entity Type", "Not in SISO Entity List", ProblemSeverity.Error), (unknown.SheetName, unknown.Cell, unknown.Text, unknown.Severity));
        Problem custom = Assert.Single(problems, p => p.Sheet == SheetKind.SisoEntityList);
        Assert.Equal("Outside Custom Range", custom.Text);
        Assert.Null(custom.SystemId);
        Assert.Equal(ProblemSeverity.Warning, custom.Severity);
        int row = sample.Workbook.SisoList.Entries.ToList().FindIndex(e => e.Name == "Low Extra");
        Assert.Equal((row, $"Row {row + 1} · SISO Entity Type"), (custom.RowIndex, custom.Cell));
    }

    [Fact]
    public void NumberValuesThatAreNotNumbers_AreWarningsOnTheirCell()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.SetCustomColumnType(sample.Abc.Id, CustomColumnType.Number);

        List<Problem> notNumbers = WorkbookValidator.Validate(sample.Workbook).Where(p => p.Text == WorkbookValidator.NotANumberText).ToList();

        Assert.Equal(
            ["System B | Row 1 · ABC | Fighter_Gen4_A | Warning", "System B | Row 2 · ABC | Fighter_Gen4_A_Late | Warning"],
            notNumbers.Select(p => $"{p.SheetName} | {p.Cell} | {p.Subject} | {p.Severity}"));
        Assert.Equal(4, notNumbers[0].Column);
    }

    [Fact]
    public void CleanWorkbook_HasNoProblems()
    {
        Assert.Empty(WorkbookValidator.Validate(new Workbook()));
    }

    [Fact]
    public void CellName_IsRowThenColumn()
    {
        Assert.Equal("Row 7 · SISO Entity Type", SheetColumns.CellName(7, SheetColumns.SisoEntityTypeName));
    }
}
