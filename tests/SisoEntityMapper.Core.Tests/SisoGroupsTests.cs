using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Core.Tests;

public class SisoGroupsTests
{
    private static readonly SisoFieldNames s_names = new(
        new Dictionary<int, string> { [1] = "Platform" },
        [new SisoDomainNames(new HashSet<int> { 1 }, new Dictionary<int, string> { [1] = "Land", [2] = "Air" })],
        new Dictionary<int, string>());

    private static SisoEntityType Code(string text) => SisoEntityType.Parse(text);

    [Fact]
    public void ListedType_IsGroupedByKindDomainAndCategory_NamedWithTheirCodes()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.AddCustomEntry(Code("1:1:225:1:0:0:0"), "Tank");
        var groups = new SisoGroups(sample.Workbook.SisoList, s_names);

        SisoGroup tank = groups.Of(Code("1:1:222:1:1:0:0"));

        Assert.Equal(("Platform · Kind 1", "Land · Domain 1:1", "Tank · Category 1:1:*:1"), (tank.KindLabel, tank.DomainLabel, tank.CategoryLabel));
        Assert.False(tank.IsNotListed);
    }

    [Fact]
    public void Category_IsNamedByItsLowestCountrysEntry_AndGroupsAcrossCountries()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.AddCustomEntry(Code("1:2:225:1:0:0:0"), "Fighter (USA list)");
        sample.Workbook.AddCustomEntry(Code("1:2:222:1:0:0:0"), "Fighter/Air Defense");
        var groups = new SisoGroups(sample.Workbook.SisoList, s_names);

        SisoGroup russian = groups.Of(Code("1:2:222:1:3:0:0"));
        SisoGroup american = groups.Of(Code("1:2:225:1:2:0:0"));

        Assert.Equal("Fighter/Air Defense · Category 1:2:*:1", russian.CategoryLabel);
        Assert.Equal(russian, american); // one group for Category 1 of Air, whatever the country
    }

    [Fact]
    public void CategoryZero_IsNamedByItsEntry_SisosOther()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.AddCustomEntry(Code("1:1:205:0:0:0:0"), "Other");
        sample.Workbook.AddCustomEntry(Code("1:1:222:0:1:0:0"), "Bridges");
        var groups = new SisoGroups(sample.Workbook.SisoList, s_names);

        Assert.Equal("Other · Category 1:1:*:0", groups.Of(Code("1:1:222:0:1:0:0")).CategoryLabel);
    }

    [Fact]
    public void WithoutNames_TheCodesAlone_NameTheGroups()
    {
        var groups = new SisoGroups(new SampleWorkbook().Workbook.SisoList, SisoFieldNames.Empty);

        SisoGroup group = groups.Of(Code("1:3:222:6:1:0:0"));

        Assert.Equal(("Kind 1", "Domain 1:3", "Category 1:3:*:6"), (group.KindLabel, group.DomainLabel, group.CategoryLabel));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1:9:9:9:9:9:9")] // a code the list does not have
    public void NoTypeInTheList_IsTheLastGroup(string? code)
    {
        var groups = new SisoGroups(new SampleWorkbook().Workbook.SisoList, s_names);

        SisoGroup group = groups.Of(code is null ? null : Code(code));

        Assert.Same(SisoGroup.NotListed, group);
        Assert.Equal(("No SISO type in the list", "", ""), (group.KindLabel, group.DomainLabel, group.CategoryLabel));
        Assert.True(group.Order > groups.Of(Code("3:1:222:1:1:0:0")).Order);
    }

    [Fact]
    public void Groups_SortAsTheirCodes()
    {
        var groups = new SisoGroups(new SampleWorkbook().Workbook.SisoList, s_names);

        long sam = groups.Of(Code("1:1:222:28:1:0:0")).Order;
        long tank = groups.Of(Code("1:1:222:1:1:0:0")).Order;
        long fighter = groups.Of(Code("1:2:222:1:3:0:0")).Order;
        long infantry = groups.Of(Code("3:1:222:1:1:0:0")).Order;

        Assert.True(tank < sam && sam < fighter && fighter < infantry);
    }

    [Theory]
    [InlineData(new[] { "Platform · Kind 1", "", "" }, true)]
    [InlineData(new[] { "", "Land · Domain 1:1" }, true)]
    [InlineData(new[] { "Tank · Category 1:1:*:1" }, true)]
    [InlineData(new[] { "Kind 3" }, true)]
    [InlineData(new[] { "No SISO type in the list", "" }, true)]
    [InlineData(new[] { "Platform · Kind 1", "20:100:7:1:0:0:0" }, false)] // has an entity type: an entity
    [InlineData(new[] { "R_Tank", "", "" }, false)]
    [InlineData(new[] { "Category 1:1:2:1" }, false)] // a country, not *: not a label the export writes
    public void IsGroupRow_KnowsTheExportsGroupRows(string[] fields, bool isGroupRow)
    {
        Assert.Equal(isGroupRow, SisoGroup.IsGroupRow(fields));
    }
}
