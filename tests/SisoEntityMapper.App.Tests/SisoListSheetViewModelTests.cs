using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

public sealed class SisoListSheetViewModelTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly FakeSheetHost _host;
    private readonly SisoListSheetViewModel _sheet;

    public SisoListSheetViewModelTests()
    {
        _host = new FakeSheetHost(_sample.Workbook);
        _sheet = new SisoListSheetViewModel(_host);
    }

    [Fact]
    public void Rows_AreSortedByCode_WithCustomVariantsUnderTheirSisoEntry()
    {
        int fighter = Index("1:2:222:1:3:0:0");

        Assert.Equal(21, _sheet.Rows.Count);
        Assert.Equal("1:2:222:1:3:0:200", _sheet.Rows[fighter + 1].Code);
        Assert.Equal(("Custom", "System A"), (_sheet.Rows[fighter + 1].SourceText, _sheet.Rows[fighter + 1].UsedByText));
        Assert.Equal("18 Imported · 3 Custom · 10 Used By Any System", _sheet.StatusText);
        Assert.Equal(string.Empty, _sheet.InfoText); // the SISO-REF-010 version is in the status bar
    }

    [Fact]
    public void Filters_Combine_AndCountsAreForTheWholeList()
    {
        Assert.Equal(("Imported (18)", "Custom (3)", "Used (10)", "Not Used (11)"), (_sheet.ImportedLabel, _sheet.CustomLabel, _sheet.UsedLabel, _sheet.NotUsedLabel));

        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        _sheet.SetUsageCommand.Execute(UsageFilter.NotUsed);
        Assert.Equal(["1:1:222:28:1:0:200"], Shown());

        _sheet.SetSourceCommand.Execute(SourceFilter.Imported);
        _sheet.SetUsageCommand.Execute(UsageFilter.Used);
        Assert.Equal(8, Shown().Count);
        Assert.Equal("Custom (3)", _sheet.CustomLabel);
    }

    [Fact]
    public void FilterChip_AsksTheGridToEndItsEditFirst_SoTheFilterAppliesAtOnce()
    {
        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        _sheet.RowsView.EditItem(Row("1:1:222:28:1:0:200"));
        _sheet.EndEditRequested += (_, _) => _sheet.RowsView.CommitEdit();

        _sheet.SetSourceCommand.Execute(SourceFilter.All);

        Assert.Equal(21, Shown().Count);
    }

    [Fact]
    public void FilterChosenWhileEditingARow_IsAppliedOnceTheEditEnds()
    {
        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        _sheet.RowsView.EditItem(Row("1:1:222:28:1:0:200"));

        _sheet.SetUsageCommand.Execute(UsageFilter.Used);
        Assert.Equal(3, Shown().Count);

        _sheet.RowsView.CommitEdit();
        _sheet.OnRowEditEnded();
        List<SisoEntryRowViewModel> shown = _sheet.RowsView.Cast<SisoEntryRowViewModel>().ToList();
        Assert.Equal(2, shown.Count);
        Assert.All(shown, r => Assert.True(r.IsCustom && r.IsUsed));
    }

    [Fact]
    public void TheCodeIsMadeFromItsFields_EditableOnUnusedCustomRows_AndNamesOnCustomRows()
    {
        SisoEntryRowViewModel used = Row("1:2:222:1:3:0:200");
        SisoEntryRowViewModel unused = Row("1:1:222:28:1:0:200");
        SisoEntryRowViewModel imported = Row("1:2:222:1:3:0:0");

        Assert.True(used.IsCodeLocked);
        Assert.False(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.CodeColumn));
        Assert.True(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.FirstFieldColumn));
        Assert.True(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.LastFieldColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(used, SisoListSheetViewModel.FirstFieldColumn));
        Assert.True(SisoListSheetViewModel.CanEdit(used, SisoListSheetViewModel.NameColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(imported, SisoListSheetViewModel.FirstFieldColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(imported, SisoListSheetViewModel.NameColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.UsedByColumn));
    }

    [Fact]
    public void LockReleases_WhenTheLastUsageGoesAway()
    {
        SimulationSystem a = _sample.System("System A");
        _sample.Workbook.SetEntitySiso(a.Id, _sample.Entity("System A", "Fighter_RedA_Trainer").Id, null);

        var sheet = new SisoListSheetViewModel(_host);

        Assert.False(sheet.Rows.Single(r => r.Code == "1:2:222:1:3:0:200").IsCodeLocked);
    }

    [Fact]
    public void AddCustomEntity_FromARow_StartsFromItsCodeWithTheFirstFreeCustomExtra_ThenSelectsTheNewEntry()
    {
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;
        _host.FakeDialogs.CustomEntities.Enqueue((["1", "2", "222", "1", "3", "0", "201"], "Fighter (Decoy)"));

        Row("1:2:222:1:3:0:0").AddCustomEntityCommand.Execute(null);

        Assert.Equal(["1", "2", "222", "1", "3", "0", "201"], _host.FakeDialogs.CustomEntityStarts.Single()); // 200 is taken
        SisoEntryRowViewModel added = Row("1:2:222:1:3:0:201");
        Assert.Equal(("Fighter (Decoy)", "Custom"), (added.Name, added.SourceText));
        Assert.Equal(Index("1:2:222:1:3:0:200") + 1, _sheet.Rows.IndexOf(added));
        Assert.Same(added, request!.Item);
        Assert.Equal(SisoListSheetViewModel.NameColumn, request.Column);
    }

    [Fact]
    public void AddCustomEntity_WithoutARow_StartsBlank_AndABlankFieldIsZero()
    {
        _host.FakeDialogs.CustomEntities.Enqueue((["2", "9", "", "", "", "", "200"], "Test Entity"));

        _sheet.AddCustomEntityCommand.Execute(null);

        Assert.All(_host.FakeDialogs.CustomEntityStarts.Single(), field => Assert.Equal(string.Empty, field));
        Assert.Equal("Test Entity", Row("2:9:0:0:0:0:200").Name);
    }

    [Fact]
    public void AddCustomEntity_SaysWhyACodeOrNameIsRefused_InTheDialog()
    {
        _host.FakeDialogs.CustomEntities.Enqueue((["1", "2", "222", "1", "3", "0", "200"], "Duplicate"));
        _host.FakeDialogs.CustomEntities.Enqueue((["1", "300", "", "", "", "", ""], "Out Of Range"));
        _host.FakeDialogs.CustomEntities.Enqueue((["1", "2", "222", "3", "1", "0", "200"], " "));

        _sheet.AddCustomEntityCommand.Execute(null);

        Assert.Equal(
            ["1:2:222:1:3:0:200 Is Already In The SISO Entity List.", "Domain must be 0–255.", "A SISO Name Is Required."],
            _host.FakeDialogs.CustomEntityErrors);
        Assert.Equal(21, _sample.Workbook.SisoList.Count);
        Assert.Empty(_host.FakeDialogs.Messages);
    }

    [Fact]
    public void AddCustomEntity_ClearsFiltersThatWouldHideTheNewEntry()
    {
        _sheet.SetSourceCommand.Execute(SourceFilter.Imported);
        _host.FakeDialogs.CustomEntities.Enqueue((["1", "2", "222", "3", "1", "0", "200"], "Bomber (Decoy)"));

        _sheet.AddCustomEntityCommand.Execute(null);

        Assert.Equal(SourceFilter.All, _sheet.Source);
        Assert.Contains("1:2:222:3:1:0:200", Shown());
    }

    [Fact]
    public void EditingAField_ChangesTheCode_MovesTheRow_AndKeepsThatFieldSelected()
    {
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;

        Row("1:1:222:28:1:0:200").Extra = 201;
        _sheet.OnRowEditEnded();

        Assert.Null(_sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("1:1:222:28:1:0:200")));
        SisoEntryRowViewModel moved = Row("1:1:222:28:1:0:201");
        Assert.Equal("SAM Launcher (Decoy)", moved.Name);
        Assert.Same(moved, request!.Item);
        Assert.Equal(SisoListSheetViewModel.LastFieldColumn, request.Column);
    }

    [Theory]
    [InlineData(SisoListSheetViewModel.FirstFieldColumn + 1, "300", "Domain must be 0–255.")]
    [InlineData(SisoListSheetViewModel.FirstFieldColumn, "x", "Kind must be a whole number.")]
    [InlineData(SisoListSheetViewModel.LastFieldColumn, "0", "1:1:222:28:1:0:0 Is Already In The SISO Entity List.")]
    [InlineData(SisoListSheetViewModel.LastFieldColumn, "", "1:1:222:28:1:0:0 Is Already In The SISO Entity List.")] // blank is 0
    [InlineData(SisoListSheetViewModel.NameColumn, "  ", "A SISO Name Is Required.")]
    [InlineData(SisoListSheetViewModel.LastFieldColumn, "201", null)]
    [InlineData(SisoListSheetViewModel.LastFieldColumn, "200", null)]
    public void TypedCellText_IsCheckedBeforeTheGridCommitsIt(int column, string text, string? problem)
    {
        Assert.Equal(problem, Row("1:1:222:28:1:0:200").CheckCellText(column, text));
    }

    [Fact]
    public void Search_FindsNamesAnywhere_CaseIgnored_AndCountsWhatItShows()
    {
        _sheet.SearchText = "FIGHTER";

        List<SisoEntryRowViewModel> shown = _sheet.RowsView.Cast<SisoEntryRowViewModel>().ToList();
        Assert.Contains(shown, r => r.Code == "1:2:222:1:3:0:200");
        Assert.All(shown, r => Assert.Contains("fighter", r.Name, StringComparison.OrdinalIgnoreCase));
        Assert.Equal($"{shown.Count} Of 21", _sheet.SearchCountText);
    }

    [Fact]
    public void Search_FindsCodesByTheirLeadingFields_WithDotsAndLeadingZeros()
    {
        _sheet.SearchText = " 01.02.0222.1 ";

        Assert.NotEmpty(Shown());
        Assert.All(Shown(), code => Assert.StartsWith("1:2:222:1", code, StringComparison.Ordinal));
    }

    [Fact]
    public void Search_CombinesWithTheFilters_AndClearingShowsEverythingAgain()
    {
        _sheet.SearchText = "fighter";
        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);

        Assert.All(_sheet.RowsView.Cast<SisoEntryRowViewModel>(), r => Assert.True(r.IsCustom));
        Assert.Contains("1:2:222:1:3:0:200", Shown());

        _sheet.SetSourceCommand.Execute(SourceFilter.All);
        _sheet.ClearSearchCommand.Execute(null);

        Assert.Equal(21, Shown().Count);
        Assert.Equal(string.Empty, _sheet.SearchCountText);
    }

    [Fact]
    public void AddCustomEntity_ClearsASearchThatWouldHideTheNewEntry()
    {
        _sheet.SearchText = "fighter";
        _host.FakeDialogs.CustomEntities.Enqueue((["1", "2", "222", "3", "1", "0", "200"], "Bomber (Decoy)"));

        _sheet.AddCustomEntityCommand.Execute(null);

        Assert.Equal(string.Empty, _sheet.SearchText);
        Assert.Contains("1:2:222:3:1:0:200", Shown());
    }

    [Fact]
    public void PastingIntoFields_ChangesTheCode()
    {
        _sheet.PasteText("2\t9", [(Row("1:1:222:28:1:0:200"), SisoListSheetViewModel.FirstFieldColumn)]);

        Assert.Equal("SAM Launcher (Decoy)", _sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("2:9:222:28:1:0:200"))!.Name);
        Assert.Empty(_host.FakeDialogs.Messages);
    }

    [Fact]
    public void DeletingAUsedCustomEntry_ListsTheSystemsAndAsksInRed()
    {
        _host.FakeDialogs.Confirmations.Enqueue(false);
        _host.FakeDialogs.Confirmations.Enqueue(true);

        Row("1:2:222:1:3:0:200").DeleteCommand.Execute(null);
        Assert.Equal(3, _sample.Workbook.SisoList.CustomCount);

        Row("1:2:222:1:3:0:200").DeleteCommand.Execute(null);

        (string title, string message, bool isDanger) = _host.FakeDialogs.ConfirmRequests[0];
        Assert.Equal("Delete “Fighter, Type 1 (Training Variant)”?", title);
        Assert.Contains("1:2:222:1:3:0:200 Is Used By System A", message, StringComparison.Ordinal);
        Assert.True(isDanger);
        Assert.Equal(2, _sample.Workbook.SisoList.CustomCount);
        Assert.Equal(20, _sheet.Rows.Count);
    }

    [Fact]
    public void ImportedRows_CannotBeDeleted()
    {
        _sheet.DeleteEntries([Row("1:2:222:1:3:0:0")]);

        Assert.Equal("Imported SISO Entities Cannot Be Deleted; Only Custom Entities Can.", Assert.Single(_host.FakeDialogs.Messages).Message);
        Assert.Empty(_host.FakeDialogs.ConfirmRequests);
    }

    [Fact]
    public void ImportSummary_SaysWhatChanges()
    {
        SisoReimportSummary summary = SisoReimportSummary.Compare(
            _sample.Workbook,
            [Imported("1:2:222:1:3:0:0", "Fighter"), Imported("1:2:222:1:3:0:200", "Fighter Trainer"), Imported("9:1:1:1:1:1:1", "New")],
            "SISO-REF-010-v38");

        string text = SisoListSheetViewModel.DescribeImport(summary, ["Line 4: Duplicate"]);

        Assert.Contains("Added: 2 · Removed: 17 · Unchanged: 1", text, StringComparison.Ordinal);
        Assert.Contains("Custom Entities Are Always Kept.", text, StringComparison.Ordinal);
        Assert.Contains("7 Codes No Longer In SISO Are Still Used", text, StringComparison.Ordinal);
        Assert.Contains("1 Custom Codes Are Now In SISO: 1:2:222:1:3:0:200", text, StringComparison.Ordinal);
        Assert.Contains("Line 4: Duplicate", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyList_ShowsTheEmptyState()
    {
        var sheet = new SisoListSheetViewModel(new FakeSheetHost(new Workbook()));

        Assert.True(sheet.IsEmpty);
        Assert.False(_sheet.IsEmpty);
    }

    private static SisoEntry Imported(string code, string name) => new(SisoEntityType.Parse(code), name, SisoSource.Imported);

    private SisoEntryRowViewModel Row(string code) => _sheet.Rows.Single(r => r.Code == code);

    private int Index(string code) => _sheet.Rows.IndexOf(Row(code));

    private List<string> Shown() => _sheet.RowsView.Cast<SisoEntryRowViewModel>().Select(r => r.Code).ToList();
}
