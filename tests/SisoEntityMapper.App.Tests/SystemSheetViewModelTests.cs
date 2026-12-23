using System.Windows.Data;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Sheets;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

public sealed class SystemSheetViewModelTests : IDisposable
{
    private readonly SampleWorkbook _sample = new();
    private readonly FakeSheetHost _host;
    private readonly SystemSheetViewModel _sheet;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SisoEntityMapperSheetTests", Guid.NewGuid().ToString("N"));

    public SystemSheetViewModelTests()
    {
        _host = new FakeSheetHost(_sample.Workbook);
        _sheet = new SystemSheetViewModel(_host, _sample.System("System B"));
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void TagCounts_AreForTheWholeSystem_AndNotMappedIsNotTagged()
    {
        Assert.Equal(("All (9)", "Tagged (5)", "Not Tagged (4)"), (_sheet.AllLabel, _sheet.TaggedLabel, _sheet.NotTaggedLabel));
        Assert.Equal("9 of 9 entities shown · 3 custom columns", _sheet.StatusText);

        _sheet.SetFilterCommand.Execute(TagFilter.NotTagged);

        Assert.Equal(["Generic_Fighter", "Generic_Land", "Truck_Cargo_B", "UAV_Recon_B"], Shown().Select(r => r.Name).Order()); // any order: the sheet is grouped
        Assert.Equal("4 of 9 entities shown · 3 custom columns", _sheet.StatusText);
        Assert.Equal("Not Mapped", Row("Generic_Land").CheckText);
    }

    [Fact]
    public void EditedRow_StaysVisibleUntilTheSelectionLeavesIt()
    {
        _sheet.SetFilterCommand.Execute(TagFilter.NotTagged);
        EntityRowViewModel uav = Row("UAV_Recon_B");
        _sheet.OnCurrentCellChanged(uav, _sheet.SisoTypeColumn);

        uav.SisoText = "1:2:222:50:1:0:0";

        Assert.Contains(uav, Shown());
        Assert.Equal("Not Tagged (3)", _sheet.NotTaggedLabel);

        _sheet.OnCurrentCellChanged(Row("Truck_Cargo_B"), 0);

        Assert.DoesNotContain(uav, Shown());
    }

    [Theory]
    [InlineData("country")]
    [InlineData("status")]
    [InlineData("search")]
    public void ANewFilter_AppliesToTheSelectedRowToo(string filter)
    {
        EntityRowViewModel fighter = Row("Fighter_Gen4_A"); // 1:2:222:1:3:0:0, current
        _sheet.OnCurrentCellChanged(fighter, 0);

        switch (filter)
        {
            case "country":
                _sheet.CodeFilter.KindFilter = 1;
                _sheet.CodeFilter.DomainFilter = 2;
                _sheet.CodeFilter.CountryFilter = 225;
                break;
            case "status":
                _sheet.SetStatusCommand.Execute(StatusFilter.Deprecated);
                break;
            default:
                _sheet.SearchText = "helo";
                break;
        }

        Assert.DoesNotContain(fighter, Shown());
    }

    [Fact]
    public void EditedRow_IsHiddenOnceTheSelectionMovesToTheAddRow()
    {
        _sheet.SetFilterCommand.Execute(TagFilter.NotTagged);
        EntityRowViewModel uav = Row("UAV_Recon_B");
        _sheet.OnCurrentCellChanged(uav, _sheet.SisoTypeColumn);
        uav.SisoText = "1:2:222:50:1:0:0";

        _sheet.OnCurrentCellChanged(null, 0);

        Assert.DoesNotContain(uav, Shown());
    }

    [Fact]
    public void TheSystemSheetOffersTheAddRow_TheReadOnlyMappingSheetDoesNot()
    {
        Assert.True(_sheet.RowsView.CanAddNew);
        Assert.False(new SisoMappingSheetViewModel(_host).RowsView.CanAddNew);
    }

    [Fact]
    public void SisoTypeEdit_UpdatesNameAndCheckLive_AndSaves()
    {
        EntityRowViewModel uav = Row("UAV_Recon_B");

        uav.SisoText = "1:2:222:50:1:0:0";

        Assert.Equal(("UAV, Reconnaissance", "OK", CheckKind.Ok), (uav.SisoName, uav.CheckText, uav.CheckKind));
        Assert.Equal(1, _host.Commits);

        uav.SisoText = "1:2:222:21:1:0:0"; // shared with Helo_Utility_B: fine
        Assert.Equal("OK", uav.CheckText);

        uav.SisoText = "9:9:9:9:9:9:9";
        Assert.Equal(("Not in SISO Entity List", string.Empty), (uav.CheckText, uav.SisoName));
    }

    [Fact]
    public void Autocomplete_RanksAndHighlightsAndPublishesTheTypedText()
    {
        SisoAutocompleteViewModel popup = _sheet.CreateAutocomplete();

        popup.Update("1:2:222:");

        Assert.True(popup.IsOpen);
        Assert.Equal(0, popup.HighlightIndex);
        Assert.Equal("1:2:222:1:3:0:200", popup.HighlightedCode);
        Assert.Equal(("Used by System A", true), (popup.Items[0].UsageText, popup.Items[0].IsCustom));
        Assert.Contains(popup.Items, i => i.Code == "1:2:222:1:3:0:0" && i.UsageText == "Used Here" && i.IsUsedHere);
        Assert.Equal($"From the SISO Entity List · {popup.Items.Count} matches", popup.HeaderText);
        Assert.Equal("1:2:222:", _sheet.CellValue);

        popup.MoveHighlight(1);
        popup.MoveHighlight(-5);
        Assert.Equal(0, popup.HighlightIndex);
    }

    [Fact]
    public void ASisoNameWithLevels_ShowsTheOwnNameFirst_InTheCellAndTheSuggestions()
    {
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:3:0:202"), "Fighter › Type 1 › Trainer");
        EntityRowViewModel uav = Row("UAV_Recon_B");

        uav.SisoText = "1:2:222:1:3:0:202";

        Assert.Equal(("Trainer", "Fighter, Type 1 › Trainer"), (uav.SisoName, uav.SisoFullName));
        Assert.Equal("Fighter, Type 1 › Trainer", _sheet.CellText(uav, _sheet.SisoNameColumn)); // copy keeps the whole name

        SisoAutocompleteViewModel popup = _sheet.CreateAutocomplete();
        popup.Update("trainer");
        SuggestionItemViewModel item = Assert.Single(popup.Items, i => i.Code == "1:2:222:1:3:0:202");
        Assert.Equal(("Trainer", "Fighter, Type 1"), (item.OwnName, item.ContextLine)); // no country names read yet
    }

    [Fact]
    public void Suggestions_LeadTheGreyLineWithTheCountry_AndCountryZeroReadsNoCountry()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string>(), [], new Dictionary<int, string> { [0] = "Other", [222] = "Russia (RUS)" }));
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:1:3:0:202"), "Fighter › Type 1 › Trainer");
        _sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:0:1:0:0:0"), "Fighter");
        SisoAutocompleteViewModel popup = _sheet.CreateAutocomplete();

        popup.Update("1:2:222:1:3:0:202");
        SuggestionItemViewModel trainer = Assert.Single(popup.Items, i => i.Code == "1:2:222:1:3:0:202");
        Assert.Equal("Russia (RUS) · Fighter, Type 1", trainer.ContextLine);
        Assert.Equal("Russia (RUS) · Fighter, Type 1 › Trainer", trainer.HoverText);

        popup.Update("1:2:0:1");
        SuggestionItemViewModel noCountry = Assert.Single(popup.Items, i => i.Code == "1:2:0:1:0:0:0");
        Assert.Equal(("Fighter", "No country"), (noCountry.OwnName, noCountry.ContextLine));
    }

    [Fact]
    public void AddAsCustomEntity_CreatesTheEntryAndTheCellShowsOkCustom()
    {
        SisoAutocompleteViewModel popup = _sheet.CreateAutocomplete();
        popup.Update("1:2:222:1:3:0:201");
        Assert.True(popup.HasNoMatch);
        Assert.True(popup.CanAddAsCustom);
        Assert.Equal("Add \"1:2:222:1:3:0:201\" as Custom Entity", popup.AddAsCustomText);

        Assert.True(popup.AddTypedAsCustom());
        EntityRowViewModel uav = Row("UAV_Recon_B");
        uav.SisoText = "1:2:222:1:3:0:201";

        Assert.Equal("New Custom Entity", _sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("1:2:222:1:3:0:201"))!.Name);
        Assert.Equal(("OK (Custom Entity)", true), (uav.CheckText, uav.IsCustomSiso));
    }

    [Fact]
    public void NumberColumn_RejectsTextWithAMessage()
    {
        EntityRowViewModel fighter = Row("Fighter_Gen4_A");

        fighter[_sample.Rcs.Id] = "abc";

        Assert.Equal("5", fighter[_sample.Rcs.Id]);
        Assert.Equal("RCS must be a number.", Assert.Single(_host.FakeDialogs.Messages).Message);
        Assert.Equal(0, _host.Commits);
    }

    [Fact]
    public void RemoveColumn_AsksInRed_CancelKeepsIt_ConfirmRemovesItWithItsValues()
    {
        CustomColumnViewModel rcs = _sheet.Columns.Single(c => c.Name == "RCS");
        _host.FakeDialogs.Confirmations.Enqueue(false);
        _host.FakeDialogs.Confirmations.Enqueue(true);

        rcs.RemoveCommand.Execute(null);
        Assert.Equal(3, _sample.System("System B").CustomColumns.Count);

        rcs.RemoveCommand.Execute(null);

        (string title, string message, bool isDanger) = _host.FakeDialogs.ConfirmRequests[0];
        Assert.Equal("Remove Column \"RCS\"?", title);
        Assert.Contains("and its 2 values from this system", message, StringComparison.Ordinal);
        Assert.True(isDanger);
        Assert.Equal(["IR", "ABC"], _sheet.Columns.Select(c => c.Name));
        Assert.DoesNotContain(_sample.Workbook.Systems.SelectMany(s => s.Entities), e => e.CustomValues.ContainsKey(rcs.Id));
    }

    [Fact]
    public void TextToNumber_WithValuesThatAreNotNumbers_AsksThenKeepsAndFlagsThem()
    {
        CustomColumnViewModel abc = _sheet.Columns.Single(c => c.Name == "ABC");
        _host.FakeDialogs.Confirmations.Enqueue(true);

        abc.Type = CustomColumnType.Number;

        Assert.Contains("2 values in ABC aren't numbers", _host.FakeDialogs.ConfirmRequests.Single().Message, StringComparison.Ordinal);
        Assert.Equal(CustomColumnType.Number, _sample.Abc.Type);
        EntityRowViewModel fighter = Row("Fighter_Gen4_A");
        Assert.Equal("Lot 1", fighter[abc.Id]);
        Assert.True(fighter.Invalid[abc.Id]);
        Assert.Equal(2, WorkbookValidator.Validate(_sample.Workbook).Count(p => p.Text == WorkbookValidator.NotANumberText));
    }

    [Fact]
    public void TextToNumber_Cancelled_KeepsText()
    {
        CustomColumnViewModel abc = _sheet.Columns.Single(c => c.Name == "ABC");
        _host.FakeDialogs.Confirmations.Enqueue(false);

        abc.Type = CustomColumnType.Number;

        Assert.Equal(CustomColumnType.Text, abc.Type);
    }

    [Fact]
    public void AddColumn_AddsNewColumnNOfTypeText()
    {
        _sheet.AddColumnCommand.Execute(null);
        _sheet.AddColumnCommand.Execute(null);

        Assert.Equal(["New Column 1", "New Column 2"], _sheet.Columns.Skip(3).Select(c => c.Name));
        Assert.All(_sheet.Columns.Skip(3), c => Assert.Equal(CustomColumnType.Text, c.Type));
        Assert.Equal(7, _sheet.SisoTypeColumn);
        Assert.Equal(3, new SystemSheetViewModel(_host, _sample.System("System A")).Columns.Count); // only on this system
    }

    [Fact]
    public void MoveColumns_SavesTheOrder_AndTheCurrentCellKeepsItsColumn()
    {
        _sheet.OnCurrentCellChanged(Row("Fighter_Gen4_A"), 4);
        Assert.Equal(("ABC", "Lot 1"), (_sheet.ColumnName(4), _sheet.CellValue));
        SystemColumn abc = _sheet.ShownColumns[4];
        int commits = _host.Commits;

        _sheet.MoveColumns([.. _sheet.ShownColumns.Where(c => c != abc), abc]);

        Assert.Equal(commits + 1, _host.Commits);
        Assert.Equal((8, "Lot 1"), (_sheet.CurrentColumn, _sheet.CellValue));
        Assert.EndsWith("· ABC", _sheet.NameBox, StringComparison.Ordinal);
        Assert.Equal((4, 7, "ABC"), (_sheet.SisoTypeColumn, _sheet.CheckColumn, _sheet.ColumnName(8)));
        Assert.Equal(8, new SystemSheetViewModel(_host, _sample.System("System B")).ShownColumns.ToList().IndexOf(abc)); // opened again
        Assert.Equal(4, _sample.System("System A").Columns.ToList().FindLastIndex(c => c.Kind == SystemColumnKind.Custom)); // not moved there

        _sheet.MoveColumns([.. _sheet.ShownColumns]);
        Assert.Equal(commits + 1, _host.Commits); // dropped where it was: nothing to save
    }

    [Fact]
    public void ClearCells_AfterAMove_ClearsTheColumnShownThere()
    {
        SystemColumn abc = _sheet.ShownColumns[4];
        _sheet.MoveColumns([abc, .. _sheet.ShownColumns.Where(c => c != abc)]);
        EntityRowViewModel fighter = Row("Fighter_Gen4_A");

        _sheet.ClearCells([(fighter, 0), (fighter, 1), (fighter, _sheet.CheckColumn)]);

        Assert.Equal((string.Empty, "Fighter_Gen4_A", "5"), (fighter[_sample.Abc.Id], fighter.Name, fighter[_sample.Rcs.Id]));
    }

    [Fact]
    public void PendingRow_BecomesAnEntityOnceItHasAName()
    {
        EntityRowViewModel pending = _sheet.CreatePendingRow();
        _sheet.Rows.Add(pending);

        pending.EntityType = "20:150:007:002:000:000:000";
        Assert.Equal("Please type the entity name first.", Assert.Single(_host.FakeDialogs.Messages).Message);

        pending.Name = "UAV_Strike_B";
        pending.EntityType = "20:150:007:002:000:000:000";
        _sheet.OnRowEditEnded();

        Assert.Equal(10, pending.SheetRow);
        Assert.Equal("Not Mapped", pending.CheckText);
        Assert.Equal("20:150:007:002:000:000:000", _sample.Entity("System B", "UAV_Strike_B").EntityType.Value);
    }

    [Fact]
    public void PendingRowWithoutAName_IsDroppedWhenTheRowEditEnds()
    {
        _sheet.Rows.Add(_sheet.CreatePendingRow());

        _sheet.OnRowEditEnded();

        Assert.Equal(9, _sheet.Rows.Count);
    }

    [Fact]
    public void DeleteRows_AsksInRed_AndCancelKeepsTheRow()
    {
        _host.FakeDialogs.Confirmations.Enqueue(false);

        Row("Generic_Fighter").DeleteCommand.Execute(null);

        (string title, string message, bool isDanger) = Assert.Single(_host.FakeDialogs.ConfirmRequests);
        Assert.Equal("Delete “Generic_Fighter”?", title);
        Assert.Contains("Generic_Fighter", message, StringComparison.Ordinal);
        Assert.True(isDanger);
        Assert.Equal(9, _sheet.Rows.Count);
    }

    [Fact]
    public void DeleteRows_Confirmed_RemovesAndRenumbers()
    {
        _host.FakeDialogs.Confirmations.Enqueue(true);

        _sheet.DeleteRows([Row("Fighter_Gen4_A")]);

        Assert.Equal(8, _sheet.Rows.Count);
        Assert.Equal(1, Row("Fighter_Gen4_A_Late").SheetRow);
        Assert.Equal("OK", Row("Fighter_Gen4_A_Late").CheckText);
    }

    [Fact]
    public void DeleteRows_OfTheCurrentCell_EmptiesTheNameBoxAndFormulaBar()
    {
        EntityRowViewModel fighter = Row("Fighter_Gen4_A");
        _sheet.OnCurrentCellChanged(fighter, 0);
        _host.FakeDialogs.Confirmations.Enqueue(true);

        _sheet.DeleteRows([fighter]);

        Assert.Equal((string.Empty, string.Empty, null), (_sheet.NameBox, _sheet.CellValue, _sheet.CurrentItem));
    }

    [Fact]
    public void ClearCells_EmptiesEditableCellsButNeverTheName()
    {
        EntityRowViewModel fighter = Row("Fighter_Gen4_A");

        _sheet.ClearCells([(fighter, 0), (fighter, 1), (fighter, _sheet.SisoTypeColumn)]);

        Assert.Equal(("Fighter_Gen4_A", string.Empty, "Not Mapped"), (fighter.Name, fighter.EntityType, fighter.CheckText));
    }

    [Fact]
    public void ClearCells_ARefusedTypeClear_StopsNothing_AndTheRestIsSaved()
    {
        long system = _sample.System("System B").Id;
        EntityRowViewModel fighter = Row("Fighter_Gen4_A");
        _sample.Workbook.SetEntityType(system, fighter.Entity!.Id, null);
        NativeEntity twin = _sample.Workbook.AddEntity(system, "Fighter_Gen4_A", "20:1:2:0:0:0:0"); // same name, its own type
        var sheet = new SystemSheetViewModel(_host, _sample.System("System B"));
        EntityRowViewModel twinRow = sheet.Rows.Single(r => r.Entity == twin);
        EntityRowViewModel other = sheet.Rows.First(r => r.Name != "Fighter_Gen4_A" && r.Entity?.SisoType is not null);
        int commits = _host.Commits;

        // Clearing the twin's type would give two "Fighter_Gen4_A" with no type: refused, and the next cell still clears.
        sheet.ClearCells([(twinRow, 1), (other, sheet.SisoTypeColumn)]);

        Assert.Equal("20:1:2:0:0:0:0", twin.EntityType.Value);
        Assert.Null(other.Entity!.SisoType);
        Assert.Equal(commits + 1, _host.Commits);
        Assert.Contains("Fighter_Gen4_A", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_ThenImportIntoAnotherSystem_CopiesTheEntities()
    {
        string file = Path.Combine(_folder, "System B.xlsx");
        _host.FakeDialogs.Export = _ => true;
        _host.FakeDialogs.FilesToSave.Enqueue(file);
        _sheet.ExportCommand.Execute(null);
        Assert.Equal("Excel (*.xlsx)|*.xlsx", _host.FakeDialogs.LastSaveFilter); // exports are Excel only

        SimulationSystem copy = _sample.Workbook.AddSystem("System E");
        _sample.AddColumns(copy.Id);
        var target = new SystemSheetViewModel(_host, copy);
        _host.FakeDialogs.FilesToOpen.Enqueue(file);
        target.ImportCommand.Execute(null);

        Assert.Equal(9, target.Rows.Count);
        Assert.Equal("Imported 9 entities.", _host.FakeDialogs.Messages.Last().Message);
        Assert.Equal("5", target.Rows.Single(r => r.Name == "Fighter_Gen4_A")[_sample.Column("System E", "RCS").Id]); // grouped export: not in sheet order
    }

    [Fact]
    public void Export_WritesEveryEntity_EvenWhenTheFiltersHideSome()
    {
        string file = Path.Combine(_folder, "everything.xlsx");
        _sheet.SetFilterCommand.Execute(TagFilter.NotTagged);
        _host.FakeDialogs.Export = export =>
        {
            export.FlatList = true;
            return true;
        };
        _host.FakeDialogs.FilesToSave.Enqueue(file);

        _sheet.ExportCommand.Execute(null);

        List<string> lines = ExcelLines(file);
        Assert.Equal("Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,Kind,Domain,Category,SISO Entity Type,SISO Name,SISO Status,Check", lines[0]);
        Assert.Equal(1 + _sheet.Rows.Count, lines.Count); // the header and every entity, no group rows
    }

    [Fact]
    public void Export_Cancelled_WritesNothing()
    {
        string file = Path.Combine(_folder, "cancelled.xlsx");
        _host.FakeDialogs.FilesToSave.Enqueue(file);

        _sheet.ExportCommand.Execute(null);

        Assert.False(File.Exists(file));
    }

    [Fact]
    public void ImportCsv_WithErrors_ImportsNothingAndListsThem()
    {
        string file = Path.Combine(_folder, "bad.csv");
        File.WriteAllText(file, "Entity Name,Entity Type,SISO Entity Type\r\nFighter_Gen4_A,1:2,1:2:222:1:3:0:0\r\n");
        _host.FakeDialogs.FilesToOpen.Enqueue(file);

        _sheet.ImportCommand.Execute(null);

        (string title, string message) = Assert.Single(_host.FakeDialogs.Messages);
        Assert.Equal("Nothing Was Imported", title);
        Assert.Contains("Line 2", message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(9, _sheet.Rows.Count);
    }

    [Fact]
    public void ImportCsv_WithSomeBadRows_ImportsTheOthersAndListsTheBadOnes()
    {
        string file = Path.Combine(_folder, "mixed.csv");
        File.WriteAllText(file, "Entity Name,Entity Type,SISO Entity Type\r\nGood_1,1:2:3:0:0:0:0,\r\nBad_1,1:x,\r\nGood_2,1:2:3:0:0:0:0,\r\n");
        _host.FakeDialogs.FilesToOpen.Enqueue(file);

        _sheet.ImportCommand.Execute(null);

        (string title, string message) = Assert.Single(_host.FakeDialogs.Messages);
        Assert.Equal("Import Entities", title);
        Assert.StartsWith("Imported 2 entities.", message, StringComparison.Ordinal);
        Assert.Contains("1 row was not imported.", message, StringComparison.Ordinal);
        Assert.Contains("Line 3: Entity Type \"1:x\" is not valid.", message, StringComparison.Ordinal);
        Assert.Equal(11, _sheet.Rows.Count);
        Assert.DoesNotContain(_sheet.Rows, r => r.Name == "Bad_1");
    }

    [Fact]
    public void ImportCsv_WithExtraColumnsAndNoSisoEntityType_ImportsAndLeavesTheExtraColumnsOutQuietly()
    {
        SimulationSystem copy = _sample.Workbook.AddSystem("System E");
        var target = new SystemSheetViewModel(_host, copy);
        string file = Path.Combine(_folder, "extra.csv");
        File.WriteAllText(file, "Entity Name,Owner,Entity Type,Notes\r\nFighter_E,Team 1,20:110:007:003:000:000:000,spare\r\n");
        _host.FakeDialogs.FilesToOpen.Enqueue(file);

        target.ImportCommand.Execute(null);

        Assert.Single(target.Rows);
        Assert.Equal("Imported 1 entity.", _host.FakeDialogs.Messages.Last().Message);
    }

    [Fact]
    public void ExportTemplate_SavesHeadersAndExplainsTextColumns()
    {
        string file = Path.Combine(_folder, "template.xlsx");
        _host.FakeDialogs.FilesToSave.Enqueue(file);

        _sheet.ExportTemplateCommand.Execute(null);

        Assert.Equal(["Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,SISO Entity Type"], ExcelLines(file));
        Assert.Contains("formatted as text", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FormulaBar_ShowsTheCellAndItsSheetRow()
    {
        _sheet.OnCurrentCellChanged(Row("Helo_Attack_B"), _sheet.SisoNameColumn);

        Assert.Equal(("Row 4 · SISO Name", "Attack Helicopter"), (_sheet.NameBox, _sheet.CellValue));
    }

    [Theory]
    [InlineData(1, "1:", null)] // completed with 0: 1:0:0:0:0:0:0
    [InlineData(1, "1::3", "Part 2 is empty. Type a number, or 0.")]
    [InlineData(1, "1:2:3:4:5:6:7:8", "An entity type has at most 7 parts, separated by ':', e.g. 20:110:007:003:000:000:000.")]
    [InlineData(1, "20:110:007:003:000:000:x", "Part 7 must be a number, e.g. 20:110:007:003:000:000:000.")]
    [InlineData(1, "20:110:007:003:000:000:001", null)]
    [InlineData(1, "", null)]
    [InlineData(0, " ", "Entity name is required.")]
    [InlineData(0, "fighter_gen4_a_late", null)] // that name is taken, but with another entity type
    [InlineData(1, "20:110:7:3:1:0:0", null)] // Fighter_Gen4_A_Late's type, under another name
    [InlineData(0, "Fighter_Gen4_A", null)]
    [InlineData(2, "big", "RCS must be a number.")]
    [InlineData(2, "12", null)]
    public void TypedCellText_IsCheckedOnTheCellBeforeItCommits(int column, string text, string? problem)
    {
        Assert.Equal(problem, Row("Fighter_Gen4_A").CheckCellText(column, text)?.Reason);
    }

    [Fact]
    public void Rows_AreGroupedByKindDomainAndCategory_ByDefault()
    {
        Assert.True(_sheet.IsGrouped);
        Assert.Equal(
            ["Fighter_Gen4_A", "Fighter_Gen4_A_Late", "Fighter_Gen4_C", "Helo_Attack_B", "Helo_Utility_B", "Generic_Fighter", "Generic_Land", "Truck_Cargo_B", "UAV_Recon_B"],
            Shown().Select(r => r.Name));

        var kinds = _sheet.RowsView.Groups!.Cast<CollectionViewGroup>().ToList();
        Assert.Equal(["Kind 1", "No SISO type in the list"], kinds.Select(g => g.Name));
        CollectionViewGroup air = Assert.Single(kinds[0].Items.Cast<CollectionViewGroup>());
        Assert.Equal("Domain 1:2", air.Name);
        Assert.Equal(
            [("Category 1:2:*:1", 3), ("Category 1:2:*:20", 1), ("Category 1:2:*:21", 1)],
            air.Items.Cast<CollectionViewGroup>().Select(g => ((string)g.Name, g.ItemCount)));
    }

    [Fact]
    public void GroupOff_ShowsTheRowsInSheetOrder()
    {
        _sheet.IsGrouped = false;

        Assert.Null(_sheet.RowsView.Groups);
        Assert.Equal(_sample.System("System B").Entities.Select(e => e.Name), Shown().Select(r => r.Name));

        _sheet.IsGrouped = true;
        Assert.Equal("Fighter_Gen4_A", Shown()[0].Name);
    }

    [Fact]
    public void ARowMappedToAnotherType_MovesToThatGroup_OnceItsEditEnds()
    {
        Row("Generic_Land").SisoText = "1:1:222:1:1:0:0";
        _sheet.OnRowEditEnded();

        // Land (Domain 1:1) comes before Air (Domain 1:2).
        Assert.Equal("Generic_Land", Shown()[0].Name);
        Assert.Equal(("Kind 1", "Domain 1:1", "Category 1:1:*:1"), (Row("Generic_Land").GroupKind, Row("Generic_Land").GroupDomain, Row("Generic_Land").GroupCategory));
    }

    [Fact]
    public void EntityTypeCell_RefusesATypeThatTheSameNameAlreadyHas()
    {
        // A second Fighter_Gen4_A is fine with its own type; Fighter_Gen4_A's row may not take that type too.
        _sample.Workbook.AddEntity(_sample.System("System B").Id, "fighter_gen4_a", "20:110:007:003:009:000:000");

        Assert.Equal(
            "System B already has an entity called \"Fighter_Gen4_A\" with the entity type 20:110:7:3:9:0:0. The same name needs a different entity type.",
            Row("Fighter_Gen4_A").CheckCellText(1, "20:110:7:3:9:0:0")?.Reason);
        Assert.Null(Row("Fighter_Gen4_A").CheckCellText(1, "20:110:007:003:008:000:000")?.Reason);
    }

    [Fact]
    public void OnTheAddRow_TheNameComesFirst_AndABlankNameIsFine()
    {
        EntityRowViewModel pending = _sheet.CreatePendingRow();

        Assert.Null(pending.CheckCellText(0, string.Empty));
        Assert.Equal(Resources.Strings.TypeNameFirst, pending.CheckCellText(1, "1:2")?.Reason);
        Assert.Null(pending.CheckCellText(1, string.Empty));
    }

    [Fact]
    public void Search_WhileACellIsBeingEdited_EndsTheEditFirst_SoTheSearchAppliesAtOnce()
    {
        _sheet.RowsView.EditItem(_sheet.Rows.First(r => r.Name == "Fighter_Gen4_C"));
        int endEditRequests = 0;
        _sheet.EndEditRequested += (_, _) =>
        {
            endEditRequests++;
            _sheet.RowsView.CommitEdit();
        };

        _sheet.SearchText = "helo";

        Assert.Equal(1, endEditRequests);
        Assert.Equal(["Helo_Attack_B", "Helo_Utility_B"], ShownNames());
    }

    [Fact]
    public void IsCurrentRowUnmapped_OnlyForABlankSisoEntityType_NotAnInvalidOne()
    {
        _sheet.OnCurrentCellChanged(Row("Truck_Cargo_B"), 0); // left blank
        Assert.True(_sheet.IsCurrentRowUnmapped);

        _sheet.OnCurrentCellChanged(Row("Fighter_Gen4_A"), 0); // mapped
        Assert.False(_sheet.IsCurrentRowUnmapped);

        _sheet.SetSisoText(Row("Fighter_Gen4_A"), "9:9");     // not a valid code
        Assert.False(_sheet.IsCurrentRowUnmapped);
    }

    [Fact]
    public void Import_EndsTheCellEditFirst_BecauseItReloadsEveryRow()
    {
        int requests = 0;
        _sheet.EndEditRequested += (_, _) => requests++;
        _host.FakeDialogs.FilesToOpen.Enqueue(null); // the Open dialog is cancelled

        _sheet.ImportCommand.Execute(null);

        Assert.Equal(1, requests);
    }

    [Fact]
    public void Import_WhileACellRefusesItsValue_DoesNotStart()
    {
        _sheet.RowsView.EditItem(Row("Fighter_Gen4_A")); // the grid keeps the edit: the cell refused what was typed
        _host.FakeDialogs.FilesToOpen.Enqueue("never asked for");

        _sheet.ImportCommand.Execute(null);

        Assert.Single(_host.FakeDialogs.FilesToOpen);
        Assert.True(_sheet.RowsView.IsEditingItem);
    }

    [Fact]
    public void Search_FindsNamesOwnTypesAndSisoTypes()
    {
        _sheet.SearchText = "helo";
        Assert.Equal(["Helo_Attack_B", "Helo_Utility_B"], ShownNames());

        _sheet.SearchText = "1:2:225";
        Assert.Equal(["Fighter_Gen4_C"], ShownNames());

        _sheet.SearchText = "20:150";
        Assert.Equal(["UAV_Recon_B"], ShownNames());
        Assert.True(_sheet.IsFiltered);

        _sheet.SearchText = "20:110:007"; // leading zeros as typed in the entity type
        Assert.Equal(["Fighter_Gen4_A", "Fighter_Gen4_A_Late"], ShownNames());
    }

    [Fact]
    public void TheCodeFilter_UsesEachEntitysSisoType_AndChipsAndClearAllWork()
    {
        _sheet.CodeFilter.KindFilter = 1;
        _sheet.CodeFilter.DomainFilter = 2;
        _sheet.CodeFilter.CountryFilter = 225;

        Assert.Equal(["Fighter_Gen4_C"], ShownNames());
        Assert.Equal(["Kind: 1", "Domain: 2", "Country: 225"], _sheet.ActiveFilters.Select(c => c.Text));
        Assert.Equal("1 of 9", _sheet.ShownCountText);

        _sheet.SetFilterCommand.Execute(TagFilter.Tagged);
        Assert.Contains("SISO Tag: Tagged", _sheet.ActiveFilters.Select(c => c.Text));

        _sheet.ClearAllFiltersCommand.Execute(null);

        Assert.Equal((TagFilter.All, SisoCodeFilterViewModel.AnyValue, false), (_sheet.Filter, _sheet.CodeFilter.KindFilter, _sheet.IsFiltered));
        Assert.Equal(9, ShownNames().Count);
    }

    [Fact]
    public void SisoStatus_ShowsWhatSisoHasDeprecated_AndFilters()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string>(), [], new Dictionary<int, string> { [225] = "United States of America (USA)" }, deprecatedCountries: new HashSet<int> { 225 }));
        _sheet.RefreshStatuses();

        Assert.Equal(("Country Deprecated", true), (Row("Fighter_Gen4_C").StatusText, Row("Fighter_Gen4_C").IsNotCurrent));
        Assert.Equal("Country 225 (United States of America (USA)) is deprecated in SISO-REF-010.", Row("Fighter_Gen4_C").StatusTip);
        Assert.Equal("Current", Row("Fighter_Gen4_A").StatusText);
        Assert.Equal(string.Empty, Row("UAV_Recon_B").StatusText); // no SISO type
        Assert.Equal("Country Deprecated", _sheet.CellText(Row("Fighter_Gen4_C"), _sheet.SisoStatusColumn));
        Assert.Equal(("SISO Status", "Check"), (_sheet.ColumnName(_sheet.SisoStatusColumn), _sheet.ColumnName(_sheet.CheckColumn)));
        Assert.Equal(("Current (4)", "Deprecated (1)"), (_sheet.CurrentLabel, _sheet.DeprecatedLabel));

        _sheet.SetStatusCommand.Execute(StatusFilter.Deprecated);

        Assert.Equal(["Fighter_Gen4_C"], ShownNames());
        Assert.Contains("SISO Status: Deprecated", _sheet.ActiveFilters.Select(c => c.Text));
    }

    private List<string> ShownNames() => Shown().Where(r => !r.IsPending).Select(r => r.Name).ToList();

    [Fact]
    public void CopyFailed_SaysSoInPlainWords_NotTheSystemsErrorText()
    {
        _sheet.ShowCopyFailed("OpenClipboard Failed (0x800401D0 (CLIPBRD_E_CANT_OPEN))");

        (string title, string message) = Assert.Single(_host.FakeDialogs.Messages);
        Assert.Equal((Strings.CopyFailedTitle, Strings.CopyFailedMessage), (title, message));
        Assert.DoesNotContain("0x800401D0", message, StringComparison.Ordinal);
    }

    private EntityRowViewModel Row(string name) => _sheet.Rows.Single(r => r.Name == name);

    /// <summary>An exported Excel file's rows, each as its cells' text joined with commas.</summary>
    private static List<string> ExcelLines(string file)
    {
        using var document = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(file, isEditable: false);
        return document.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<DocumentFormat.OpenXml.Spreadsheet.Row>()
            .Select(r => string.Join(",", r.Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>().Select(c => c.InnerText)))
            .ToList();
    }

    private List<EntityRowViewModel> Shown() => _sheet.RowsView.Cast<EntityRowViewModel>().ToList();
}
