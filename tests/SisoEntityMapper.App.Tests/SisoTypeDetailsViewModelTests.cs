using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

public class SisoTypeDetailsViewModelTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly FakeNavigator _navigator = new();
    private readonly SisoTypeDetailsViewModel _details;

    public SisoTypeDetailsViewModelTests()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string> { [1] = "Platform" },
            [new SisoDomainNames(new HashSet<int> { 1 }, new Dictionary<int, string> { [2] = "Air" })],
            new Dictionary<int, string> { [222] = "Russia (RUS)" }));
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:0:0:0"), "Fighter");
        _details = new SisoTypeDetailsViewModel(_navigator);
    }

    [Fact]
    public void NothingSelected_ShowsTheHint_AndARowWithoutATypeSaysSo()
    {
        _details.Show(_sample.Workbook, null);

        Assert.False(_details.HasType);
        Assert.Empty(_details.Fields);
        Assert.StartsWith("Select a row", _details.EmptyText, StringComparison.Ordinal);

        _details.Show(_sample.Workbook, null, hasRow: true);
        Assert.Equal("This row has no valid SISO entity type.", _details.EmptyText);

        _details.Show(_sample.Workbook, null, hasRow: true, isUnmapped: true);
        Assert.Equal("This row isn't mapped to a SISO entity type yet. Type one in its SISO Entity Type cell.", _details.EmptyText);
    }

    [Fact]
    public void ATypeNoEntityMapsTo_SaysSo()
    {
        Show("3:1:222:1:1:0:0");

        Assert.Empty(_details.UsedBy);
        Assert.Equal("Not used by any system.", _details.UsedByText);
    }

    [Fact]
    public void ACustomEntrySharingAnImportedCode_ShowsTheCustomOne()
    {
        var workbook = new Workbook();
        SisoEntityType code = SisoEntityType.Parse("1:2:222:1:3:0:0");
        workbook.AddCustomEntry(code, "Mine");
        workbook.ReplaceImported([new SisoEntry(code, "Theirs", SisoSource.Imported)], "v");
        SisoEntry custom = workbook.SisoList.FindCustom(code)!;

        _details.Show(workbook, code, custom, hasRow: true);

        Assert.Equal(("Mine", "Custom", string.Empty), (_details.Title, _details.SourceText, _details.AddedWithText));

        _details.Show(workbook, code, workbook.SisoList.Entries.Single(e => !e.IsCustom), hasRow: true);

        Assert.Equal(("Theirs", "Added with v"), (_details.Title, _details.AddedWithText));
    }

    [Fact]
    public void ADeprecatedType_SaysWhichVersionDeprecatedIt()
    {
        SisoEntityType bomber = SisoEntityType.Parse("1:2:222:3:1:0:0");
        _sample.Workbook.ReplaceImported(
            _sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom).Select(e => e with { IsDeprecated = e.Code == bomber }), "v38");

        Show("1:2:222:3:1:0:0");
        Assert.Equal(("Added with SISO-REF-010 v30", "Deprecated with v38"), (_details.AddedWithText, _details.DeprecatedWithText));

        Show("1:1:222:1:1:0:0");
        Assert.Equal(string.Empty, _details.DeprecatedWithText);
    }

    [Fact]
    public void ATopLevelType_ListsTheOthersInItsKindDomainAndCountry()
    {
        Show("1:2:222:20:1:0:0");

        Assert.StartsWith("Platform › Air › Russia (RUS):", _details.SiblingsText[(_details.SiblingsText.IndexOf(" in ", StringComparison.Ordinal) + 4)..], StringComparison.Ordinal);
        Assert.Contains(_details.Siblings, s => s.Text == "Utility Helicopter");
        Assert.True(_details.Siblings[^1].IsLast);
        Assert.DoesNotContain("more", _details.SiblingsText, StringComparison.Ordinal);
    }

    [Fact]
    public void ADeprecatedCountry_IsTaggedInTheStatusAndTheFieldTable()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string>(), [], new Dictionary<int, string> { [222] = "Russia (RUS)" }, deprecatedCountries: new HashSet<int> { 222 }));

        Show("1:2:222:1:3:0:200");

        Assert.Equal(("Country Deprecated", true), (_details.StatusText, _details.IsDeprecated));
        Assert.Equal("Country 222 (Russia (RUS)) is deprecated in SISO-REF-010.", _details.StatusTip);
        Assert.Equal("Russia (RUS) · deprecated", _details.Fields[2].Meaning);
    }

    [Fact]
    public void CountryZero_ReadsNoCountry()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string> { [1] = "Platform" }, [], new Dictionary<int, string> { [0] = "Other" }));
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:1:0:80:0:0:0"), "Motorcycle");

        Show("1:1:0:80:0:0:0");

        Assert.Equal(["Platform", "No country", "Motorcycle"], _details.Path.Select(p => p.Text));
        Assert.Equal("Other (no country)", _details.Fields[2].Meaning);
    }

    [Fact]
    public void AnImportedType_ShowsItsNameCodeSourceAndPath()
    {
        Show("1:2:222:1:3:0:0");

        Assert.Equal(("Fighter, Type 1", "1:2:222:1:3:0:0", "Imported · SISO-REF-010 v30", "Current"),
            (_details.Title, _details.CodeText, _details.SourceText, _details.StatusText));
        Assert.Equal(["Platform", "Air", "Russia (RUS)", "Fighter", "Fighter, Type 1"], _details.Path.Select(p => p.Text));
        Assert.True(_details.Path[3].IsLink);
        Assert.True(_details.Path[4].IsEmphasis);

        _details.Path[3].Command!.Execute(null);
        Assert.Equal("1:2:222:1:0:0:0 Custom", _navigator.Revealed.Single());
    }

    [Fact]
    public void Fields_SayWhatEachNumberMeans_AndMarkTheOneThatNamesTheType()
    {
        Show("1:2:222:1:3:0:0");

        Assert.Equal(
            ["Kind 1 Platform", "Domain 2 Air", "Country 222 Russia (RUS)", "Category 1 Fighter", "Subcategory 3 Fighter, Type 1", "Specific 0 Not specified", "Extra 0 Not specified"],
            _details.Fields.Select(f => $"{f.Field} {f.Value} {f.Meaning}"));
        Assert.Equal("Subcategory", _details.Fields.Single(f => f.IsNaming).Field);
        Assert.True(_details.Fields[5].IsUnset);
    }

    [Fact]
    public void UsedBy_ListsTheEntities_SeveralInOneSystem_WithLinksToTheirRows()
    {
        Show("1:2:222:1:3:0:0");

        Assert.Equal(["System A · Fighter_RedA", "System B · Fighter_Gen4_A", "System B · Fighter_Gen4_A_Late", "System C · AIR_FTR_01", "System D · mdl_fighter_a"],
            _details.UsedBy.Select(u => u.Text));
        Assert.Equal("5 entities map to it.", _details.UsedByText);

        _details.UsedBy[1].Command!.Execute(null);
        Assert.Equal(_sample.Entity("System B", "Fighter_Gen4_A").Id, _navigator.RevealedEntity!.Value.EntityId);
    }

    [Fact]
    public void Nearby_ListsTheTypesUnderIt_AndTheOthersUnderTheSameParent()
    {
        Show("1:2:222:1:3:0:0");

        Assert.Equal("1 under it:", _details.ChildrenText);
        Assert.Equal(["Fighter, Type 1 (Training Variant)"], _details.Children.Select(c => c.Text));
        Assert.Equal("1 other under Fighter:", _details.SiblingsText);
        Assert.Equal(["Fighter, Type 2"], _details.Siblings.Select(c => c.Text));
    }

    [Fact]
    public void ACustomType_SaysCustom_WithoutAStatus()
    {
        Show("1:2:222:1:3:0:200");

        Assert.Equal(("Custom", string.Empty, "No more specific types under it."), (_details.SourceText, _details.StatusText, _details.ChildrenText));
        Assert.Equal("Extra", _details.Fields.Single(f => f.IsNaming).Field);
    }

    [Fact]
    public void ATypeNotInTheList_StillExplainsItsFields()
    {
        Show("1:2:222:1:9:0:0");

        Assert.False(_details.IsInList);
        Assert.Equal(("Unknown SISO Entity Type", "Not in SISO Entity List"), (_details.Title, _details.SourceText));
        Assert.Equal("Not in the list", _details.Fields[4].Meaning);
        Assert.Equal("Fighter", _details.Fields[3].Meaning);
    }

    [Fact]
    public void WithoutFieldNames_KindDomainAndCountrySaySo()
    {
        var workbook = new SampleWorkbook().Workbook;
        _details.Show(workbook, SisoEntityType.Parse("1:2:222:1:3:0:0"));

        Assert.Equal("No name in SISO-REF-010", _details.Fields[0].Meaning);
        Assert.Equal("Fighter, Type 1", _details.Path[0].Text);
    }

    [Fact]
    public void Refresh_PicksUpARename()
    {
        Show("1:2:222:1:3:0:200");
        _sample.Workbook.RenameCustomEntry(SisoEntityType.Parse("1:2:222:1:3:0:200"), "Trainer");

        _details.Refresh();

        Assert.Equal("Trainer", _details.Title);
    }

    [Fact]
    public void CopyCode_CopiesTheCode()
    {
        Show("1:2:222:1:3:0:0");

        _details.CopyCodeCommand.Execute(null);

        Assert.Equal("1:2:222:1:3:0:0", _navigator.Copied);
    }

    private void Show(string code) => _details.Show(_sample.Workbook, SisoEntityType.Parse(code));

    private sealed class FakeNavigator : ISisoTypeNavigator
    {
        public List<string> Revealed { get; } = [];

        public (long SystemId, long EntityId)? RevealedEntity { get; private set; }

        public string? Copied { get; private set; }

        public void RevealSisoEntry(SisoEntry entry) => Revealed.Add($"{entry.Code} {entry.Source}");

        public void RevealEntity(long systemId, long entityId) => RevealedEntity = (systemId, entityId);

        public bool CopyText(string text)
        {
            Copied = text;
            return true;
        }
    }
}
