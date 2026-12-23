using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Sheets;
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
        _systemB = new SystemSheetViewModel(_host, _sample.System("System B")) { IsGrouped = false }; // sheet order: paste follows the rows shown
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
        Assert.Contains("2 cells pasted.", message, StringComparison.Ordinal);
        Assert.Contains("2 read-only cells were skipped.", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Paste_FollowsADraggedOrder_NameAndTypeWhereverTheyAre()
    {
        SystemColumn[] c = [.. _systemB.ShownColumns]; // Entity Name, Entity Type, RCS, IR, ABC, SISO Entity Type…
        _systemB.MoveColumns([c[4], c[1], c[2], c[0], c[3], .. c[5..]]); // ABC, Entity Type, RCS, Entity Name, IR…

        // The first row takes another entity's name with a new type, allowed only as a pair; the second is a new entity.
        _systemB.PasteText("Lot 7\t20:9:9:0:0:0:0\t1\tFighter_Gen4_A\t2\r\n", [(Row("Truck_Cargo_B"), 0)]);
        _systemB.PasteText("Lot 8\t20:8:8:0:0:0:0\t3\tAdded\t4\r\n", [(null, 0)]);

        Assert.Empty(_host.FakeDialogs.Messages);
        NativeEntity[] pasted = [.. _sample.System("System B").Entities.Where(e => e.EntityType.Value is "20:9:9:0:0:0:0" or "20:8:8:0:0:0:0")];
        Assert.Equal(["Fighter_Gen4_A Lot 7 1 2", "Added Lot 8 3 4"], pasted.Select(e => $"{e.Name} {e.CustomValues[_sample.Abc.Id]} {e.CustomValues[_sample.Rcs.Id]} {e.CustomValues[_sample.Ir.Id]}"));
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
        Assert.Equal((10, 11), (Row("Tank_B").SheetRow!.Value, Row("Tank_B2").SheetRow!.Value));
        Assert.Empty(_host.FakeDialogs.Messages);
    }

    [Fact]
    public void RowsBelowTheLast_NotStartingAtEntityName_AreRefused()
    {
        _systemB.PasteText("a\r\nb\r\nc\r\n", [(Row("Generic_Fighter"), 4)]);

        Assert.Equal(9, _systemB.Rows.Count);
        string message = Assert.Single(_host.FakeDialogs.Messages).Message;
        Assert.Contains("2 cells pasted.", message, StringComparison.Ordinal);
        Assert.Contains("Please start the paste in the Entity Name column", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Outside", message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectedValues_AreListedByCell_AndNothingIsSavedWhenNoneWentIn()
    {
        _systemB.PasteText("abc\r\nxyz\r\n", [(Row("Fighter_Gen4_A"), 2)]);

        string message = Assert.Single(_host.FakeDialogs.Messages).Message;
        Assert.Contains("2 values weren't pasted:", message, StringComparison.Ordinal);
        Assert.Contains("Row 1 · RCS (dBsm): RCS must be a number.", message, StringComparison.Ordinal); // Fighter_Gen4_A
        Assert.Contains("Row 2 · RCS (dBsm): RCS must be a number.", message, StringComparison.Ordinal); // Fighter_Gen4_A_Late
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

        Assert.StartsWith("The copied text couldn't be pasted:", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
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
        Assert.Contains("1 read-only cell was skipped.", Assert.Single(_host.FakeDialogs.Messages).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NameAndType_PastedOverARow_AreCheckedTogether_SoASharedNameWithItsOwnTypeGoesIn()
    {
        long system = _sample.System("System B").Id;
        _sample.Workbook.SetEntityType(system, Row("UAV_Recon_B").Entity!.Id, null);
        _sample.Workbook.SetEntityType(system, Row("Truck_Cargo_B").Entity!.Id, null);

        // One at a time, the rename would be checked against the row's old (blank) type, and refused.
        _systemB.PasteText("UAV_Recon_B\t20:1:2:0:0:0:0\r\n", [(Row("Truck_Cargo_B"), 0)]);

        Assert.Empty(_host.FakeDialogs.Messages);
        Assert.Equal(2, _systemB.Rows.Count(r => r.Name == "UAV_Recon_B"));
        Assert.Contains(_systemB.Rows, r => r.Name == "UAV_Recon_B" && r.EntityType == "20:1:2:0:0:0:0");
    }

    [Fact]
    public void NewRow_WithAnInvalidType_SaysTheTypeIsWrong_NotThatTheNameIsTaken()
    {
        _sample.Workbook.SetEntityType(_sample.System("System B").Id, Row("UAV_Recon_B").Entity!.Id, null);

        _systemB.PasteText("UAV_Recon_B\t20:x:1\r\n", [(null, 0)]);

        string message = Assert.Single(_host.FakeDialogs.Messages).Message;
        Assert.Contains("20:x:1", message, StringComparison.Ordinal);
        Assert.DoesNotContain("already has", message, StringComparison.Ordinal);
    }

    private EntityRowViewModel Row(string name) => _systemB.Rows.Single(r => r.Name == name);
}
