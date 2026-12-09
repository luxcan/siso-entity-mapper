using System.Text;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;
using SisoEntityMapper.Infrastructure.Csv;

namespace SisoEntityMapper.Infrastructure.Tests.Csv;

public class EntityCsvTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly SimulationSystem _target;

    public EntityCsvTests()
    {
        _target = _sample.Workbook.AddSystem("System E");
    }

    [Fact]
    public void Import_HappyPath_AnyColumnOrder_UnitsOptional()
    {
        EntityCsvImportResult result = Read(
            "SISO Entity Type,ABC,rcs (dBsm), entity name ,IR,Entity Type,Fallback Target",
            "1:2:222:1:3:0:0,Lot 1,5,Fighter_E,900,20:110:007:003:000:000:000,false",
            "\"9:9:9\",\"Lot, \"\"Two\"\"\",-10.5,Generic_E,,20:110:000:000:000:000:000,TRUE");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        EntityCsvImporter.Apply(_sample.Workbook, _target.Id, result);

        NativeEntity fighter = _target.Entities[0];
        Assert.Equal("Fighter_E", fighter.Name);
        Assert.Equal("20:110:007:003:000:000:000", fighter.EntityType.Value);
        Assert.Equal(SisoEntityType.Parse("1:2:222:1:3:0:0"), fighter.SisoType);
        Assert.Equal("5", fighter.CustomValues[_sample.Rcs.Id]);
        Assert.Equal("900", fighter.CustomValues[_sample.Ir.Id]);
        Assert.Equal("Lot 1", fighter.CustomValues[_sample.Abc.Id]);

        NativeEntity generic = _target.Entities[1];
        Assert.True(generic.IsFallbackTarget);
        Assert.Equal("9:9:9", generic.SisoText);
        Assert.Null(generic.SisoType);
        Assert.Equal("Lot, \"Two\"", generic.CustomValues[_sample.Abc.Id]);
        Assert.False(generic.CustomValues.ContainsKey(_sample.Ir.Id));
    }

    [Fact]
    public void Import_UnknownHeaders_OneErrorListingAll()
    {
        EntityCsvImportResult result = Read("Entity Name,Entity Type,SISO Entity Type,Radar X,RCS (W/sr),Colour", "a,,,1,2,3");

        string error = Assert.Single(result.Errors);
        Assert.Contains("\"Radar X\", \"RCS (W/sr)\", \"Colour\"", error, StringComparison.Ordinal);
        Assert.Contains("Valid Headers Are", error, StringComparison.Ordinal);
        Assert.Empty(result.Rows);
    }

    [Fact]
    public void Import_MissingRequiredAndDuplicateHeaders_AreErrors()
    {
        EntityCsvImportResult result = Read("Entity Name,RCS,RCS (dBsm)", "a,1,2");

        Assert.Contains(result.Errors, e => e.Contains("\"RCS\" And \"RCS (dBsm)\" Are The Same Column", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("\"Entity Type\" Is Missing", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("\"SISO Entity Type\" Is Missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Import_RowErrors_HaveLineNumbersAndNothingIsImported()
    {
        EntityCsvImportResult result = Read(
            "Entity Name,Entity Type,SISO Entity Type,RCS,Fallback Target",
            "Good,1:2:3:4:5:6:7,,1,false",
            "Bad Number,1:2:3:4:5:6:7,,big,false",
            "good,1:2:3:4:5:6:7,,,false",
            "Bad Type,1:2:3,,,false",
            "Bad Flag,1:2:3:4:5:6:7,,,maybe",
            ",1:2:3:4:5:6:7,,,false",
            "Fighter_Gen4_A,,,,,");

        Assert.False(result.IsValid);
        Assert.Empty(result.Rows);
        Assert.Contains("Line 3: RCS (dBsm) Needs A Number, Not \"big\".", result.Errors);
        Assert.Contains("Line 4: Entity Name \"good\" Is Already On Line 2.", result.Errors);
        Assert.Contains(result.Errors, e => e.StartsWith("Line 5: Entity Type", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.StartsWith("Line 6: Fallback Target", StringComparison.Ordinal));
        Assert.Contains("Line 7: Entity Name Is Required.", result.Errors);
        Assert.Contains("Line 8: Has 6 Values But There Are Only 5 Headers.", result.Errors);
        Assert.Throws<InvalidOperationException>(() => EntityCsvImporter.Apply(_sample.Workbook, _target.Id, result));
        Assert.Empty(_target.Entities);
    }

    [Fact]
    public void Import_NameAlreadyInTheSystem_IsAnError()
    {
        SimulationSystem systemB = _sample.System("System B");

        EntityCsvImportResult result = Read(systemB.Id, "Entity Name,Entity Type,SISO Entity Type", "fighter_gen4_a,,");

        Assert.Equal("Line 2: System B Already Has An Entity Named \"fighter_gen4_a\".", Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n\r\n")]
    public void Import_EmptyFile_IsAnError(string text)
    {
        Assert.Contains("Empty", Assert.Single(Read(text).Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Import_MalformedCsv_IsAnError()
    {
        Assert.Contains("Not Closed", Assert.Single(Read("Entity Name,Entity Type,SISO Entity Type", "\"open,,").Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Export_ThenImport_GivesTheSameEntitiesAndValues()
    {
        SimulationSystem systemB = _sample.System("System B");
        _sample.Workbook.RenameEntity(systemB.Id, systemB.Entities[0].Id, "Fighter, \"Gen4\" Ä");

        string csv = EntityCsvExporter.Export(_sample.Workbook, systemB.Id);
        EntityCsvImportResult result = EntityCsvImporter.Read(Utf8WithBom(csv), _sample.Workbook, _target.Id);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        EntityCsvImporter.Apply(_sample.Workbook, _target.Id, result);
        Assert.Equal(Rows(systemB), Rows(_target));
    }

    [Fact]
    public void Export_UsesSheetColumnOrderAndSisoNames()
    {
        string csv = EntityCsvExporter.Export(_sample.Workbook, _sample.System("System B").Id);
        string[] lines = csv.Split("\r\n");

        Assert.Equal("Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,SISO Entity Type,SISO Name,Fallback Target", lines[0]);
        Assert.StartsWith("Fighter_Gen4_A,20:110:007:003:000:000:000,5,900,Lot 1,1:2:222:1:3:0:0,", lines[1], StringComparison.Ordinal);
        Assert.EndsWith(",false", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Template_IsTheHeaderRowOnlyAndImportsAsNothing()
    {
        string template = EntityCsvExporter.ExportTemplate(_sample.Workbook);

        Assert.Equal("Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,SISO Entity Type,SISO Name,Fallback Target\r\n", template);
        EntityCsvImportResult result = EntityCsvImporter.Read(Utf8WithBom(template), _sample.Workbook, _target.Id);
        Assert.True(result.IsValid);
        Assert.Empty(result.Rows);
    }

    private EntityCsvImportResult Read(params string[] lines) => Read(_target.Id, lines);

    private EntityCsvImportResult Read(long systemId, params string[] lines) =>
        EntityCsvImporter.Read(new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\r\n", lines))), _sample.Workbook, systemId);

    private static MemoryStream Utf8WithBom(string text) => new([.. EntityCsvColumns.FileEncoding.GetPreamble(), .. EntityCsvColumns.FileEncoding.GetBytes(text)]);

    private static List<string> Rows(SimulationSystem system) =>
        system.Entities
            .Select(e => $"{e.Name}|{e.EntityType}|{e.SisoText}|{e.IsFallbackTarget}|{string.Join(";", e.CustomValues.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"))}")
            .ToList();
}
