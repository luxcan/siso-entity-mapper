namespace SisoEntityMapper.Core.Tests;

public class SisoFieldNamesTests
{
    [Fact]
    public void DomainName_UsesTheTableForTheKind()
    {
        var names = new SisoFieldNames(
            new Dictionary<int, string> { [1] = "Platform", [2] = "Munition" },
            [
                new SisoDomainNames(new HashSet<int> { 1, 3 }, new Dictionary<int, string> { [1] = "Land", [2] = "Air" }),
                new SisoDomainNames(new HashSet<int> { 2 }, new Dictionary<int, string> { [1] = "Anti-Air" }),
            ],
            new Dictionary<int, string> { [225] = "United States of America (USA)" });

        Assert.Equal(("Land", "Anti-Air", null), (names.DomainName(1, 1), names.DomainName(2, 1), names.DomainName(6, 1)));
        Assert.Equal(("Platform", "United States of America (USA)"), (names.KindName(1), names.CountryName(225)));
        Assert.Null(names.CountryName(9999));
        Assert.True(SisoFieldNames.Empty.IsEmpty);
        Assert.False(names.IsEmpty);
    }

    [Theory]
    [InlineData("1:1:225:1:1:0:0", true, SisoStatus.Deprecated)] // the type itself wins
    [InlineData("1:1:263:1:1:0:0", false, SisoStatus.CountryDeprecated)]
    [InlineData("6:5:225:1:0:0:0", false, SisoStatus.DomainDeprecated)]
    [InlineData("1:5:263:1:0:0:0", false, SisoStatus.CountryDeprecated)] // Domain 5 is only deprecated for Kind 6
    [InlineData("1:1:225:1:1:0:0", false, SisoStatus.Current)]
    public void StatusOf_SaysWhatSisoHasDeprecated(string code, bool typeDeprecated, SisoStatus expected)
    {
        var names = new SisoFieldNames(
            new Dictionary<int, string> { [1] = "Platform", [6] = "Supply" },
            [new SisoDomainNames(new HashSet<int> { 6 }, new Dictionary<int, string> { [5] = "Class 5 - Ammunition" }, new HashSet<int> { 5 })],
            new Dictionary<int, string> { [225] = "USA", [263] = "Baker Island (United States)" },
            deprecatedCountries: new HashSet<int> { 263 });

        Assert.Equal(expected, names.StatusOf(SisoEntityType.Parse(code), typeDeprecated));
    }

    [Theory]
    [InlineData("ABC › ABC kid", "ABC kid")]
    [InlineData("  Trainer ", "Trainer")]
    [InlineData("A › B › C", "C")]
    public void ACustomEntry_KeepsOnlyItsOwnName(string typed, string stored)
    {
        var workbook = new Workbook();
        SisoEntityType code = SisoEntityType.Parse("1:1:0:80:0:0:0");

        workbook.AddCustomEntry(code, typed);
        Assert.Equal(stored, workbook.SisoList.FindCustom(code)!.Name);

        workbook.RenameCustomEntry(code, "X › " + typed);
        Assert.Equal(stored, workbook.SisoList.FindCustom(code)!.Name);
    }

    [Fact]
    public void ACustomNameThatIsOnlyAPath_IsRefused()
    {
        Assert.Throws<DomainRuleException>(() => new Workbook().AddCustomEntry(SisoEntityType.Parse("1:1:0:80:0:0:0"), "ABC › "));
    }

    [Fact]
    public void Workbook_FindsWhoUsesACode_SeveralInOneSystemIncluded()
    {
        var sample = new SampleWorkbook();
        SisoEntityType fighter = SisoEntityType.Parse("1:2:222:1:3:0:0");

        Assert.Equal(
            ["System A · Fighter_RedA", "System B · Fighter_Gen4_A", "System B · Fighter_Gen4_A_Late", "System C · AIR_FTR_01", "System D · mdl_fighter_a"],
            sample.Workbook.EntitiesMappedTo(fighter).Select(u => $"{u.System.Name} · {u.Entity.Name}"));
    }
}
