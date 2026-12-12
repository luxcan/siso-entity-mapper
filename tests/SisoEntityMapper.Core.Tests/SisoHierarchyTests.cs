namespace SisoEntityMapper.Core.Tests;

public class SisoHierarchyTests
{
    private readonly SisoEntityList _list = ListOf(
        ("1:1:0:80:0:0:0", "Motorcycle"),
        ("1:1:0:80:2:0:0", "Motorcycle › Generic Sport/Street (Mid-Size)"),
        ("1:1:0:80:3:0:0", "Motorcycle › Generic Cruiser (Large)"),
        ("1:1:0:80:3:1:0", "Motorcycle › Generic Cruiser (Large) › Touring"),
        ("1:1:0:80:4:0:7", "Motorcycle › Dirt Bike Extra"),
        ("1:1:0:81:0:0:0", "Car"));

    [Fact]
    public void AncestorCodes_ClearTheDeepestSetFieldEachStep_DownToSubcategory()
    {
        Assert.Equal(["1:1:0:80:2:0:0", "1:1:0:80:0:0:0"], SisoHierarchy.AncestorCodes(Code("1:1:0:80:2:7:0")).Select(c => c.ToString()));
        Assert.Empty(SisoHierarchy.AncestorCodes(Code("1:1:0:80:0:0:0"))); // a category is a root: 0 in Domain or Country is "Other"
    }

    [Fact]
    public void AnEntryAtKindOrDomainLevel_IsNobodysParent()
    {
        SisoEntityList list = ListOf(("1:0:0:0:0:0:0", "orange"), ("1:1:0:0:0:0:0", "ABC kid"), ("1:1:0:80:0:0:0", "Motorcycle"), ("1:2:225:1:0:0:0", "Fighter"));

        Assert.Null(SisoHierarchy.Parent(list, Code("1:1:0:80:0:0:0")));
        Assert.Null(SisoHierarchy.Parent(list, Code("1:2:225:1:0:0:0")));
        Assert.Empty(SisoHierarchy.Children(list, Code("1:0:0:0:0:0:0")));
    }

    [Fact]
    public void Roots_AreTheTopLevelEntriesOfTheSameKindDomainAndCountry()
    {
        Assert.Equal(["1:1:0:80:0:0:0", "1:1:0:81:0:0:0"],
            SisoHierarchy.Roots(_list, Code("1:1:0:81:0:0:0")).Select(e => e.Code.ToString()));
    }

    [Fact]
    public void Parent_IsTheNearestEntryAbove_SkippingCodesNotInTheList()
    {
        Assert.Equal("Motorcycle", SisoHierarchy.Parent(_list, Code("1:1:0:80:2:0:0"))!.Name);
        Assert.Equal("Motorcycle", SisoHierarchy.Parent(_list, Code("1:1:0:80:4:0:7"))!.Name); // 1:1:0:80:4:0:0 is not listed
        Assert.Null(SisoHierarchy.Parent(_list, Code("1:1:0:80:0:0:0")));
    }

    [Fact]
    public void Ancestors_AreTopFirst()
    {
        Assert.Equal(["Motorcycle", "Motorcycle › Generic Cruiser (Large)"],
            SisoHierarchy.Ancestors(_list, Code("1:1:0:80:3:1:0")).Select(e => e.Name));
    }

    [Fact]
    public void Children_AreTheEntriesWhoseParentItIs()
    {
        Assert.Equal(["1:1:0:80:2:0:0", "1:1:0:80:3:0:0", "1:1:0:80:4:0:7"],
            SisoHierarchy.Children(_list, Code("1:1:0:80:0:0:0")).Select(e => e.Code.ToString()));
        Assert.Equal(["1:1:0:80:3:1:0"], SisoHierarchy.Children(_list, Code("1:1:0:80:3:0:0")).Select(e => e.Code.ToString()));
        Assert.Empty(SisoHierarchy.Children(_list, Code("1:1:0:81:0:0:0")));
    }

    [Fact]
    public void PathOf_GivesImportedNamesAsTheyAre_AndPutsCustomOnesUnderTheirParent()
    {
        var workbook = new Workbook();
        workbook.ReplaceImported([new SisoEntry(Code("1:1:0:80:2:0:0"), "Motorcycle › Generic Sport/Street (Mid-Size)", SisoSource.Imported)], "v");
        workbook.AddCustomEntry(Code("1:1:0:80:2:0:200"), "Trainer");
        workbook.AddCustomEntry(Code("1:1:0:80:2:1:201"), "Trainer Mk 2");
        SisoEntityList list = workbook.SisoList;

        Assert.Equal("Motorcycle › Generic Sport/Street (Mid-Size) › Trainer", SisoHierarchy.PathOf(list, list.FindCustom(Code("1:1:0:80:2:0:200"))!));
        Assert.Equal("Motorcycle › Generic Sport/Street (Mid-Size) › Trainer Mk 2", SisoHierarchy.PathOf(list, list.FindCustom(Code("1:1:0:80:2:1:201"))!));
    }

    private static SisoEntityType Code(string text) => SisoEntityType.Parse(text);

    private static SisoEntityList ListOf(params (string Code, string Name)[] entries)
    {
        var workbook = new Workbook();
        workbook.ReplaceImported(entries.Select(e => new SisoEntry(Code(e.Code), e.Name, SisoSource.Imported)), "test");
        return workbook.SisoList;
    }
}
