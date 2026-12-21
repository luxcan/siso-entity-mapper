using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

public sealed class SisoMappingSheetViewModelTests
{
    private const int SystemA = 0;
    private const int SystemB = 1;

    private readonly SampleWorkbook _sample = new();
    private readonly FakeSheetHost _host;
    private readonly SisoMappingSheetViewModel _sheet;

    public SisoMappingSheetViewModelTests()
    {
        _host = new FakeSheetHost(_sample.Workbook);
        _sheet = new SisoMappingSheetViewModel(_host);
    }

    [Fact]
    public void Rows_AreTheTypesInUse_ByCode_WithSourceStatusAndCoverage()
    {
        Assert.Equal(10, _sheet.Rows.Count);
        Assert.Equal(1, _sheet.Rows[0].SheetRow);

        MappingRowViewModel tank = Row("1:1:222:1:1:0:0");
        Assert.Equal(("Main Battle Tank", "Imported", "Current", "3 of 4", true), (tank.NameText, tank.SourceText, tank.StatusText, tank.CoverageText, tank.IsMissingInSome));
        MappingRowViewModel fighter = Row("1:2:222:1:3:0:0");
        Assert.Equal(("4 of 4", false), (fighter.CoverageText, fighter.IsMissingInSome));
        MappingRowViewModel trainer = Row("1:2:222:1:3:0:200");
        Assert.Equal(("Custom", true), (trainer.SourceText, trainer.IsCustom));
    }

    [Fact]
    public void ASystemCell_ListsEveryEntityThatMapsToTheType_WithItsOwnEntityType()
    {
        MappingRowViewModel fighter = Row("1:2:222:1:3:0:0");

        Assert.Equal(
            [("Fighter_Gen4_A", "20:110:007:003:000:000:000"), ("Fighter_Gen4_A_Late", "20:110:007:003:001:000:000")],
            fighter.Entities[SystemB].Select(e => (e.Name, e.EntityTypeText)));
        Assert.Equal("Fighter_Gen4_A, Fighter_Gen4_A_Late", _sheet.CellText(fighter, SisoMappingSheetViewModel.FirstSystemColumn + SystemB));
        Assert.Empty(Row("1:2:222:21:1:0:0").Entities[SystemA]);
        Assert.Equal("System B", _sheet.ColumnName(SisoMappingSheetViewModel.FirstSystemColumn + SystemB));
    }

    [Fact]
    public void ClickingAnEntity_OpensItsRowOnTheSystemSheet()
    {
        Row("1:2:222:1:3:0:0").Entities[SystemB][1].RevealCommand.Execute(null);

        Assert.Equal((_sample.System("System B").Id, _sample.Entity("System B", "Fighter_Gen4_A_Late").Id), _host.RevealedEntity);
    }

    [Fact]
    public void ACodeNotInTheList_SaysSo()
    {
        _sample.Workbook.SetEntitySiso(_sample.System("System B").Id, _sample.Entity("System B", "Truck_Cargo_B").Id, "1:9:9:9:9:9:9");

        MappingRowViewModel unknown = new SisoMappingSheetViewModel(_host).Rows.Single(r => r.CodeText == "1:9:9:9:9:9:9");

        Assert.Equal(("Not in SISO Entity List", string.Empty, string.Empty, true), (unknown.NameText, unknown.SourceText, unknown.StatusText, unknown.IsUnknown));
    }

    [Fact]
    public void TheStatusBar_CountsTheRowsShown()
    {
        Assert.Equal("10 SISO types in use · 3 in every system · 7 missing in some", _sheet.StatusText);

        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);

        Assert.Equal("2 SISO types in use · 0 in every system · 2 missing in some", _sheet.StatusText);
    }

    [Fact]
    public void Filters_BySourceStatusCoverageAndCode_WithChips()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string>(), [], new Dictionary<int, string>(), deprecatedCountries: new HashSet<int> { 225 }));
        var sheet = new SisoMappingSheetViewModel(_host) { IsGrouped = false }; // code order: this tests the filters
        Assert.Equal(("All (10)", "Imported (8)", "Custom (2)"), (sheet.SourceAllLabel, sheet.ImportedLabel, sheet.CustomLabel));
        Assert.Equal(("Current (9)", "Deprecated (1)"), (sheet.CurrentLabel, sheet.DeprecatedLabel));
        Assert.Equal(("In Every System (3)", "Missing in Some (7)"), (sheet.InEverySystemLabel, sheet.MissingInSomeLabel));

        sheet.SetStatusCommand.Execute(StatusFilter.Deprecated);
        Assert.Equal(["1:2:225:1:2:0:0"], Shown(sheet).Select(r => r.CodeText));

        sheet.SetStatusCommand.Execute(StatusFilter.All);
        sheet.SetCoverageCommand.Execute(CoverageFilter.InEverySystem);
        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 2;
        Assert.Equal(["1:2:222:1:3:0:0", "1:2:222:20:1:0:0", "1:2:225:1:2:0:0"], Shown(sheet).Select(r => r.CodeText));
        Assert.Equal(("3 of 10", 3), (sheet.ShownCountText, sheet.ActiveFilterCount));
        Assert.Contains("Coverage: In Every System", sheet.ActiveFilters.Select(c => c.Text));

        sheet.ActiveFilters.Single(c => c.Text == "Coverage: In Every System").Remove.Execute(null);
        Assert.Equal(CoverageFilter.All, sheet.Coverage);
        sheet.ClearAllFiltersCommand.Execute(null);
        Assert.Equal(10, Shown(sheet).Count);
        Assert.False(sheet.IsFiltered);
    }

    [Fact]
    public void Search_PicksRowsByCodeNameOrEntity()
    {
        _sheet.SearchText = "1.2.222.1";
        Assert.All(Shown(_sheet), r => Assert.StartsWith("1:2:222:1", r.CodeText, StringComparison.Ordinal));
        Assert.Equal($"{Shown(_sheet).Count} of 10", _sheet.SearchCountText);

        _sheet.SearchText = "gen4";
        Assert.Equal(["1:2:222:1:3:0:0", "1:2:225:1:2:0:0"], Shown(_sheet).Select(r => r.CodeText));

        _sheet.ClearSearchCommand.Execute(null);
        Assert.Equal(10, Shown(_sheet).Count);
        Assert.Equal(string.Empty, _sheet.SearchCountText);
    }

    [Fact]
    public void Search_FindsEntityNamesAsTyped_DotsIncluded()
    {
        _sample.Workbook.RenameEntity(_sample.System("System A").Id, _sample.Entity("System A", "Tank_MBT_01").Id, "MBT.01");
        var sheet = new SisoMappingSheetViewModel(_host);

        sheet.SearchText = "mbt.01";

        Assert.Equal(["1:1:222:1:1:0:0"], sheet.RowsView.Cast<MappingRowViewModel>().Select(r => r.CodeText));
    }

    [Fact]
    public void Enter_OnASystemCell_OpensItsFirstEntity_ElsewhereDoesNothing()
    {
        MappingRowViewModel fighter = Row("1:2:222:1:3:0:0");

        _sheet.OnCurrentCellChanged(fighter, SisoMappingSheetViewModel.CodeColumn);
        Assert.False(_sheet.OpenEntityInCurrentCell());

        _sheet.OnCurrentCellChanged(Row("1:2:222:21:1:0:0"), SisoMappingSheetViewModel.FirstSystemColumn + SystemA);
        Assert.False(_sheet.OpenEntityInCurrentCell()); // System A has none
        Assert.Null(_host.RevealedEntity);

        _sheet.OnCurrentCellChanged(fighter, SisoMappingSheetViewModel.FirstSystemColumn + SystemB);
        Assert.True(_sheet.OpenEntityInCurrentCell());
        Assert.Equal(_sample.Entity("System B", "Fighter_Gen4_A").Id, _host.RevealedEntity!.Value.EntityId);
    }

    [Fact]
    public void TheSheetIsReadOnly_PastingChangesNothing()
    {
        MappingRowViewModel fighter = Row("1:2:222:1:3:0:0");

        _sheet.PasteText("Fighter_RedA", [(fighter, SisoMappingSheetViewModel.FirstSystemColumn + SystemB)]);

        Assert.Contains("1 read-only cell was skipped.", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
        Assert.Equal(2, Row("1:2:222:1:3:0:0").Entities[SystemB].Count);
        Assert.Equal(0, _host.Commits);
    }

    [Fact]
    public void NothingMapped_SaysSo()
    {
        Assert.False(_sheet.HasNoMappedTypes);
        Assert.True(new SisoMappingSheetViewModel(new FakeSheetHost(new Workbook())).HasNoMappedTypes);
    }

    [Fact]
    public void TheSelectedRow_IsTheDetailsPanesType()
    {
        MappingRowViewModel tank = Row("1:1:222:1:1:0:0");

        _sheet.OnCurrentCellChanged(tank, SisoMappingSheetViewModel.CodeColumn);

        Assert.Equal(SisoEntityType.Parse("1:1:222:1:1:0:0"), _sheet.CurrentSisoType);
        Assert.Equal("Main Battle Tank", _sheet.CurrentSisoEntry!.Name);
    }

    [Fact]
    public void RefreshingTheRows_ForgetsTheCurrentCell_WhoseRowIsReplaced()
    {
        _sheet.OnCurrentCellChanged(Row("1:2:222:1:3:0:0"), 0);
        Assert.NotEqual(string.Empty, _sheet.NameBox);

        _sheet.RefreshStatuses(); // e.g. once the field names have loaded: every row is new

        Assert.Equal((string.Empty, string.Empty, null), (_sheet.NameBox, _sheet.CellValue, _sheet.CurrentItem));
    }

    private static List<MappingRowViewModel> Shown(SisoMappingSheetViewModel sheet) => sheet.RowsView.Cast<MappingRowViewModel>().ToList();

    private MappingRowViewModel Row(string code) => _sheet.Rows.Single(r => r.CodeText == code);
}
