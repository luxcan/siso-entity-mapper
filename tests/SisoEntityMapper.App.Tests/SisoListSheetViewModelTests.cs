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
        Assert.Equal("18 Imported · 3 Custom · 10 Used By A System", _sheet.StatusText);
        Assert.Equal("All Of SISO-REF-010 v30 Plus Your Custom Entities · Custom Codes Use Extra 200–255", _sheet.InfoText);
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
    public void AddRowHint_ShowsOnlyWhenFiltersAllowUnusedCustomRows()
    {
        Assert.True(_sheet.CanAddRows);

        _sheet.SetSourceCommand.Execute(SourceFilter.Imported);
        Assert.False(_sheet.CanAddRows);

        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        _sheet.SetUsageCommand.Execute(UsageFilter.Used);
        Assert.False(_sheet.CanAddRows);

        _sheet.SetUsageCommand.Execute(UsageFilter.NotUsed);
        Assert.True(_sheet.CanAddRows);
    }

    [Fact]
    public void UsedCustomCode_IsLocked_ButItsNameStaysEditable_AndImportedRowsAreReadOnly()
    {
        SisoEntryRowViewModel used = Row("1:2:222:1:3:0:200");
        SisoEntryRowViewModel unused = Row("1:1:222:28:1:0:200");
        SisoEntryRowViewModel imported = Row("1:2:222:1:3:0:0");

        Assert.True(used.IsCodeLocked);
        Assert.False(SisoListSheetViewModel.CanEdit(used, SisoListSheetViewModel.CodeColumn));
        Assert.True(SisoListSheetViewModel.CanEdit(used, SisoListSheetViewModel.NameColumn));
        Assert.True(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.CodeColumn));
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
    public void TypingACodeInTheAddRow_AddsACustomEntry_ThenSelectsItsNameForEditing()
    {
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;
        SisoEntryRowViewModel pending = _sheet.CreatePendingRow();
        _sheet.Rows.Add(pending);

        pending.Code = "1:2:222:3:1:0:200";
        _sheet.OnRowEditEnded();

        SisoEntryRowViewModel added = Row("1:2:222:3:1:0:200");
        Assert.Equal(Index("1:2:222:3:1:0:0") + 1, _sheet.Rows.IndexOf(added));
        Assert.Equal("New Custom Entity", added.Name);
        Assert.Same(added, request!.Item);
        Assert.Equal((SisoListSheetViewModel.NameColumn, true), (request.Column, request.BeginEdit));

        added.Name = "Bomber (Decoy)";
        Assert.Equal("Bomber (Decoy)", _sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("1:2:222:3:1:0:200"))!.Name);
    }

    [Fact]
    public void InvalidCode_IsRejectedWithTheReason()
    {
        SisoEntryRowViewModel pending = _sheet.CreatePendingRow();
        _sheet.Rows.Add(pending);

        pending.Code = "1:2:999:1";

        Assert.Single(_host.FakeDialogs.Messages);
        Assert.Equal(21, _sample.Workbook.SisoList.Count);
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
