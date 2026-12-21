using System.Windows.Data;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;

namespace SisoEntityMapper.App.Tests;

/// <summary>Kind › Domain › Category grouping on SISO Mapping and the SISO Entity List, and the open/closed state every grouped sheet keeps.</summary>
public sealed class GroupingTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly FakeSheetHost _host;

    public GroupingTests()
    {
        _host = new FakeSheetHost(_sample.Workbook);
    }

    [Fact]
    public void Expansion_KeysAGroupByItsCode_SoARenamedGroupKeepsItsState()
    {
        var state = new GroupExpansion(collapsedByDefault: false, ["Old name · Category 1:2:*:50"]); // as saved before

        Assert.False(state.IsExpanded("Drone · Category 1:2:*:50"));
        Assert.Equal(["Category 1:2:*:50"], state.Toggled);
        state.Set("Drone · Category 1:2:*:50", expanded: true);
        Assert.Empty(state.Toggled);
        Assert.Equal("No SISO type in the list", GroupExpansion.KeyOf("No SISO type in the list"));
    }

    [Fact]
    public void Expansion_OpensByDefault_OrClosed_AndKeepsOnlyWhatWasTurned()
    {
        var open = new GroupExpansion(collapsedByDefault: false);
        var closed = new GroupExpansion(collapsedByDefault: true);
        int saves = 0;
        open.Changed += (_, _) => saves++;

        Assert.True(open.IsExpanded("Kind 1"));
        Assert.False(closed.IsExpanded("Kind 1"));
        Assert.True(closed.IsExpanded(string.Empty)); // a level the group doesn't have

        open.Set("Kind 1", expanded: false);
        open.Set("Kind 1", expanded: false); // no change, no save
        closed.Set("Kind 1", expanded: true);

        Assert.Equal(["Kind 1"], open.Toggled);
        Assert.Equal(["Kind 1"], closed.Toggled);
        Assert.Equal(1, saves);
        open.Set("Kind 1", expanded: true);
        Assert.Empty(open.Toggled);
    }

    [Fact]
    public void Expansion_WhileSearching_ShowsEveryGroup_AndSavesNothing()
    {
        var closed = new GroupExpansion(collapsedByDefault: true, ["Kind 1"]);
        int saves = 0;
        closed.Changed += (_, _) => saves++;

        closed.ShowAll = true;
        Assert.True(closed.IsExpanded("Kind 2"));
        closed.Set("Kind 2", expanded: false); // closed during the search
        Assert.False(closed.IsExpanded("Kind 2"));

        closed.ShowAll = false;
        Assert.Equal((true, false, 0), (closed.IsExpanded("Kind 1"), closed.IsExpanded("Kind 2"), saves)); // as saved
    }

    [Fact]
    public void Expand_OpensTheGroupsARowSitsIn_AndSavesIt()
    {
        var closed = new GroupExpansion(collapsedByDefault: true);
        int saves = 0;
        closed.Changed += (_, _) => saves++;

        closed.Expand(["Kind 1", "Domain 1:2", string.Empty]);

        Assert.Equal((true, true, 1), (closed.IsExpanded("Kind 1"), closed.IsExpanded("Domain 1:2"), saves));
    }

    [Fact]
    public void SisoMapping_IsGroupedByTheTypesKindDomainAndCategory_AllOpen()
    {
        var sheet = new SisoMappingSheetViewModel(_host);

        Assert.True(sheet.IsGrouped);
        Assert.True(sheet.RowsAreTypes);
        Assert.Equal(["Kind 1"], Groups(sheet.RowsView.Groups).Select(g => g.Name)); // every mapped type of the sample is a platform in the list
        Assert.True(sheet.GroupState!.IsExpanded("Kind 1"));

        // Category 1 of Air holds both countries' fighters, together.
        CollectionViewGroup air = Groups(Groups(sheet.RowsView.Groups)[0].Items).Single(g => (string)g.Name == "Domain 1:2");
        CollectionViewGroup fighters = Groups(air.Items).Single(g => (string)g.Name == "Category 1:2:*:1");
        List<string> codes = fighters.Items.Cast<MappingRowViewModel>().Select(r => r.CodeText).ToList();
        Assert.Contains("1:2:222:1:3:0:0", codes); // country 222
        Assert.Contains("1:2:225:1:2:0:0", codes); // country 225

        sheet.IsGrouped = false;
        Assert.Null(sheet.RowsView.Groups);
    }

    [Fact]
    public void SisoEntityList_IsGrouped_OpenByDefault_AndRemembersAClosedGroup()
    {
        var sheet = new SisoListSheetViewModel(_host);

        Assert.True(sheet.IsGrouped);
        Assert.True(sheet.GroupState!.IsExpanded("Kind 1"));

        sheet.GroupState.Set("Kind 1", expanded: false);

        Assert.Equal(["Kind 1"], _sample.Workbook.GroupStates["siso_list"]);
        Assert.Equal(1, _host.GroupStateCommits);
        Assert.False(new SisoListSheetViewModel(_host).GroupState!.IsExpanded("Kind 1")); // opened again as left
    }

    [Fact]
    public void SisoEntityList_StateFromTheFirstBuild_WhichMeantOpened_IsNotRead()
    {
        _sample.Workbook.SetGroupState("list", ["Kind 1"]); // the first build kept the groups opened from closed

        Assert.True(new SisoListSheetViewModel(_host).GroupState!.IsExpanded("Kind 1"));
        Assert.DoesNotContain(_sample.Workbook.LiveGroupStates(), s => s.Key == "list"); // and it isn't saved again
    }

    [Fact]
    public void SisoEntityList_GoingToAnEntry_OpensItsClosedGroups()
    {
        var sheet = new SisoListSheetViewModel(_host);
        sheet.GroupState!.Set("Kind 1", expanded: false);
        sheet.GroupState.Set("Category 1:1:*:1", expanded: false);
        SisoEntry tank = _sample.Workbook.SisoList.Entries.First(e => e.Code.ToString() == "1:1:222:1:1:0:0");

        Assert.True(sheet.SelectEntry(tank));

        Assert.True(sheet.GroupState.IsExpanded("Kind 1"));
        Assert.True(sheet.GroupState.IsExpanded("Domain 1:1"));
        Assert.True(sheet.GroupState.IsExpanded("Category 1:1:*:1"));
    }

    [Fact]
    public void SisoEntityList_Searching_ShowsEveryGroup_UntilTheSearchIsCleared()
    {
        var sheet = new SisoListSheetViewModel(_host);
        sheet.GroupState!.Set("Kind 1", expanded: false);
        int saves = _host.GroupStateCommits;

        sheet.SearchText = "tank";
        Assert.True(sheet.GroupState.IsExpanded("Kind 1"));

        sheet.SearchText = string.Empty;
        Assert.False(sheet.GroupState.IsExpanded("Kind 1"));
        Assert.Equal(saves, _host.GroupStateCommits);
    }

    private static List<CollectionViewGroup> Groups(System.Collections.IEnumerable? groups) => groups!.Cast<CollectionViewGroup>().ToList();
}
