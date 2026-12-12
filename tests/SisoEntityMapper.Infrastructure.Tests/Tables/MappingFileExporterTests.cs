using SisoEntityMapper.Core.Tests;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.Infrastructure.Tests.Tables;

public class MappingFileExporterTests
{
    private readonly SampleWorkbook _sample = new();

    [Fact]
    public void EachEntity_WithItsOneSisoType_SharedTypesAndUnmappedIncluded()
    {
        MappingFileExport export = MappingFileExporter.Export(_sample.Workbook, _sample.System("System B").Id, includeSisoName: false, includeUnmapped: true);

        Assert.True(export.CanExport);
        Assert.Equal(["Entity Name", "Entity Type", "SISO Entity Type"], export.Table.Headers);
        Assert.Equal(9, export.Table.Rows.Count);
        Assert.Equal(["Fighter_Gen4_A", "20:110:007:003:000:000:000", "1:2:222:1:3:0:0"], export.Table.Rows[0].Select(c => c.Text));
        Assert.Equal("1:2:222:1:3:0:0", export.Table.Rows[1][2].Text); // Fighter_Gen4_A_Late shares the type
        Assert.Equal(["UAV_Recon_B", "20:150:007:001:000:000:000", string.Empty], export.Table.Rows[5].Select(c => c.Text));
    }

    [Fact]
    public void SisoName_IsOptional_AndUnmappedCanBeLeftOut()
    {
        MappingFileExport export = MappingFileExporter.Export(_sample.Workbook, _sample.System("System B").Id, includeSisoName: true, includeUnmapped: false);

        Assert.Equal("SISO Name", export.Table.Headers[3]);
        Assert.Equal(5, export.Table.Rows.Count);
        Assert.Equal("Fighter, Type 1", export.Table.Rows[0][3].Text);
    }

    [Fact]
    public void ACodeNotInTheSisoEntityList_BlocksTheExport()
    {
        long systemB = _sample.System("System B").Id;
        _sample.Workbook.SetEntitySiso(systemB, _sample.Entity("System B", "Truck_Cargo_B").Id, "1:9:9:9:9:9:9");

        MappingFileExport export = MappingFileExporter.Export(_sample.Workbook, systemB, includeSisoName: false, includeUnmapped: true);

        Assert.False(export.CanExport);
        Assert.Equal(9, export.Table.Rows.Count); // still previewed
        Assert.Equal("Truck_Cargo_B: 1:9:9:9:9:9:9 is not in the SISO Entity List.", Assert.Single(export.Problems));
    }
}
