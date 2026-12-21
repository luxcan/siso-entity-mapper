using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// The Filters panels and the search on all three sheets, with <see cref="FilterWorkbook"/>: every filter combines
/// with AND (with the search too), each field's choices follow the ones to its left, chips and Clear All undo exactly
/// what they say, and an edit never takes a filter away.
/// </summary>
public sealed class FilterTests
{
    private readonly FilterWorkbook _data = new();
    private readonly FakeSheetHost _host;

    public FilterTests()
    {
        _host = new FakeSheetHost(_data.Workbook);
    }

    // ---- System sheet ----

    [Fact]
    public void System_EveryFilterAndTheSearch_CombineWithAnd()
    {
        SystemSheetViewModel sheet = Alpha();

        sheet.SetFilterCommand.Execute(TagFilter.Tagged);
        Assert.Equal(["T80_A", "T80_B", "Abrams_A", "SU27_A", "F15.A", "Hydra_A", "AFV_Old", "Trainer_A"], Shown(sheet));

        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 1;
        Assert.Equal(["T80_A", "T80_B", "Abrams_A", "AFV_Old", "Trainer_A"], Shown(sheet));

        sheet.SetStatusCommand.Execute(StatusFilter.Current);
        Assert.Equal(["T80_A", "T80_B", "Abrams_A", "Trainer_A"], Shown(sheet));

        sheet.CodeFilter.CountryFilter = 222;
        Assert.Equal(["T80_A", "T80_B", "Trainer_A"], Shown(sheet));

        sheet.SearchText = "t80";
        Assert.Equal(["T80_A", "T80_B"], Shown(sheet));
        Assert.Equal("2 of 10", sheet.ShownCountText);
        Assert.Equal(5, sheet.ActiveFilterCount); // the search has its own box, not a chip
        Assert.Equal(
            ["SISO Tag: Tagged", "SISO Status: Current", "Kind: 1 Platform", "Domain: 1 Land", "Country: 222 Russia (RUS)"],
            sheet.ActiveFilters.Select(c => c.Text));
    }

    [Fact]
    public void System_EachChipRemovesOnlyItsOwnFilter()
    {
        SystemSheetViewModel sheet = Alpha();
        sheet.SetFilterCommand.Execute(TagFilter.Tagged);
        sheet.SetStatusCommand.Execute(StatusFilter.Deprecated);
        Assert.Equal(["Hydra_A", "AFV_Old"], Shown(sheet));

        Chip(sheet, "SISO Status: Deprecated").Remove.Execute(null);

        Assert.Equal((TagFilter.Tagged, StatusFilter.All), (sheet.Filter, sheet.StatusFilter));
        Assert.Equal(8, Shown(sheet).Count);
        Assert.Equal(["SISO Tag: Tagged"], sheet.ActiveFilters.Select(c => c.Text));
    }

    [Fact]
    public void System_ClearAll_ResetsEveryFilterAndTheSearch()
    {
        SystemSheetViewModel sheet = Alpha();
        sheet.SetFilterCommand.Execute(TagFilter.NotTagged);
        sheet.SetStatusCommand.Execute(StatusFilter.Current);
        sheet.CodeFilter.KindFilter = 1;
        sheet.SearchText = "zzz";
        Assert.Empty(Shown(sheet));

        sheet.ClearAllFiltersCommand.Execute(null);

        Assert.Equal(10, Shown(sheet).Count);
        Assert.Equal((TagFilter.All, StatusFilter.All, SisoCodeFilterViewModel.AnyValue, string.Empty),
            (sheet.Filter, sheet.StatusFilter, sheet.CodeFilter.KindFilter, sheet.SearchText));
        Assert.Equal((0, false), (sheet.ActiveFilterCount, sheet.IsFiltered));
        Assert.False(sheet.ClearAllFiltersCommand.CanExecute(null));
    }

    [Fact]
    public void System_RowsWithoutASisoType_ShowOnlyWhileNoCodeIsChosen()
    {
        SystemSheetViewModel sheet = Alpha();
        Assert.Contains("Unmapped_A", Shown(sheet));

        sheet.CodeFilter.KindFilter = 1;

        Assert.DoesNotContain("Unmapped_A", Shown(sheet));
        Assert.Contains("Bad_A", Shown(sheet)); // a code not in the list still has a Kind
    }

    [Fact]
    public void System_StatusAndTag_Filters()
    {
        SystemSheetViewModel sheet = Alpha();

        sheet.SetStatusCommand.Execute(StatusFilter.Current); // a row needs a SISO type in the list to have a status
        Assert.Equal(["T80_A", "T80_B", "Abrams_A", "SU27_A", "F15.A", "Trainer_A"], Shown(sheet));

        sheet.SetStatusCommand.Execute(StatusFilter.Deprecated); // the entry itself, or its country
        Assert.Equal(["Hydra_A", "AFV_Old"], Shown(sheet));

        sheet.SetStatusCommand.Execute(StatusFilter.All);
        sheet.SetFilterCommand.Execute(TagFilter.NotTagged); // not mapped, or not in the list
        Assert.Equal(["Unmapped_A", "Bad_A"], Shown(sheet));
        Assert.Equal(("All (10)", "Tagged (8)", "Not Tagged (2)"), (sheet.AllLabel, sheet.TaggedLabel, sheet.NotTaggedLabel));
        Assert.Equal(("Current (6)", "Deprecated (2)"), (sheet.CurrentLabel, sheet.DeprecatedLabel));
    }

    [Theory]
    [InlineData("f15.a", "F15.A")]                       // an entity name with a dot
    [InlineData("mk.2", "F15.A")]                        // a SISO name with a dot
    [InlineData("1.2.225", "F15.A")]                     // a code typed with dots
    [InlineData("01:2:225", "F15.A")]                    // a code with leading zeros
    [InlineData("10:002:001", "F15.A")]                  // an entity type with leading zeros
    [InlineData("hydra", "Hydra_A")]                     // part of a SISO name
    public void System_Search_FindsNamesTypesAndCodes(string search, string expected)
    {
        SystemSheetViewModel sheet = Alpha();

        sheet.SearchText = search;

        Assert.Equal([expected], Shown(sheet));
    }

    [Fact]
    public void System_AnEditDoesNotTakeAFilterAway_TheEditedRowStaysUntilLeft()
    {
        SystemSheetViewModel sheet = Alpha();
        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 1;
        sheet.CodeFilter.CountryFilter = 225;
        Assert.Equal(["Abrams_A"], Shown(sheet));
        EntityRowViewModel abrams = Row(sheet, "Abrams_A");
        sheet.OnCurrentCellChanged(abrams, sheet.SisoTypeColumn);

        abrams.SisoText = "1:1:222:1:2:0:0"; // no row is from the USA now

        Assert.Equal(225, sheet.CodeFilter.CountryFilter);
        Assert.Contains("Country: 225 United States of America (USA)", sheet.ActiveFilters.Select(c => c.Text));
        Assert.Contains(sheet.CodeFilter.CountryOptions, o => o.Value == 225 && o.Text.EndsWith("(0)", StringComparison.Ordinal));
        Assert.Equal(["Abrams_A"], Shown(sheet)); // still being edited

        sheet.OnCurrentCellChanged(null, 0); // on to the add-row: the only row left to select

        Assert.Empty(Shown(sheet));
        Assert.Equal("0 of 10", sheet.ShownCountText);
    }

    [Fact]
    public void System_ASearchThatHidesTheCurrentCell_EmptiesTheNameBoxAndFormulaBar()
    {
        SystemSheetViewModel sheet = Alpha();
        EntityRowViewModel tank = Row(sheet, "T80_A");
        sheet.OnCurrentCellChanged(tank, 1);
        Assert.Equal(("Row 1 · Entity Type", "10:001:045:001:001:000:000"), (sheet.NameBox, sheet.CellValue));

        sheet.SearchText = "su27"; // T80_A no longer shows

        Assert.Equal((string.Empty, string.Empty, null), (sheet.NameBox, sheet.CellValue, sheet.CurrentItem));
    }

    [Fact]
    public void System_ASearchThatStillShowsTheCurrentCell_KeepsIt()
    {
        SystemSheetViewModel sheet = Alpha();
        EntityRowViewModel tank = Row(sheet, "T80_A");
        sheet.OnCurrentCellChanged(tank, 1);

        sheet.SearchText = "t80";

        Assert.Equal(("Row 1 · Entity Type", tank), (sheet.NameBox, sheet.CurrentItem));
    }

    [Fact]
    public void SisoList_AFilterThatHidesTheCurrentCell_EmptiesTheNameBoxAndFormulaBar()
    {
        var sheet = new SisoListSheetViewModel(_host);
        sheet.OnCurrentCellChanged(sheet.Rows[0], 1);
        Assert.NotEqual(string.Empty, sheet.NameBox);

        sheet.SearchText = "no entry is called this";

        Assert.Equal((string.Empty, string.Empty, null), (sheet.NameBox, sheet.CellValue, sheet.CurrentItem));
    }

    [Fact]
    public void Mapping_AFilterThatHidesTheCurrentCell_EmptiesTheNameBoxAndFormulaBar()
    {
        var sheet = new SisoMappingSheetViewModel(_host);
        sheet.OnCurrentCellChanged(sheet.Rows[0], 0);
        Assert.NotEqual(string.Empty, sheet.NameBox);

        sheet.SearchText = "no entry is called this";

        Assert.Equal((string.Empty, string.Empty, null), (sheet.NameBox, sheet.CellValue, sheet.CurrentItem));
    }

    [Fact]
    public void System_AKeptChoiceThatNoRowHasAnyMore_StaysInValueOrder()
    {
        SystemSheetViewModel sheet = Alpha();
        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.CountryFilter = 82;
        EntityRowViewModel hydra = Row(sheet, "Hydra_A");
        sheet.OnCurrentCellChanged(hydra, sheet.SisoTypeColumn);

        hydra.SisoText = "1:3:225:6:1:0:0"; // the only Greek row is now American

        Assert.Equal([-1, 9, 82, 222, 225], sheet.CodeFilter.CountryOptions.Select(o => o.Value));
        Assert.EndsWith("(0)", sheet.CodeFilter.CountryOptions.Single(o => o.Value == 82).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void System_ASelectedRowFollowsANewFilter()
    {
        SystemSheetViewModel sheet = Alpha();
        sheet.OnCurrentCellChanged(Row(sheet, "SU27_A"), 0);

        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 1;

        Assert.DoesNotContain("SU27_A", Shown(sheet));
    }

    // ---- The code filter's choices ----

    [Fact]
    public void CodeFilter_EachFieldListsOnlyWhatIsUnderTheOnesToItsLeft_WithCounts()
    {
        SisoCodeFilterViewModel filter = Alpha().CodeFilter;
        Assert.Equal((false, false), (filter.IsDomainFilterEnabled, filter.IsCategoryFilterEnabled));
        Assert.Equal(["All Kinds", "1 Platform (9)"], filter.KindOptions.Select(o => o.Text));

        filter.KindFilter = 1;
        Assert.True(filter.IsDomainFilterEnabled);
        Assert.Equal(["All Domains", "1 Land (5)", "2 Air (2)", "3 Surface (1)", "9 (1)"], filter.DomainOptions.Select(o => o.Text));
        Assert.Equal([-1, 9, 82, 222, 225], filter.CountryOptions.Select(o => o.Value));

        filter.DomainFilter = 1;
        Assert.Equal(["All Countries", "222 Russia (RUS) (4)", "225 United States of America (USA) (1)"], filter.CountryOptions.Select(o => o.Text));
        Assert.False(filter.IsCategoryFilterEnabled);

        filter.CountryFilter = 222;
        Assert.True(filter.IsCategoryFilterEnabled);
        Assert.Equal(["All Categories", "1 Tank (3)", "2 Armored Fighting Vehicle (1)"], filter.CategoryOptions.Select(o => o.Text));
    }

    [Fact]
    public void CodeFilter_ANewKind_DropsTheChoicesNotUnderIt()
    {
        SystemSheetViewModel sheet = Bravo();
        SisoCodeFilterViewModel filter = sheet.CodeFilter;
        filter.KindFilter = 1;
        filter.DomainFilter = 1;
        filter.CountryFilter = 222;
        filter.CategoryFilter = 1;
        Assert.Equal(["T80_Bravo"], Shown(sheet));

        filter.KindFilter = 2;

        Assert.Equal((2, SisoCodeFilterViewModel.AnyValue, 222, SisoCodeFilterViewModel.AnyValue),
            (filter.KindFilter, filter.DomainFilter, filter.CountryFilter, filter.CategoryFilter));
        Assert.Equal(["R73_B"], Shown(sheet));
        Assert.Equal(["Kind: 2 Munition", "Country: 222 Russia (RUS)"], sheet.ActiveFilters.Select(c => c.Text));
    }

    [Fact]
    public void CodeFilter_RemovingTheKindChip_AlsoClearsDomainAndCategory()
    {
        SystemSheetViewModel sheet = Alpha();
        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 1;
        sheet.CodeFilter.CountryFilter = 222;
        sheet.CodeFilter.CategoryFilter = 2;
        Assert.Equal(["AFV_Old"], Shown(sheet));

        Chip(sheet, "Kind: 1 Platform").Remove.Execute(null);

        Assert.Equal(["Country: 222 Russia (RUS)"], sheet.ActiveFilters.Select(c => c.Text));
        Assert.Equal(["T80_A", "T80_B", "SU27_A", "AFV_Old", "Trainer_A"], Shown(sheet));
    }

    // ---- SISO Entity List ----

    [Fact]
    public void List_SourceUsageStatusCodeAndSearch_CombineWithAnd()
    {
        var sheet = new SisoListSheetViewModel(_host);
        Assert.Equal(18, ListShown(sheet).Count);

        sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        Assert.Equal([FilterWorkbook.TankTrainer, FilterWorkbook.F15Trainer], ListShown(sheet));

        sheet.SetUsageCommand.Execute(UsageFilter.Used);
        Assert.Equal([FilterWorkbook.TankTrainer], ListShown(sheet));

        sheet.SetSourceCommand.Execute(SourceFilter.Imported);
        sheet.SetUsageCommand.Execute(UsageFilter.NotUsed);
        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 1;
        sheet.CodeFilter.CountryFilter = 222;
        Assert.Equal(["1:1:222:1:0:0:0", "1:1:222:1:2:0:0"], ListShown(sheet));

        sheet.SearchText = "t-90";
        Assert.Equal(["1:1:222:1:2:0:0"], ListShown(sheet));
        Assert.Equal(5, sheet.ActiveFilterCount);

        sheet.ClearAllFiltersCommand.Execute(null);
        Assert.Equal(18, ListShown(sheet).Count);
        Assert.Equal((SourceFilter.All, UsageFilter.All, false), (sheet.Source, sheet.Usage, sheet.IsFiltered));
    }

    [Fact]
    public void List_Status_DeprecatedEntries_AndThoseOfADeprecatedCountryDomainOrKind()
    {
        var sheet = new SisoListSheetViewModel(_host);

        sheet.SetStatusCommand.Execute(StatusFilter.Deprecated);

        Assert.Equal([FilterWorkbook.OldAfv, "1:3:82:6:0:0:0", FilterWorkbook.Hydra, FilterWorkbook.Kilo, FilterWorkbook.OldEnvironmental], ListShown(sheet));
        Assert.Equal(
            ["Deprecated", "Country Deprecated", "Country Deprecated", "Domain Deprecated", "Kind Deprecated"],
            sheet.RowsView.OfType<SisoEntryRowViewModel>().Select(r => r.StatusText));
    }

    [Theory]
    [InlineData("mk.2", 2)]       // the F-15 Mk.2 and the custom entry under it
    [InlineData("1.2.225", 3)]    // a code prefix typed with dots: 1:2:225:1:0:0:0, the F-15 and its custom entry
    [InlineData("russia", 0)]     // country names are not part of the SISO name
    public void List_Search(string search, int count)
    {
        var sheet = new SisoListSheetViewModel(_host);

        sheet.SearchText = search;

        Assert.Equal(count, ListShown(sheet).Count);
    }

    // ---- SISO Mapping ----

    [Fact]
    public void Mapping_SourceStatusCoverageCodeAndSearch_CombineWithAnd()
    {
        var sheet = new SisoMappingSheetViewModel(_host);
        Assert.Equal(12, MappingShown(sheet).Count);
        Assert.Equal("12 SISO types in use · 2 in every system · 10 missing in some", sheet.StatusText);

        sheet.SetCoverageCommand.Execute(CoverageFilter.InEverySystem);
        Assert.Equal([FilterWorkbook.Tank, FilterWorkbook.Abrams], MappingShown(sheet));

        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 1;
        sheet.CodeFilter.CountryFilter = 225;
        Assert.Equal([FilterWorkbook.Abrams], MappingShown(sheet));

        sheet.SetCoverageCommand.Execute(CoverageFilter.MissingInSome);
        Assert.Empty(MappingShown(sheet));

        sheet.ClearAllFiltersCommand.Execute(null);
        sheet.SetCoverageCommand.Execute(CoverageFilter.MissingInSome);
        sheet.SetStatusCommand.Execute(StatusFilter.Deprecated);
        Assert.Equal([FilterWorkbook.OldAfv, FilterWorkbook.Hydra, FilterWorkbook.Kilo, FilterWorkbook.OldEnvironmental], MappingShown(sheet));
        Assert.Equal("4 SISO types in use · 0 in every system · 4 missing in some", sheet.StatusText);

        sheet.SetStatusCommand.Execute(StatusFilter.All);
        sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        Assert.Equal([FilterWorkbook.TankTrainer], MappingShown(sheet));
    }

    [Fact]
    public void Mapping_StatusCurrent_LeavesOutCodesNotInTheList_SourceImportedToo()
    {
        var sheet = new SisoMappingSheetViewModel(_host);

        sheet.SetStatusCommand.Execute(StatusFilter.Current);
        Assert.DoesNotContain(FilterWorkbook.Unknown, MappingShown(sheet));

        sheet.SetStatusCommand.Execute(StatusFilter.All);
        sheet.SetSourceCommand.Execute(SourceFilter.Imported);
        Assert.DoesNotContain(FilterWorkbook.Unknown, MappingShown(sheet));
        Assert.Equal(10, MappingShown(sheet).Count);
    }

    [Theory]
    [InlineData("t80_bravo", FilterWorkbook.Tank)]   // an entity of another system
    [InlineData("f15.a", FilterWorkbook.F15)]        // an entity name with a dot
    [InlineData("mk.2", FilterWorkbook.F15)]         // a SISO name with a dot (the custom one under it is unused)
    [InlineData("3:1", FilterWorkbook.Rifleman)]     // a code prefix ("3" alone also finds "R-73" by name)
    public void Mapping_Search(string search, string expected)
    {
        var sheet = new SisoMappingSheetViewModel(_host);

        sheet.SearchText = search;

        Assert.Equal([expected], MappingShown(sheet));
    }

    // ---- Helpers ----

    private SystemSheetViewModel Alpha() => new(_host, _data.Alpha) { IsGrouped = false }; // sheet order: these test the filters

    private SystemSheetViewModel Bravo() => new(_host, _data.Bravo) { IsGrouped = false };

    private static List<string> Shown(SystemSheetViewModel sheet) =>
        sheet.RowsView.OfType<EntityRowViewModel>().Where(r => !r.IsPending).Select(r => r.Name).ToList();

    private static EntityRowViewModel Row(SystemSheetViewModel sheet, string name) => sheet.Rows.Single(r => r.Name == name);

    private static List<string> ListShown(SisoListSheetViewModel sheet) =>
        sheet.RowsView.OfType<SisoEntryRowViewModel>().Where(r => r.Entry is not null).Select(r => r.Entry!.Code.ToString()).ToList();

    private static List<string> MappingShown(SisoMappingSheetViewModel sheet) =>
        sheet.RowsView.Cast<MappingRowViewModel>().Select(r => r.CodeText).ToList();

    private static FilterChipViewModel Chip(SheetViewModel sheet, string text) => sheet.ActiveFilters.Single(c => c.Text == text);
}
