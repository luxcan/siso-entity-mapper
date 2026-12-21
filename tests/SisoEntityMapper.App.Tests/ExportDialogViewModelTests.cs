using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.App.Tests;

public sealed class ExportDialogViewModelTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly SimulationSystem _systemB;

    public ExportDialogViewModelTests()
    {
        _systemB = _sample.System("System B");
    }

    [Fact]
    public void ExportsEveryEntityAndColumn_IncludingKindDomainAndCategory()
    {
        var export = new ExportDialogViewModel(_sample.Workbook, _systemB);

        ExportTable table = export.BuildTable();

        Assert.Equal("Export System B", export.Title);
        Assert.Equal(
            ["Entity Name", "Entity Type", "RCS (dBsm)", "IR (W/sr)", "ABC", "Kind", "Domain", "Category", "SISO Entity Type", "SISO Name", "SISO Status", "Check"],
            table.Headers);
        Assert.Equal(_systemB.Entities.Count, table.Rows.Count);
    }

    [Fact]
    public void StartsGroupedLikeTheSheet_AndFlatListIsTheOtherChoice()
    {
        var export = new ExportDialogViewModel(_sample.Workbook, _systemB, grouped: true);
        Assert.NotNull(export.BuildTable().RowGroups);

        export.FlatList = true;

        Assert.False(export.GroupRows);
        Assert.Null(export.BuildTable().RowGroups);
    }
}
