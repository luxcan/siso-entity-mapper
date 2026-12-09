using SisoEntityMapper.Core.Mapping;

namespace SisoEntityMapper.Core.Tests.Mapping;

public class MappingResolverTests
{
    private static MappingCell Resolve(SampleWorkbook sample, string code, string systemName) =>
        MappingResolver.Resolve(sample.Workbook, SisoEntityType.Parse(code), sample.System(systemName));

    [Fact]
    public void Resolve_OverrideOverCollisionShowsChosenOfTwo()
    {
        MappingCell cell = Resolve(new SampleWorkbook(), "1:2:222:1:3:0:0", "System B");

        Assert.Equal(MappingKind.Override, cell.Kind);
        Assert.Equal("Fighter_Gen4_A  (Chosen Of 2)", cell.DisplayText);
        Assert.Equal("20:110:007:003:000:000:000", cell.EntityTypeText);
    }

    [Fact]
    public void Resolve_CollisionWithoutOverrideIsFlagged()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.ClearOverride(SisoEntityType.Parse("1:2:222:1:3:0:0"), sample.System("System B").Id);

        MappingCell cell = Resolve(sample, "1:2:222:1:3:0:0", "System B");

        Assert.True(cell.IsUnresolvedCollision);
        Assert.Equal("Fighter_Gen4_A  (Collision: 2 Candidates)", cell.DisplayText);
    }

    [Fact]
    public void Resolve_FallsBackToTheRuleEntityWithItsOwnNumber()
    {
        MappingCell cell = Resolve(new SampleWorkbook(), "1:1:222:28:1:0:0", "System B");

        Assert.Equal(MappingKind.Fallback, cell.Kind);
        Assert.Equal("Generic_Land  (rule 1:1:*)", cell.DisplayText);
        Assert.Equal("10:100:000:000:000:000:000", cell.EntityTypeText);
    }

    [Fact]
    public void Resolve_CustomCodeFallsBackThroughItsParentRule()
    {
        var sample = new SampleWorkbook();

        Assert.Equal("Generic_Fighter  (rule 1:2:222:1:*)", Resolve(sample, "1:2:222:1:3:0:200", "System B").DisplayText);
        Assert.Equal("AIR_FTR_01  (rule 1:2:222:1:*)", Resolve(sample, "1:2:222:1:3:0:200", "System C").DisplayText);
    }

    [Fact]
    public void Resolve_MostSpecificRuleWins()
    {
        // System D has both 1:2:222:1:* (mdl_fighter_a) and 1:* (mdl_placeholder).
        MappingCell cell = Resolve(new SampleWorkbook(), "1:2:222:1:3:0:200", "System D");

        Assert.Equal("mdl_fighter_a  (rule 1:2:222:1:*)", cell.DisplayText);
    }

    [Fact]
    public void Resolve_NoDirectMappingAndNoRuleIsNotMapped()
    {
        MappingCell cell = Resolve(new SampleWorkbook(), "1:2:222:50:1:0:200", "System A");

        Assert.Equal(MappingKind.NotMapped, cell.Kind);
        Assert.Equal("Not Mapped", cell.DisplayText);
        Assert.Equal(string.Empty, cell.EntityTypeText);
    }

    [Fact]
    public void Resolve_OverrideSurvivesTheEndOfItsCollision()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.RemoveEntity(sample.System("System B").Id, sample.Entity("System B", "Fighter_Gen4_A_Late").Id);

        MappingCell cell = Resolve(sample, "1:2:222:1:3:0:0", "System B");

        Assert.Equal(MappingKind.Override, cell.Kind);
        Assert.Equal("Fighter_Gen4_A", cell.DisplayText);
    }

    [Fact]
    public void BuildRows_TypeRowsThenRuleRowsWithTheExpectedSummary()
    {
        var sample = new SampleWorkbook();

        IReadOnlyList<MappingRow> rows = MappingResolver.BuildRows(sample.Workbook, UsageIndex.Build(sample.Workbook));

        Assert.Equal(10, rows.Count(r => !r.IsRule));
        Assert.Equal(3, rows.Count(r => r.IsRule));
        Assert.All(rows, r => Assert.Equal(4, r.Cells.Count));
        Assert.Equal("1:1:222:1:1:0:0", rows[0].Code.ToString());
        Assert.Equal(2, rows.Count(r => r.IsCustom));
        Assert.Equal(
            "10 Mapped SISO Types · 8 Fallback Cells · 7 Not Mapped · 1 Overridden",
            MappingSummary.For(rows).Text);
    }

    [Fact]
    public void BuildRows_RuleRowsShowEachSystemTarget()
    {
        var sample = new SampleWorkbook();
        MappingRow anyPlatform = MappingResolver.BuildRows(sample.Workbook, UsageIndex.Build(sample.Workbook))
            .Single(r => r.IsRule && r.Rule!.Pattern.ToShortString() == "1:*");

        Assert.Equal(["Not Mapped", "Not Mapped", "Not Mapped", "mdl_placeholder"], anyPlatform.Cells.Select(c => c.DisplayText));
    }
}
