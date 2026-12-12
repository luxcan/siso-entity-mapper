using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Mapping;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

public sealed class SisoMappingSheetViewModelTests
{
    private const int SystemA = 0;
    private const int SystemB = 1;
    private const int SystemD = 3;

    private readonly SampleWorkbook _sample = new();
    private readonly FakeSheetHost _host;
    private readonly SisoMappingSheetViewModel _sheet;

    public SisoMappingSheetViewModelTests()
    {
        _host = new FakeSheetHost(_sample.Workbook);
        _sheet = new SisoMappingSheetViewModel(_host);
    }

    [Fact]
    public void Rows_AreSectionTypesSectionRules_WithTwoCellsPerSystem()
    {
        Assert.Equal("Mapped Entity Types (Used By At Least One System)", _sheet.Rows[0].CodeText);
        Assert.Equal(10, _sheet.Rows.Count(r => r.Kind == MappingRowKind.Type));
        Assert.Equal("Fallback Rules (Wildcards, Most Specific Wins)", _sheet.Rows[11].CodeText);
        Assert.Equal(["1:2:222:1:*", "1:1:*", "1:*"], _sheet.Rows.Skip(12).Select(r => r.CodeText));
        Assert.All(_sheet.Rows.Where(r => !r.IsSection), r => Assert.Equal(4, r.Cells.Count));
        Assert.Equal(3, _sheet.Rows[1].SheetRow);
    }

    [Fact]
    public void Cells_ShowTheFourKinds()
    {
        MappingRowViewModel fighter = Row("1:2:222:1:3:0:0");
        MappingRowViewModel utilityHelo = Row("1:2:222:21:1:0:0");

        Assert.Equal((MappingKind.Direct, "Fighter_RedA", "01:002:045:010:003:000:000"), Cell(fighter, SystemA));
        Assert.Equal((MappingKind.Override, "Fighter_Gen4_A  (Chosen Of 2)", "20:110:007:003:000:000:000"), Cell(fighter, SystemB));
        Assert.Equal((MappingKind.Fallback, "mdl_placeholder  (rule 1:*)", "99:000:000:000:000:000:000"), Cell(utilityHelo, SystemD));
        Assert.Equal((MappingKind.NotMapped, "Not Mapped", string.Empty), Cell(utilityHelo, SystemA));
    }

    [Fact]
    public void ChoosingAndResetting_SetsAndRemovesTheOverride()
    {
        MappingRowViewModel fighter = Row("1:2:222:1:3:0:0");
        MappingCellViewModel cell = fighter.Cells[SystemB];

        cell.SelectedChoice = cell.Choices.Single(c => c.Name == "Fighter_Gen4_A_Late");
        Assert.Equal("Fighter_Gen4_A_Late  (Chosen Of 2)", cell.DisplayText);

        _sheet.OnCurrentCellChanged(fighter, SisoMappingSheetViewModel.EntityNameColumn(SystemB));
        Assert.True(_sheet.ResetCellCommand.CanExecute(null));
        _sheet.ResetCellCommand.Execute(null);

        Assert.Equal((MappingKind.Direct, "Fighter_Gen4_A  (Collision: 2 Candidates)"), (cell.Kind, cell.DisplayText));
        Assert.True(cell.IsCollision);
        Assert.False(_sheet.ResetCellCommand.CanExecute(null));
        Assert.Equal(2, _host.Commits);
    }

    [Fact]
    public void RuleTarget_IsChosenFromTheSystemsEntities_AndNoneClearsIt()
    {
        MappingRowViewModel rule = Row("1:*");
        MappingCellViewModel a = rule.Cells[SystemA];
        Assert.Equal("(None)", a.SelectedChoice!.Name);

        a.SelectedChoice = a.Choices.Single(c => c.Name == "Tank_MBT_01");

        Assert.Equal("Tank_MBT_01", a.DisplayText);
        Assert.Equal((MappingKind.Fallback, "Tank_MBT_01  (rule 1:*)"), (Row("1:2:222:21:1:0:0").Cells[SystemA].Kind, Row("1:2:222:21:1:0:0").Cells[SystemA].DisplayText));

        a.SelectedChoice = a.Choices[0];
        Assert.Equal(MappingKind.NotMapped, Row("1:2:222:21:1:0:0").Cells[SystemA].Kind);
    }

    [Fact]
    public void SourceFilter_KeepsRuleRows_AndTheStatusCountsVisibleRows()
    {
        Assert.Equal(("All (10)", "Imported (8)", "Custom (2)"), (_sheet.SourceAllLabel, _sheet.ImportedLabel, _sheet.CustomLabel));
        Assert.StartsWith("10 Mapped SISO Types · ", _sheet.StatusText, StringComparison.Ordinal);
        Assert.EndsWith(" · 1 Overridden", _sheet.StatusText, StringComparison.Ordinal);

        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);

        List<MappingRowViewModel> shown = _sheet.RowsView.Cast<MappingRowViewModel>().ToList();
        Assert.Equal(2, shown.Count(r => r.Kind == MappingRowKind.Type));
        Assert.All(shown.Where(r => r.Kind == MappingRowKind.Type), r => Assert.True(r.IsCustom));
        Assert.Equal(3, shown.Count(r => r.IsRule));
        Assert.Equal(2, shown.Count(r => r.IsSection));
        Assert.StartsWith("2 Mapped SISO Types · ", _sheet.StatusText, StringComparison.Ordinal);
        Assert.EndsWith(" · 0 Overridden", _sheet.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void Search_PicksTypeRowsByCodeNameOrWhatASystemCallsThem_AndKeepsSectionsAndRules()
    {
        _sheet.SearchText = "1.2.222.1";
        Assert.All(ShownTypes(), r => Assert.StartsWith("1:2:222:1", r.CodeText, StringComparison.Ordinal));
        Assert.Equal($"{ShownTypes().Count} Of 10", _sheet.SearchCountText);

        _sheet.SearchText = "gen4";
        Assert.Contains(ShownTypes(), r => r.CodeText == "1:2:222:1:3:0:0");
        Assert.All(ShownTypes(), r => Assert.Contains(r.Cells, c => c.DisplayText.Contains("gen4", StringComparison.OrdinalIgnoreCase)));

        List<MappingRowViewModel> shown = _sheet.RowsView.Cast<MappingRowViewModel>().ToList();
        Assert.Equal(2, shown.Count(r => r.IsSection));
        Assert.Equal(3, shown.Count(r => r.IsRule));

        _sheet.ClearSearchCommand.Execute(null);
        Assert.Equal(10, ShownTypes().Count);
        Assert.Equal(string.Empty, _sheet.SearchCountText);
    }

    [Fact]
    public void NothingMapped_SaysSo()
    {
        Assert.False(_sheet.HasNoMappedTypes);
        Assert.True(new SisoMappingSheetViewModel(new FakeSheetHost(new Workbook())).HasNoMappedTypes);
    }

    [Fact]
    public void SourceFilterChosenWhileEditingARow_IsAppliedOnceTheEditEnds()
    {
        _sheet.RowsView.EditItem(_sheet.Rows.First(r => r.Kind == MappingRowKind.Type));

        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        Assert.Equal(10, ShownTypeRows());

        _sheet.RowsView.CommitEdit();
        _sheet.OnRowEditEnded();
        Assert.Equal(2, ShownTypeRows());
    }

    [Fact]
    public void Patterns_MustUseTrailingWildcards_AndBeUnique()
    {
        MappingRowViewModel pending = _sheet.CreatePendingRow();

        pending.CodeText = "1:*:3";
        pending.CodeText = "1:1:*";

        Assert.Equal(2, _host.FakeDialogs.Messages.Count);
        Assert.Contains("Trailing Wildcards Only", _host.FakeDialogs.Messages[0].Message, StringComparison.Ordinal);
        Assert.Equal("A Fallback Rule For 1:1:* Already Exists.", _host.FakeDialogs.Messages[1].Message);
        Assert.Equal(3, _sample.Workbook.FallbackRules.Count);
    }

    [Fact]
    public void AddingAPattern_AddsARuleRowAfterTheEdit()
    {
        MappingRowViewModel pending = _sheet.CreatePendingRow();
        _sheet.Rows.Add(pending);

        pending.CodeText = "1:3:*";
        _sheet.OnRowEditEnded();

        Assert.Equal("1:3:*", _sheet.Rows.Last().CodeText);
        Assert.True(_sheet.Rows.Last().IsRule);
        Assert.DoesNotContain(_sheet.Rows, r => r.Kind == MappingRowKind.Pending);
    }

    [Fact]
    public void DeletingAUsedRule_SaysHowManyCellsItResolvesAndAsksInRed()
    {
        _host.FakeDialogs.Confirmations.Enqueue(true);

        Row("1:*").DeleteCommand.Execute(null);

        (string title, string message, bool isDanger) = Assert.Single(_host.FakeDialogs.ConfirmRequests);
        Assert.Equal("Delete Fallback Rule 1:*?", title);
        Assert.Contains("This Rule Is Used By ", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Used By 0 Cells", message, StringComparison.Ordinal);
        Assert.True(isDanger);
        Assert.Equal(2, _sample.Workbook.FallbackRules.Count);
        Assert.DoesNotContain(_sheet.Rows, r => r.CodeText == "1:*");
    }

    [Fact]
    public void EditableCells_FollowTheRowKind()
    {
        int nameOfB = SisoMappingSheetViewModel.EntityNameColumn(SystemB);
        Assert.True(SisoMappingSheetViewModel.CanEdit(Row("1:2:222:1:3:0:0"), nameOfB));
        Assert.False(SisoMappingSheetViewModel.CanEdit(Row("1:2:222:1:3:0:0"), nameOfB + 1));
        Assert.False(SisoMappingSheetViewModel.CanEdit(Row("1:2:222:1:3:0:0"), SisoMappingSheetViewModel.CodeColumn));
        Assert.True(SisoMappingSheetViewModel.CanEdit(Row("1:*"), SisoMappingSheetViewModel.CodeColumn));
        Assert.True(SisoMappingSheetViewModel.CanEdit(Row("1:*"), SisoMappingSheetViewModel.NameColumn));
        Assert.False(SisoMappingSheetViewModel.CanEdit(_sheet.Rows[0], SisoMappingSheetViewModel.CodeColumn));
    }

    [Fact]
    public void RuleDescription_IsEditable()
    {
        Row("1:1:*").NameText = "Any Land Platform";

        Assert.Equal("Any Land Platform", _sample.Workbook.FallbackRules[1].Description);
    }

    private List<MappingRowViewModel> ShownTypes() =>
        _sheet.RowsView.Cast<MappingRowViewModel>().Where(r => r.Kind == MappingRowKind.Type).ToList();

    private int ShownTypeRows() => _sheet.RowsView.Cast<MappingRowViewModel>().Count(r => r.Kind == MappingRowKind.Type);

    private MappingRowViewModel Row(string code) => _sheet.Rows.Single(r => !r.IsSection && r.CodeText == code);

    private static (MappingKind?, string, string) Cell(MappingRowViewModel row, int system) =>
        (row.Cells[system].Kind, row.Cells[system].DisplayText, row.Cells[system].EntityTypeText);
}
