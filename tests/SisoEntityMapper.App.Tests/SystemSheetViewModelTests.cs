using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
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
    public void TagCounts_AreForTheWholeSystem_AndFallbackTargetsAreNeverNotTagged()
    {
        Assert.Equal(("All (9)", "Tagged (5)", "Not Tagged (2)"), (_sheet.AllLabel, _sheet.TaggedLabel, _sheet.NotTaggedLabel));
        Assert.Equal("9 Of 9 Entities Shown · 3 Custom Columns", _sheet.StatusText);

        _sheet.SetFilterCommand.Execute(TagFilter.NotTagged);

        Assert.Equal(["UAV_Recon_B", "Truck_Cargo_B"], Shown().Select(r => r.Name));
        Assert.Equal("2 Of 9 Entities Shown · 3 Custom Columns", _sheet.StatusText);
        Assert.Equal("Not Tagged (2)", _sheet.NotTaggedLabel);
    }

    [Fact]
    public void EditedRow_StaysVisibleUntilTheSelectionLeavesIt()
    {
        _sheet.SetFilterCommand.Execute(TagFilter.NotTagged);
        EntityRowViewModel uav = Row("UAV_Recon_B");
        _sheet.OnCurrentCellChanged(uav, _sheet.SisoTypeColumn);

        uav.SisoText = "1:2:222:50:1:0:0";

        Assert.Contains(uav, Shown());
        Assert.Equal("Not Tagged (1)", _sheet.NotTaggedLabel);

        _sheet.OnCurrentCellChanged(Row("Truck_Cargo_B"), 0);

        Assert.DoesNotContain(uav, Shown());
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
    public void EverySheet_OffersTheAddRow()
    {
        Assert.True(_sheet.RowsView.CanAddNew);
        Assert.True(new SisoListSheetViewModel(_host).RowsView.CanAddNew);
        Assert.True(new SisoMappingSheetViewModel(_host).RowsView.CanAddNew);
    }

    [Fact]
    public void SisoTypeEdit_UpdatesNameAndCheckLive_AndSaves()
    {
        EntityRowViewModel uav = Row("UAV_Recon_B");

        uav.SisoText = "1:2:222:50:1:0:0";

        Assert.Equal(("UAV, Reconnaissance", "OK", CheckKind.Ok), (uav.SisoName, uav.CheckText, uav.CheckKind));
        Assert.Equal(1, _host.Commits);

        uav.SisoText = "1:2:222:21:1:0:0";
        Assert.Equal("Collision (Row 6)", uav.CheckText);

        uav.SisoText = "9:9:9:9:9:9:9";
        Assert.Equal(("Not In SISO Entity List", string.Empty), (uav.CheckText, uav.SisoName));
    }

    [Fact]
    public void Autocomplete_RanksAndHighlightsAndPublishesTheTypedText()
    {
        SisoAutocompleteViewModel popup = _sheet.CreateAutocomplete();

        popup.Update("1:2:222:");

        Assert.True(popup.IsOpen);
        Assert.Equal(0, popup.HighlightIndex);
        Assert.Equal("1:2:222:1:3:0:200", popup.HighlightedCode);
        Assert.Equal(("Used By System A", true), (popup.Items[0].UsageText, popup.Items[0].IsCustom));
        Assert.Contains(popup.Items, i => i.Code == "1:2:222:1:3:0:0" && i.UsageText == "Used Here" && i.IsUsedHere);
        Assert.StartsWith("From SISO Entity List (Imported + Custom) · Showing 7 Of ", popup.HeaderText, StringComparison.Ordinal);
        Assert.Equal("1:2:222:", _sheet.CellValue);

        popup.MoveHighlight(1);
        popup.MoveHighlight(-5);
        Assert.Equal(0, popup.HighlightIndex);
    }

    [Fact]
    public void AddAsCustomEntity_CreatesTheEntryAndTheCellShowsOkCustom()
    {
        SisoAutocompleteViewModel popup = _sheet.CreateAutocomplete();
        popup.Update("1:2:222:1:3:0:201");
        Assert.True(popup.HasNoMatch);
        Assert.True(popup.CanAddAsCustom);
        Assert.Equal("Add \"1:2:222:1:3:0:201\" As Custom Entity…", popup.AddAsCustomText);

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
        Assert.Equal("RCS Needs A Number.", Assert.Single(_host.FakeDialogs.Messages).Message);
        Assert.Equal(0, _host.Commits);
    }

    [Fact]
    public void RemoveColumn_AsksInRed_CancelKeepsIt_ConfirmRemovesItsValuesEverywhere()
    {
        CustomColumnViewModel rcs = _sheet.Columns.Single(c => c.Name == "RCS");
        _host.FakeDialogs.Confirmations.Enqueue(false);
        _host.FakeDialogs.Confirmations.Enqueue(true);

        rcs.RemoveCommand.Execute(null);
        Assert.Equal(3, _sample.Workbook.CustomColumns.Count);

        rcs.RemoveCommand.Execute(null);

        (string title, string message, bool isDanger) = _host.FakeDialogs.ConfirmRequests[0];
        Assert.Equal("Remove Column \"RCS\"?", title);
        Assert.Contains("In All Systems (3 Values)", message, StringComparison.Ordinal);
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

        Assert.Contains("2 Values In ABC Are Not Numbers", _host.FakeDialogs.ConfirmRequests.Single().Message, StringComparison.Ordinal);
        Assert.Equal(CustomColumnType.Number, _sample.Workbook.CustomColumns.Single(c => c.Name == "ABC").Type);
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
    }

    [Fact]
    public void PendingRow_BecomesAnEntityOnceItHasAName()
    {
        EntityRowViewModel pending = _sheet.CreatePendingRow();
        _sheet.Rows.Add(pending);

        pending.EntityType = "20:150:007:002:000:000:000";
        Assert.Equal("Type The Entity Name First; It Creates The Row.", Assert.Single(_host.FakeDialogs.Messages).Message);

        pending.Name = "UAV_Strike_B";
        pending.EntityType = "20:150:007:002:000:000:000";
        _sheet.OnRowEditEnded();

        Assert.Equal(11, pending.SheetRow);
        Assert.Equal("No SISO Type", pending.CheckText);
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
    public void DeleteRows_NamesTheOverrideAndRules_AndCancelKeepsTheRow()
    {
        _host.FakeDialogs.Confirmations.Enqueue(false);

        Row("Generic_Fighter").DeleteCommand.Execute(null);

        (string title, string message, bool isDanger) = Assert.Single(_host.FakeDialogs.ConfirmRequests);
        Assert.Equal("Delete “Generic_Fighter”?", title);
        Assert.Contains("Generic_Fighter Is Chosen In 0 Overrides And Is The Target Of 1 Fallback Rules", message, StringComparison.Ordinal);
        Assert.True(isDanger);
        Assert.Equal(9, _sheet.Rows.Count);
    }

    [Fact]
    public void DeleteRows_Confirmed_RemovesAndRenumbers()
    {
        _host.FakeDialogs.Confirmations.Enqueue(true);

        _sheet.DeleteRows([Row("Fighter_Gen4_A")]);

        Assert.Equal(8, _sheet.Rows.Count);
        Assert.Equal(2, Row("Fighter_Gen4_A_Late").SheetRow);
        Assert.Equal("OK", Row("Fighter_Gen4_A_Late").CheckText);
    }

    [Fact]
    public void ClearCells_EmptiesEditableCellsButNeverTheName()
    {
        EntityRowViewModel fighter = Row("Fighter_Gen4_A");

        _sheet.ClearCells([(fighter, 0), (fighter, 1), (fighter, _sheet.SisoTypeColumn)]);

        Assert.Equal(("Fighter_Gen4_A", string.Empty, "No SISO Type"), (fighter.Name, fighter.EntityType, fighter.CheckText));
    }

    [Fact]
    public void ToggleFallbackTarget_MarksAndUnmarks()
    {
        EntityRowViewModel truck = Row("Truck_Cargo_B");
        Assert.Equal("Mark As Fallback Target", truck.FallbackTargetMenuText);

        truck.ToggleFallbackTargetCommand.Execute(null);

        Assert.Equal(("Fallback Target", "Unmark Fallback Target"), (truck.CheckText, truck.FallbackTargetMenuText));
        Assert.Equal("Not Tagged (1)", _sheet.NotTaggedLabel);
    }

    [Fact]
    public void ExportCsv_ThenImportIntoAnotherSystem_CopiesTheEntities()
    {
        string file = Path.Combine(_folder, "System B.csv");
        _host.FakeDialogs.FilesToSave.Enqueue(file);
        _sheet.ExportCsvCommand.Execute(null);

        SimulationSystem copy = _sample.Workbook.AddSystem("System E");
        var target = new SystemSheetViewModel(_host, copy);
        _host.FakeDialogs.FilesToOpen.Enqueue(file);
        target.ImportCsvCommand.Execute(null);

        Assert.Equal(9, target.Rows.Count);
        Assert.Equal("Imported 9 Entities.", _host.FakeDialogs.Messages.Last().Message);
        Assert.Equal("5", target.Rows[0][_sample.Rcs.Id]);
    }

    [Fact]
    public void ImportCsv_WithErrors_ImportsNothingAndListsThem()
    {
        string file = Path.Combine(_folder, "bad.csv");
        File.WriteAllText(file, "Entity Name,Entity Type,SISO Entity Type\r\nFighter_Gen4_A,1:2,1:2:222:1:3:0:0\r\n");
        _host.FakeDialogs.FilesToOpen.Enqueue(file);

        _sheet.ImportCsvCommand.Execute(null);

        (string title, string message) = Assert.Single(_host.FakeDialogs.Messages);
        Assert.Equal("Nothing Was Imported", title);
        Assert.Contains("Line 2", message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(9, _sheet.Rows.Count);
    }

    [Fact]
    public void ExportCsvTemplate_SavesHeadersAndExplainsTextColumns()
    {
        string file = Path.Combine(_folder, "template.csv");
        _host.FakeDialogs.FilesToSave.Enqueue(file);

        _sheet.ExportCsvTemplateCommand.Execute(null);

        Assert.StartsWith("Entity Name,Entity Type,RCS (dBsm)", File.ReadAllText(file).TrimStart('﻿'), StringComparison.Ordinal);
        Assert.Contains("Format The Entity Type And SISO Entity Type Columns As Text", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FormulaBar_ShowsTheCellAndItsSheetRow()
    {
        _sheet.OnCurrentCellChanged(Row("Helo_Attack_B"), _sheet.SisoNameColumn);

        Assert.Equal(("Row 5 · SISO Name", "Attack Helicopter"), (_sheet.NameBox, _sheet.CellValue));
    }

    private EntityRowViewModel Row(string name) => _sheet.Rows.Single(r => r.Name == name);

    private List<EntityRowViewModel> Shown() => _sheet.RowsView.Cast<EntityRowViewModel>().ToList();
}
