using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

/// <summary>Ctrl+V with blocks copied from Excel, on each sheet.</summary>
public sealed class SheetPasteTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly FakeSheetHost _host;
    private readonly SystemSheetViewModel _systemB;

    public SheetPasteTests()
    {
        _host = new FakeSheetHost(_sample.Workbook);
        _systemB = new SystemSheetViewModel(_host, _sample.System("System B"));
    }

    [Fact]
    public void Block_GoesInFromTheTopLeftCell_SkipsReadOnlyCells_AndSavesOnce()
    {
        _systemB.PasteText("1:2:222:50:1:0:0\tignored\r\n1:1:222:1:1:0:0\tignored\r\n", [(Row("UAV_Recon_B"), _systemB.SisoTypeColumn)]);

        Assert.Equal(("OK", "OK"), (Row("UAV_Recon_B").CheckText, Row("Truck_Cargo_B").CheckText));
        Assert.Equal("UAV, Reconnaissance", Row("UAV_Recon_B").SisoName);
        Assert.Equal(1, _host.Commits);
        (string title, string message) = Assert.Single(_host.FakeDialogs.Messages);
        Assert.Equal("Paste", title);
        Assert.Contains("2 Cells Pasted.", message, StringComparison.Ordinal);
        Assert.Contains("2 Read-Only Cells Were Skipped.", message, StringComparison.Ordinal);
    }

    [Fact]
    public void CleanPaste_IsSilent()
    {
        _systemB.PasteText("20:150:007:009:000:000:000\r\n", [(Row("UAV_Recon_B"), 1)]);

        Assert.Equal("20:150:007:009:000:000:000", Row("UAV_Recon_B").EntityType);
        Assert.Empty(_host.FakeDialogs.Messages);
    }

    [Fact]
    public void RowsBelowTheLast_BecomeNewEntities_WhenThePasteStartsAtEntityName()
    {
        _systemB.PasteText("Tank_B\t10:110:007:001:000:000:000\r\nTank_B2\t10:110:007:002:000:000:000\r\n", [(null, 0)]);

        Assert.Equal(11, _systemB.Rows.Count);
        Assert.Equal("10:110:007:002:000:000:000", _sample.Entity("System B", "Tank_B2").EntityType.Value);
        Assert.Equal((11, 12), (Row("Tank_B").SheetRow!.Value, Row("Tank_B2").SheetRow!.Value));
        Assert.Empty(_host.FakeDialogs.Messages);
    }

    [Fact]
    public void RowsBelowTheLast_NotStartingAtEntityName_AreRefused()
    {
        _systemB.PasteText("a\r\nb\r\nc\r\n", [(Row("Generic_Fighter"), 4)]);

        Assert.Equal(9, _systemB.Rows.Count);
        string message = Assert.Single(_host.FakeDialogs.Messages).Message;
        Assert.Contains("2 Cells Pasted.", message, StringComparison.Ordinal);
        Assert.Contains("Start The Paste In The Entity Name Column", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Outside", message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectedValues_AreListedByCell_AndNothingIsSavedWhenNoneWentIn()
    {
        _systemB.PasteText("abc\r\nxyz\r\n", [(Row("Fighter_Gen4_A"), 2)]);

        string message = Assert.Single(_host.FakeDialogs.Messages).Message;
        Assert.Contains("2 Values Were Not Pasted:", message, StringComparison.Ordinal);
        Assert.Contains("Row 2 · RCS (dBsm): RCS Needs A Number.", message, StringComparison.Ordinal);
        Assert.Equal("5", Row("Fighter_Gen4_A")[_sample.Rcs.Id]);
        Assert.Equal(0, _host.Commits);
    }

    [Fact]
    public void OneValue_FillsEverySelectedCell()
    {
        _systemB.PasteText("Lot 9", [(Row("Fighter_Gen4_C"), 4), (Row("Helo_Attack_B"), 4), (Row("Helo_Utility_B"), 4)]);

        Assert.Equal(["Lot 9", "Lot 9", "Lot 9"], ((string[])["Fighter_Gen4_C", "Helo_Attack_B", "Helo_Utility_B"]).Select(n => Row(n)[_sample.Abc.Id]));
    }

    [Fact]
    public void Paste_FollowsTheRowsShown()
    {
        _systemB.SetFilterCommand.Execute(TagFilter.NotTagged);

        _systemB.PasteText("1:2:222:50:1:0:0\r\n1:1:222:1:1:0:0\r\n", [(Row("UAV_Recon_B"), _systemB.SisoTypeColumn)]);

        Assert.Equal("1:1:222:1:1:0:0", Row("Truck_Cargo_B").SisoText);
        Assert.Equal("1:2:225:1:2:0:0", Row("Fighter_Gen4_C").SisoText);
    }

    [Fact]
    public void UnreadableText_IsExplained()
    {
        _systemB.PasteText("\"open", [(Row("UAV_Recon_B"), 0)]);

        Assert.StartsWith("The Copied Text Could Not Be Read As Cells:", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SisoList_PastesCustomNames_AndSkipsImportedRows()
    {
        var list = new SisoListSheetViewModel(_host);
        SisoEntryRowViewModel first = list.Rows.Single(r => r.Code == "1:1:222:28:1:0:200");
        int index = list.Rows.IndexOf(first);

        list.PasteText("SAM Decoy\r\nSomething\r\n", [(first, SisoListSheetViewModel.NameColumn)]);

        Assert.Equal("SAM Decoy", _sample.Workbook.SisoList.FindCustom(SisoEntityType.Parse("1:1:222:28:1:0:200"))!.Name);
        Assert.False(list.Rows[index + 1].IsCustom);
        Assert.Contains("1 Read-Only Cells Were Skipped.", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Mapping_PastedNameSetsTheOverride_AndPastingBackWhatIsShownChangesNothing()
    {
        var mapping = new SisoMappingSheetViewModel(_host);
        MappingRowViewModel fighter = mapping.Rows.Single(r => r.CodeText == "1:2:222:1:3:0:0");
        int overrides = _sample.Workbook.Overrides.Count();

        mapping.PasteText("Fighter_RedA\tignored\tFighter_Gen4_A_Late  (Chosen Of 2)", [(fighter, SisoMappingSheetViewModel.EntityNameColumn(0))]);

        Assert.Equal("Fighter_RedA", fighter.Cells[0].DisplayText);
        Assert.Equal("Fighter_Gen4_A_Late  (Chosen Of 2)", fighter.Cells[1].DisplayText);
        Assert.Equal(overrides, _sample.Workbook.Overrides.Count());
    }

    [Fact]
    public void Mapping_UnknownEntityName_IsRefused()
    {
        var mapping = new SisoMappingSheetViewModel(_host);
        MappingRowViewModel fighter = mapping.Rows.Single(r => r.CodeText == "1:2:222:1:3:0:0");

        mapping.PasteText("Nobody", [(fighter, SisoMappingSheetViewModel.EntityNameColumn(1))]);

        Assert.Contains("System B Has No Entity Named “Nobody”.", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
    }

    private EntityRowViewModel Row(string name) => _systemB.Rows.Single(r => r.Name == name);
}
