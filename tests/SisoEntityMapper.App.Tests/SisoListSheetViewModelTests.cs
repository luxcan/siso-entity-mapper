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
        Assert.Equal("18 imported · 3 custom · 10 in use", _sheet.StatusText);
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
    public void TheCodeIsEditableOnUnusedCustomRows_TheFieldsNever_AndNamesOnCustomRows()
    {
        SisoEntryRowViewModel used = Row("1:2:222:1:3:0:200");
        SisoEntryRowViewModel unused = Row("1:1:222:28:1:0:200");
        SisoEntryRowViewModel imported = Row("1:2:222:1:3:0:0");

        Assert.True(used.IsCodeLocked);
        Assert.True(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.CodeColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.FirstFieldColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(unused, SisoListSheetViewModel.LastFieldColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(used, SisoListSheetViewModel.CodeColumn));
        Assert.True(SisoListSheetViewModel.CanEdit(used, SisoListSheetViewModel.NameColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(imported, SisoListSheetViewModel.CodeColumn));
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
    public void AddCustomEntity_OpensANewRowJustBelowTheRow_WithItsCodeCellReadyToType()
    {
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;
        SisoEntryRowViewModel near = Row("1:2:222:1:3:0:0");

        near.AddCustomEntityCommand.Execute(null);

        SisoEntryRowViewModel added = _sheet.Rows[_sheet.Rows.IndexOf(near) + 1];
        Assert.True(added.IsPending);
        Assert.Equal(string.Empty, added.StatusText); // no type yet, so no status
        Assert.Same(added, request!.Item);
        Assert.Equal((SisoListSheetViewModel.CodeColumn, true), (request.Column, request.BeginEdit));
        Assert.True(SisoListSheetViewModel.CanEdit(added, SisoListSheetViewModel.CodeColumn));
        Assert.False(SisoListSheetViewModel.CanEdit(near, SisoListSheetViewModel.CodeColumn));
        Assert.Contains(added, _sheet.RowsView.Cast<SisoEntryRowViewModel>());
        Assert.Equal("18 imported · 3 custom · 10 in use", _sheet.StatusText);
    }

    [Fact]
    public void ANewCode_IsCompletedWithZeros_Saved_ThenItsNameOpensForTyping()
    {
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;
        Row("1:2:222:1:3:0:0").AddCustomEntityCommand.Execute(null);

        _sheet.Rows.Single(r => r.IsPending).Code = "9.9";
        _sheet.OnRowEditEnded();

        SisoEntryRowViewModel saved = Row("9:9:0:0:0:0:0");
        Assert.Equal(("New Custom Entity", "Custom"), (saved.Name, saved.SourceText));
        Assert.DoesNotContain(_sheet.Rows, r => r.IsPending);
        Assert.Same(saved, request!.Item);
        Assert.Equal((SisoListSheetViewModel.NameColumn, true), (request.Column, request.BeginEdit));
    }

    [Fact]
    public void ANewCodeSaved_AsTheTabIsLeft_OpensNothingOnTheHiddenSheet()
    {
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;
        _sheet.IsActiveSheet = true;
        Row("1:2:222:1:3:0:0").AddCustomEntityCommand.Execute(null);

        _sheet.Rows.Single(r => r.IsPending).Code = "9.9";
        request = null; // the new row's own selection, made while the tab was active
        _sheet.IsActiveSheet = false;
        _sheet.OnRowEditEnded();

        Assert.Contains(_sheet.Rows, r => r.Entry?.Code.ToString() == "9:9:0:0:0:0:0");
        Assert.Null(request);
    }

    [Theory]
    [InlineData("1:300", "Domain must be 0–255.")]
    [InlineData("1::3", "Domain is empty. Type a number, or 0.")]
    [InlineData("1:2:3:4:5:6:7:8", "A SISO entity type has at most 7 fields, separated by ':' or '.'.")]
    [InlineData("", null)]
    [InlineData("9:9", null)]
    public void ANewCode_IsCheckedOnItsCell(string text, string? reason)
    {
        _sheet.AddCustomEntityCommand.Execute(null);

        CellProblem? problem = _sheet.Rows.Single(r => r.IsPending).CheckCellText(SisoListSheetViewModel.CodeColumn, text);

        Assert.Equal(reason, problem?.Reason);
        if (problem is not null)
        {
            Assert.Equal(("Not a Valid SISO Entity Type", "Fix the code, or press Esc to remove the row."), (problem.Title, problem.Hint));
        }
    }

    [Fact]
    public void ACodeAlreadyListed_SaysWhichRowHasIt_AndAFreeOne()
    {
        _sheet.AddCustomEntityCommand.Execute(null);
        SisoEntryRowViewModel existing = Row("1:2:222:1:3:0:0");

        CellProblem? problem = _sheet.Rows.Single(r => r.IsPending).CheckCellText(SisoListSheetViewModel.CodeColumn, "1.2.222.1.3");

        Assert.Equal(
            new CellProblem(
                "Entity Type Already Exists",
                "1:2:222:1:3:0:0 is already in the SISO Entity List:",
                "Change a field to make it new (1:2:222:1:3:0:201 is free), or press Esc to remove the row.",
                $"1:2:222:1:3:0:0 – {existing.Name}"),
            problem);
    }

    [Fact]
    public void ANewRowLeftEmptyOrCancelled_GoesAway()
    {
        _sheet.AddCustomEntityCommand.Execute(null);

        _sheet.OnRowEditEnded();

        Assert.DoesNotContain(_sheet.Rows, r => r.IsPending);
        Assert.Equal(21, _sheet.Rows.Count);
    }

    [Fact]
    public void ANewRowCancelled_ReturnsToTheRowItOpenedBelow()
    {
        SisoEntryRowViewModel near = Row("1:2:222:1:3:0:0");
        near.AddCustomEntityCommand.Execute(null);
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;

        _sheet.OnRowEditEnded();

        Assert.Same(near, request!.Item);
        Assert.Equal((SisoListSheetViewModel.CodeColumn, false), (request.Column, request.BeginEdit));
    }

    [Fact]
    public void ACodeAlreadyListed_HighlightsTheRowThatHasIt_UntilTheCodeIsChanged()
    {
        _sheet.AddCustomEntityCommand.Execute(null);
        SisoEntryRowViewModel added = _sheet.Rows.Single(r => r.IsPending);

        added.CheckCellText(SisoListSheetViewModel.CodeColumn, "1:2:222:1:3");
        Assert.True(Row("1:2:222:1:3:0:0").IsMatch);
        Assert.True(added.IsRefused);

        added.CheckCellText(SisoListSheetViewModel.CodeColumn, "9:9");
        Assert.False(Row("1:2:222:1:3:0:0").IsMatch);
        Assert.False(added.IsRefused);
    }

    [Fact]
    public void ANewCustomEntity_GetsItsParentFromItsCode_AndRenamingStoresOnlyItsOwnName()
    {
        Row("1:1:222:28:1:0:0").AddCustomEntityCommand.Execute(null);
        _sheet.Rows.Single(r => r.IsPending).Code = "1:1:222:28:1:0:201";
        _sheet.OnRowEditEnded();

        SisoEntryRowViewModel saved = Row("1:1:222:28:1:0:201");
        Assert.Equal(("New Custom Entity", "SAM Launcher"), (saved.Name, saved.Parent));

        saved.Name = "Decoy Mk 2";

        Assert.Equal("Decoy Mk 2", _sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("1:1:222:28:1:0:201"))!.Name);
        Assert.Equal(("SAM Launcher", "SAM Launcher › Decoy Mk 2"), (saved.Parent, saved.FullName));
    }

    [Fact]
    public void RenamingACustomEntity_ShowsInTheParentOfTheOnesUnderIt()
    {
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:1:0:80:0:0:0"), "ABC");
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:1:0:80:2:0:0"), "ABC › ABC kid"); // a path saved before: its own name stays
        var sheet = new SisoListSheetViewModel(_host);
        SisoEntryRowViewModel kid = sheet.Rows.Single(r => r.Code == "1:1:0:80:2:0:0");
        Assert.Equal(("ABC kid", "ABC"), (kid.Name, kid.Parent));

        sheet.Rows.Single(r => r.Code == "1:1:0:80:0:0:0").Name = "orange";

        Assert.Equal(("ABC kid", "orange"), (kid.Name, kid.Parent));
        sheet.SearchText = "orange › abc";
        Assert.Contains(kid, sheet.RowsView.Cast<SisoEntryRowViewModel>());
    }

    [Fact]
    public void ASearchWithNoMatches_SaysSo_AndANewRowIsNotCounted()
    {
        _sheet.SearchText = "zzz";

        Assert.Equal("No match for “zzz”. Check the code’s fields, or try part of the name.", _sheet.NoMatchesText);
        Assert.Equal("0 of 21", _sheet.SearchCountText);

        _sheet.AddCustomEntityCommand.Execute(null);
        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        _sheet.SetSourceCommand.Execute(SourceFilter.All);

        Assert.Equal("0 of 21", _sheet.SearchCountText);

        _sheet.ClearSearchCommand.Execute(null);
        Assert.Equal(string.Empty, _sheet.NoMatchesText);
    }

    [Fact]
    public void SelectEntry_ClearsASearchThatHidesIt_AndTheSelectedRowGivesItsType()
    {
        _sheet.SearchText = "tank";
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;

        Assert.True(_sheet.SelectEntry(Entry("1:2:222:1:3:0:0")));

        Assert.Equal(string.Empty, _sheet.SearchText);
        Assert.Equal("1:2:222:1:3:0:0", ((SisoEntryRowViewModel)request!.Item).Code);
        Assert.Equal(SisoEntityType.Parse("1:2:222:1:3:0:0"), _sheet.CurrentSisoType);
        Assert.False(_sheet.SelectEntry(new SisoEntry(SisoEntityType.Parse("9:9:9:9:9:9:9"), "Nothing", SisoSource.Custom)));
    }

    [Fact]
    public void Status_SaysWhatSisoHasDeprecated_AndTheChipsFilterOnIt()
    {
        _sample.Workbook.ReplaceImported(
            _sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom).Select(e => e with { IsDeprecated = e.Code == SisoEntityType.Parse("1:2:222:3:1:0:0") }),
            "v");
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string>(), [], new Dictionary<int, string> { [225] = "United States of America (USA)" }, deprecatedCountries: new HashSet<int> { 225 }));
        var sheet = new SisoListSheetViewModel(_host);
        SisoEntryRowViewModel bomber = sheet.Rows.Single(r => r.Code == "1:2:222:3:1:0:0");
        SisoEntryRowViewModel usaTank = sheet.Rows.Single(r => r.Code == "1:1:225:1:1:0:0");

        Assert.Equal(("Deprecated", "SISO-REF-010 marks this entity type as deprecated."), (bomber.StatusText, bomber.StatusTip));
        Assert.Equal(("Country Deprecated", "Country 225 (United States of America (USA)) is deprecated in SISO-REF-010."), (usaTank.StatusText, usaTank.StatusTip));
        Assert.Equal("Current", sheet.Rows.Single(r => r.Code == "1:1:222:1:1:0:0").StatusText);
        Assert.Equal("Country Deprecated", sheet.CellText(usaTank, SisoListSheetViewModel.StatusColumn));
        Assert.Equal(("Current (15)", "Deprecated (6)"), (sheet.CurrentLabel, sheet.DeprecatedLabel)); // 5 USA types + the bomber

        sheet.SetStatusCommand.Execute(StatusFilter.Deprecated);

        Assert.All(sheet.RowsView.Cast<SisoEntryRowViewModel>(), r => Assert.True(r.IsNotCurrent));
        Assert.Equal(6, sheet.RowsView.Cast<object>().Count());
    }

    [Theory]
    [InlineData("SISO-REF-010-v38 (2026-11-16)", "v38")]
    [InlineData("SISO-REF-010-v38", "v38")]
    [InlineData("My list.xml", "My list.xml")]
    public void AddedWith_ShowsTheVersionThatAddedTheType_AndNothingForCustomOnes(string version, string shown)
    {
        SisoEntry added = new(SisoEntityType.Parse("9:9:9:9:0:0:0"), "New", SisoSource.Imported);
        _sample.Workbook.ReplaceImported([.. _sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom), added], version);
        var sheet = new SisoListSheetViewModel(_host);

        SisoEntryRowViewModel row = sheet.Rows.Single(r => r.Code == "9:9:9:9:0:0:0");
        Assert.Equal((shown, version), (row.AddedWithText, row.AddedWithTip));
        Assert.Equal(shown, sheet.CellText(row, SisoListSheetViewModel.AddedWithColumn));
        Assert.Equal("SISO-REF-010 v30", sheet.Rows.First(r => !r.IsCustom).AddedWithText);
        Assert.All(sheet.Rows.Where(r => r.IsCustom), r => Assert.Equal((string.Empty, null), (r.AddedWithText, r.AddedWithTip)));
    }

    [Fact]
    public void DeprecatedWith_ShowsTheVersionThatDeprecatedTheType_AndNothingForTheOthers()
    {
        const string version = "SISO-REF-010-v38 (2026-11-16)";
        SisoEntityType bomber = SisoEntityType.Parse("1:2:222:3:1:0:0");
        _sample.Workbook.ReplaceImported(
            _sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom).Select(e => e with { IsDeprecated = e.Code == bomber }), version);
        var sheet = new SisoListSheetViewModel(_host);

        SisoEntryRowViewModel row = sheet.Rows.Single(r => r.Code == bomber.ToString());
        Assert.Equal(("SISO-REF-010 v30", "v38", version), (row.AddedWithText, row.DeprecatedWithText, row.DeprecatedWithTip));
        Assert.Equal("v38", sheet.CellText(row, SisoListSheetViewModel.DeprecatedWithColumn));
        Assert.All(sheet.Rows.Where(r => r != row), r => Assert.Equal((string.Empty, null), (r.DeprecatedWithText, r.DeprecatedWithTip)));
    }

    [Fact]
    public void Search_FindsTheVersionThatAddedOrDeprecatedAType_OnlyAsAWhole()
    {
        SisoEntityType bomber = SisoEntityType.Parse("1:2:222:3:1:0:0");
        SisoEntry added = new(SisoEntityType.Parse("9:9:9:9:0:0:0"), "New", SisoSource.Imported);
        _sample.Workbook.ReplaceImported(
            [.. _sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom).Select(e => e with { IsDeprecated = e.Code == bomber }), added],
            "SISO-REF-010-v38 (2026-11-16)");
        var sheet = new SisoListSheetViewModel(_host);

        sheet.SearchText = " V38 ";
        Assert.Equal([bomber.ToString(), "9:9:9:9:0:0:0"], sheet.RowsView.Cast<SisoEntryRowViewModel>().Select(r => r.Code));

        sheet.SearchText = "38";
        Assert.Empty(sheet.RowsView);
    }

    [Fact]
    public void RefreshStatuses_PicksUpNamesReadLater()
    {
        SisoEntryRowViewModel usaTank = Row("1:1:225:1:1:0:0");
        Assert.Equal("Current", usaTank.StatusText);

        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string>(), [], new Dictionary<int, string>(), deprecatedCountries: new HashSet<int> { 225 }));
        _sheet.RefreshStatuses();

        Assert.Equal("Country Deprecated", usaTank.StatusText);
    }

    [Fact]
    public void CodeFilters_MatchTheCodesNumbers_AndEachNarrowsTheNext()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string> { [1] = "Platform", [3] = "Life form" },
            [new SisoDomainNames(new HashSet<int> { 1 }, new Dictionary<int, string> { [1] = "Land", [2] = "Air" })],
            new Dictionary<int, string> { [222] = "Russia (RUS)", [225] = "United States of America (USA)" }));
        var sheet = new SisoListSheetViewModel(_host);

        Assert.Equal(["All Kinds", "1 Platform (20)", "3 Life form (1)"], sheet.CodeFilter.KindOptions.Select(o => o.Text));
        // No Kind yet: a Domain number means a different thing for each Kind, so Domain waits (Category too).
        Assert.Equal((false, false), (sheet.CodeFilter.IsDomainFilterEnabled, sheet.CodeFilter.IsCategoryFilterEnabled));
        Assert.Equal(["Choose a Kind first"], sheet.CodeFilter.DomainOptions.Select(o => o.Text));
        Assert.Equal(["Choose Kind, Domain and Country first"], sheet.CodeFilter.CategoryOptions.Select(o => o.Text));
        Assert.Equal(3, sheet.CodeFilter.CountryOptions.Count); // Country names do not depend on the Kind

        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 2;
        sheet.CodeFilter.CountryFilter = 225;

        Assert.Equal((true, true), (sheet.CodeFilter.IsDomainFilterEnabled, sheet.CodeFilter.IsCategoryFilterEnabled));
        Assert.Equal(["All Domains", "1 Land (6)", "2 Air (11)", "3 (2)", "4 (1)"], sheet.CodeFilter.DomainOptions.Select(o => o.Text));
        Assert.Equal(["All Countries", "222 Russia (RUS) (8)", "225 United States of America (USA) (3)"], sheet.CodeFilter.CountryOptions.Select(o => o.Text));
        Assert.Equal(["1:2:225:1:2:0:0", "1:2:225:4:1:0:0", "1:2:225:20:1:0:0"], sheet.RowsView.Cast<SisoEntryRowViewModel>().Select(r => r.Code));
        Assert.Equal(["Kind: 1 Platform", "Domain: 2 Air", "Country: 225 United States of America (USA)"], sheet.ActiveFilters.Select(c => c.Text));
        Assert.Equal((3, true), (sheet.ActiveFilterCount, sheet.IsFiltered));
        Assert.Equal("3 of 21", sheet.ShownCountText);

        sheet.CodeFilter.KindFilter = 3; // Life form has no Domain 2: the filters to its right go back to All

        Assert.Equal((SisoCodeFilterViewModel.AnyValue, SisoCodeFilterViewModel.AnyValue), (sheet.CodeFilter.DomainFilter, sheet.CodeFilter.CountryFilter));
        Assert.Equal(["3:1:222:1:1:0:0"], sheet.RowsView.Cast<SisoEntryRowViewModel>().Select(r => r.Code));
    }

    [Fact]
    public void ACategorysName_ComesFromTheEntryAtThatCode()
    {
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:0:0:0"), "Fighter");
        var sheet = new SisoListSheetViewModel(_host);
        sheet.CodeFilter.KindFilter = 1;
        sheet.CodeFilter.DomainFilter = 2;
        sheet.CodeFilter.CountryFilter = 222;

        Assert.Contains("1 Fighter (4)", sheet.CodeFilter.CategoryOptions.Select(o => o.Text));
        Assert.Contains("20 (1)", sheet.CodeFilter.CategoryOptions.Select(o => o.Text)); // no entry at 1:2:222:20:0:0:0
    }

    [Fact]
    public void Chips_TurnTheirFilterOff_AndClearAllResetsEverything()
    {
        _sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        _sheet.SetStatusCommand.Execute(StatusFilter.Current);
        _sheet.CodeFilter.KindFilter = 1;
        _sheet.SearchText = "fighter";
        Assert.Equal(["Source: Custom", "Status: Current", "Kind: 1"], _sheet.ActiveFilters.Select(c => c.Text));

        _sheet.ActiveFilters[0].Remove.Execute(null);
        Assert.Equal((SourceFilter.All, 2), (_sheet.Source, _sheet.ActiveFilterCount));

        Assert.True(_sheet.ClearAllFiltersCommand.CanExecute(null));
        _sheet.ClearAllFiltersCommand.Execute(null);

        Assert.Equal((StatusFilter.All, SisoCodeFilterViewModel.AnyValue, string.Empty), (_sheet.StatusFilter, _sheet.CodeFilter.KindFilter, _sheet.SearchText));
        Assert.Empty(_sheet.ActiveFilters);
        Assert.False(_sheet.IsFiltered);
        Assert.False(_sheet.ClearAllFiltersCommand.CanExecute(null));
        Assert.Equal(21, Shown().Count);
    }

    [Fact]
    public void GoingToAnEntryHiddenByACodeFilter_ClearsIt()
    {
        _sheet.CodeFilter.KindFilter = 3;

        _sheet.SelectEntry(_sample.Workbook.SisoList.Entries.Single(e => e.Code == SisoEntityType.Parse("1:2:222:1:3:0:0")));

        Assert.Equal(SisoCodeFilterViewModel.AnyValue, _sheet.CodeFilter.KindFilter);
    }

    [Fact]
    public void TheSelectedType_GoesOnceItsRowIsDeleted()
    {
        _host.FakeDialogs.Confirmations.Enqueue(true);
        SisoEntryRowViewModel decoy = Row("1:1:222:28:1:0:200");
        _sheet.OnCurrentCellChanged(decoy, SisoListSheetViewModel.CodeColumn);
        Assert.NotNull(_sheet.CurrentSisoType);

        decoy.DeleteCommand.Execute(null);

        Assert.Null(_sheet.CurrentSisoType);
    }

    private SisoEntry Entry(string code) => _sample.Workbook.SisoList.Entries.Single(e => e.Code == SisoEntityType.Parse(code));

    [Fact]
    public void ASelectionAskedForBeforeAViewIsAttached_WaitsForIt()
    {
        var sheet = new SisoListSheetViewModel(_host);

        sheet.SelectEntry(Entry("1:2:222:1:3:0:0"));

        Assert.Equal("1:2:222:1:3:0:0", ((SisoEntryRowViewModel)sheet.TakePendingSelect()!.Item).Code);
        Assert.Null(sheet.TakePendingSelect());
    }

    [Fact]
    public void SisoName_ShowsTheOwnName_ParentTheLevelsAbove_AndSearchCoversBoth()
    {
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:3:0:202"), "Fighter › Type 1 › Trainer");
        var sheet = new SisoListSheetViewModel(_host);
        SisoEntryRowViewModel row = sheet.Rows.Single(r => r.Code == "1:2:222:1:3:0:202");

        // Only "Trainer" is kept; its Parent is the entry above it by code, 1:2:222:1:3:0:0 "Fighter, Type 1".
        Assert.Equal(("Trainer", "Fighter, Type 1", "Fighter, Type 1 › Trainer"), (row.Name, row.Parent, row.FullName));
        Assert.Equal("Fighter, Type 1 › Trainer", sheet.CellText(row, SisoListSheetViewModel.NameColumn));

        sheet.SearchText = "type 1 › tr";
        Assert.Contains(row, sheet.RowsView.Cast<SisoEntryRowViewModel>());
    }

    [Fact]
    public void TypingACode_ChangesIt_MovesTheRow_AndKeepsTheCodeSelected()
    {
        SelectCellRequestedEventArgs? request = null;
        _sheet.SelectCellRequested += (_, e) => request = e;

        Row("1:1:222:28:1:0:200").Code = "1:1:222:28:1:0:201";
        _sheet.OnRowEditEnded();

        Assert.Null(_sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("1:1:222:28:1:0:200")));
        SisoEntryRowViewModel moved = Row("1:1:222:28:1:0:201");
        Assert.Equal("SAM Launcher (Decoy)", moved.Name);
        Assert.Same(moved, request!.Item);
        Assert.Equal(SisoListSheetViewModel.CodeColumn, request.Column);
    }

    [Theory]
    [InlineData(SisoListSheetViewModel.CodeColumn, "1:300", "Domain must be 0–255.")]
    [InlineData(SisoListSheetViewModel.CodeColumn, "x", "Kind must be a number from 0 to 255.")]
    [InlineData(SisoListSheetViewModel.CodeColumn, "1:1:222:28:1", "1:1:222:28:1:0:0 is already in the SISO Entity List:")] // missing fields are 0
    [InlineData(SisoListSheetViewModel.NameColumn, "  ", "A SISO name is required.")]
    [InlineData(SisoListSheetViewModel.CodeColumn, "1:1:222:28:1:0:201", null)]
    [InlineData(SisoListSheetViewModel.CodeColumn, "1:1:222:28:1:0:200", null)] // its own code
    public void TypedCellText_IsCheckedBeforeTheGridCommitsIt(int column, string text, string? problem)
    {
        Assert.Equal(problem, Row("1:1:222:28:1:0:200").CheckCellText(column, text)?.Reason);
    }

    [Fact]
    public void ATakenCodeOnAnExistingEntry_HighlightsTheEntryThatHasIt_AndTheHintSaysEscUndoes()
    {
        CellProblem problem = Row("1:1:222:28:1:0:200").CheckCellText(SisoListSheetViewModel.CodeColumn, "1:1:222:28:1")!;

        Assert.True(Row("1:1:222:28:1:0:0").IsMatch);
        Assert.False(Row("1:1:222:28:1:0:200").IsRefused); // only a new row turns red
        Assert.EndsWith("or press Esc to undo.", problem.Hint, StringComparison.Ordinal);

        Assert.Null(Row("1:1:222:28:1:0:200").CheckCellText(SisoListSheetViewModel.CodeColumn, "1:1:222:28:1:0:201"));
        Assert.False(Row("1:1:222:28:1:0:0").IsMatch);
    }

    [Fact]
    public void Search_FindsNamesAnywhere_CaseIgnored_AndCountsWhatItShows()
    {
        _sheet.SearchText = "FIGHTER";

        List<SisoEntryRowViewModel> shown = _sheet.RowsView.Cast<SisoEntryRowViewModel>().ToList();
        Assert.Contains(shown, r => r.Code == "1:2:222:1:3:0:200");
        Assert.All(shown, r => Assert.Contains("fighter", r.Name, StringComparison.OrdinalIgnoreCase));
        Assert.Equal($"{shown.Count} of 21", _sheet.SearchCountText);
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
    public void ASavedEntityHiddenByTheSearch_ClearsTheSearch()
    {
        _sheet.SearchText = "fighter";
        Row("1:2:222:1:3:0:0").AddCustomEntityCommand.Execute(null);
        Assert.Contains(_sheet.RowsView.Cast<SisoEntryRowViewModel>(), r => r.IsPending);

        _sheet.Rows.Single(r => r.IsPending).Code = "9:9";
        _sheet.OnRowEditEnded();

        Assert.Equal(string.Empty, _sheet.SearchText);
        Assert.Contains("9:9:0:0:0:0:0", Shown());
    }

    [Fact]
    public void PastingACode_ChangesIt()
    {
        _sheet.PasteText("2:9:222:28:1:0:200", [(Row("1:1:222:28:1:0:200"), SisoListSheetViewModel.CodeColumn)]);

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
        Assert.Contains("1:2:222:1:3:0:200 is used by System A", message, StringComparison.Ordinal);
        Assert.True(isDanger);
        Assert.Equal(2, _sample.Workbook.SisoList.CustomCount);
        Assert.Equal(20, _sheet.Rows.Count);
    }

    [Fact]
    public void ImportedRows_CannotBeDeleted()
    {
        _sheet.DeleteEntries([Row("1:2:222:1:3:0:0")]);

        Assert.Equal("Only custom entities can be deleted.", Assert.Single(_host.FakeDialogs.Messages).Message);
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
        Assert.Contains("Your custom entities are kept.", text, StringComparison.Ordinal);
        Assert.Contains("7 codes no longer in SISO-REF-010 are still in use", text, StringComparison.Ordinal);
        Assert.Contains("1 custom code is now in SISO-REF-010: 1:2:222:1:3:0:200", text, StringComparison.Ordinal);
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
