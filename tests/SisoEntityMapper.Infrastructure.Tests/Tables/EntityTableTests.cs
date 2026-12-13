using System.Text;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Tests;
using SisoEntityMapper.Infrastructure.Tables;

namespace SisoEntityMapper.Infrastructure.Tests.Tables;

/// <summary>A system sheet's import and export, as CSV and as Excel.</summary>
public class EntityTableTests
{
    private readonly SampleWorkbook _sample = new();
    private readonly SimulationSystem _target;

    public EntityTableTests()
    {
        _target = _sample.Workbook.AddSystem("System E");
    }

    [Fact]
    public void Import_HappyPath_AnyColumnOrder_UnitsOptional_OldFallbackTargetColumnIgnored()
    {
        EntityImportResult result = Read(
            "SISO Entity Type,ABC,rcs (dBsm), entity name ,IR,Entity Type,Fallback Target",
            "1:2:222:1:3:0:0,Lot 1,5,Fighter_E,900,20:110:007:003:000:000:000,false",
            "\"9:9:9\",\"Lot, \"\"Two\"\"\",-10.5,Generic_E,,20:110:000:000:000:000:000,TRUE");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        EntityImporter.Apply(_sample.Workbook, _target.Id, result);

        NativeEntity fighter = _target.Entities[0];
        Assert.Equal("Fighter_E", fighter.Name);
        Assert.Equal("20:110:007:003:000:000:000", fighter.EntityType.Value);
        Assert.Equal(SisoEntityType.Parse("1:2:222:1:3:0:0"), fighter.SisoType);
        Assert.Equal("5", fighter.CustomValues[_sample.Rcs.Id]);
        Assert.Equal("900", fighter.CustomValues[_sample.Ir.Id]);
        Assert.Equal("Lot 1", fighter.CustomValues[_sample.Abc.Id]);

        NativeEntity generic = _target.Entities[1];
        Assert.Equal("9:9:9", generic.SisoText);
        Assert.Null(generic.SisoType);
        Assert.Equal("Lot, \"Two\"", generic.CustomValues[_sample.Abc.Id]);
        Assert.False(generic.CustomValues.ContainsKey(_sample.Ir.Id));
    }

    [Fact]
    public void Import_UnknownHeaders_OneErrorListingAll()
    {
        EntityImportResult result = Read("Entity Name,Entity Type,SISO Entity Type,Radar X,RCS (W/sr),Colour", "a,,,1,2,3");

        string error = Assert.Single(result.Errors);
        Assert.Contains("\"Radar X\", \"RCS (W/sr)\", \"Colour\"", error, StringComparison.Ordinal);
        Assert.Contains("Valid Headers Are", error, StringComparison.Ordinal);
        Assert.Empty(result.Rows);
    }

    [Fact]
    public void Import_MissingRequiredAndDuplicateHeaders_AreErrors()
    {
        EntityImportResult result = Read("Entity Name,RCS,RCS (dBsm)", "a,1,2");

        Assert.Contains(result.Errors, e => e.Contains("\"RCS\" And \"RCS (dBsm)\" Are The Same Column", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("\"Entity Type\" Is Missing", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("\"SISO Entity Type\" Is Missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Import_RowErrors_HaveLineNumbersAndNothingIsImported()
    {
        EntityImportResult result = Read(
            "Entity Name,Entity Type,SISO Entity Type,RCS",
            "Good,1:2:3:4:5:6:7,,1",
            "Bad Number,1:2:3:4:5:6:7,,big",
            "good,1:2:3:4:5:6:7,,",
            "Bad Type,1:2:3,,",
            ",1:2:3:4:5:6:7,,",
            "Fighter_Gen4_A,,,,");

        Assert.False(result.IsValid);
        Assert.Empty(result.Rows);
        Assert.Contains("Line 3: RCS (dBsm) Needs A Number, Not \"big\".", result.Errors);
        Assert.Contains("Line 4: Entity Name \"good\" Is Already On Line 2.", result.Errors);
        Assert.Contains(result.Errors, e => e.StartsWith("Line 5: Entity Type", StringComparison.Ordinal));
        Assert.Contains("Line 6: Entity Name Is Required.", result.Errors);
        Assert.Contains("Line 7: Has 5 Values But There Are Only 4 Headers.", result.Errors);
        Assert.Throws<InvalidOperationException>(() => EntityImporter.Apply(_sample.Workbook, _target.Id, result));
        Assert.Empty(_target.Entities);
    }

    [Fact]
    public void Import_NameAlreadyInTheSystem_IsAnError()
    {
        SimulationSystem systemB = _sample.System("System B");

        EntityImportResult result = Read(systemB.Id, "Entity Name,Entity Type,SISO Entity Type", "fighter_gen4_a,,");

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

    [Theory]
    [InlineData(TableFileFormat.Csv)]
    [InlineData(TableFileFormat.Xlsx)]
    public void Export_ThenImport_GivesTheSameEntitiesAndValues(TableFileFormat format)
    {
        SimulationSystem systemB = _sample.System("System B");
        _sample.Workbook.RenameEntity(systemB.Id, systemB.Entities[0].Id, "Fighter, \"Gen4\" Ä");

        EntityImportResult result = EntityImporter.Read(Write(Everything(systemB.Id), format), format, _sample.Workbook, _target.Id);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        EntityImporter.Apply(_sample.Workbook, _target.Id, result);
        Assert.Equal(Rows(systemB), Rows(_target));
    }

    [Fact]
    public void Export_UsesSheetColumnOrderAndSisoNames()
    {
        string[] lines = TableFiles.ToCsv(Everything(_sample.System("System B").Id)).Split("\r\n");

        Assert.Equal("Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,SISO Entity Type,SISO Name,SISO Status,Check", lines[0]);
        Assert.StartsWith("Fighter_Gen4_A,20:110:007:003:000:000:000,5,900,Lot 1,1:2:222:1:3:0:0,", lines[1], StringComparison.Ordinal);
        Assert.EndsWith(",\"Fighter, Type 1\",Current,OK", lines[1], StringComparison.Ordinal); // a comma: quoted
    }

    [Fact]
    public void Export_WritesTheSisoStatus_AndImportIgnoresIt()
    {
        _sample.Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string>(), [], new Dictionary<int, string>(), deprecatedCountries: new HashSet<int> { 225 }));
        SimulationSystem systemB = _sample.System("System B");

        ExportTable table = Everything(systemB.Id);
        string csv = TableFiles.ToCsv(table);

        Assert.Contains("Fighter_Gen4_C,20:110:001:002:000:000:000,", csv, StringComparison.Ordinal);
        Assert.Contains(",Fighter (USA),Country Deprecated,OK", csv, StringComparison.Ordinal);
        Assert.Contains("UAV_Recon_B,20:150:007:001:000:000:000,,,,,,,Not Mapped", csv, StringComparison.Ordinal); // no SISO type: no name, no status
        Assert.True(EntityImporter.Read(Write(table, TableFileFormat.Csv), TableFileFormat.Csv, _sample.Workbook, _target.Id).IsValid);
    }

    [Fact]
    public void Export_ChosenColumns_KeepTheSheetOrder_AndCanSayWhetherItImportsBack()
    {
        IReadOnlyList<EntityExportColumn> all = EntityExporter.Columns(_sample.Workbook);
        EntityExportColumn[] chosen = [all.Single(c => c.Header == EntityColumns.SisoName), all.Single(c => c.Header == "ABC"), all[0]];

        ExportTable table = EntityExporter.Export(_sample.Workbook, _sample.System("System B").Id, chosen);

        Assert.Equal(["Entity Name", "ABC", "SISO Name"], table.Headers);
        Assert.False(EntityExporter.CanImport(chosen));
        Assert.True(EntityExporter.CanImport(EntityExporter.ImportColumns(_sample.Workbook)));
    }

    [Fact]
    public void Export_OnlyTheGivenEntities_InSheetOrder()
    {
        SimulationSystem systemB = _sample.System("System B");
        NativeEntity[] shown = [systemB.Entities[3], systemB.Entities[0]];

        ExportTable table = EntityExporter.Export(_sample.Workbook, systemB.Id, EntityExporter.Columns(_sample.Workbook), shown);

        Assert.Equal(["Fighter_Gen4_A", "Helo_Attack_B"], table.Rows.Select(r => r[0].Text));
    }

    [Fact]
    public void Excel_StoresNumbersAsNumbers_AndCodesAsText()
    {
        ExportTable table = Everything(_sample.System("System B").Id);

        Assert.True(table.Rows[0][2].IsNumber); // RCS
        Assert.False(table.Rows[0][1].IsNumber); // Entity Type keeps its leading zeros
        List<TableRecord> records = TableFiles.Read(Write(table, TableFileFormat.Xlsx), TableFileFormat.Xlsx);
        Assert.Equal("20:110:007:003:000:000:000", records[1].Fields[1]);
        Assert.Equal("5", records[1].Fields[2]);
        Assert.Equal(2, records[1].LineNumber);
    }

    [Fact]
    public void Excel_ReadsSharedStrings_AndBlankCellsInTheMiddle()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteWithSharedStrings(stream, ["Entity Name", "Entity Type", "SISO Entity Type"], ["Shared_E", null, "1:2:222:1:3:0:0"]);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        EntityImportRow row = Assert.Single(result.Rows);
        Assert.Equal(("Shared_E", string.Empty, "1:2:222:1:3:0:0", 2), (row.Name, row.EntityType, row.SisoText, row.LineNumber));
    }

    [Fact]
    public void Excel_RowErrors_NameTheExcelRow_NotASheetRow()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteWithSharedStrings(stream, ["Entity Name", "Entity Type", "SISO Entity Type"], [null, null, "1:2:222:1:3:0:0"]);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Equal("Excel Row 2: Entity Name Is Required.", Assert.Single(result.Errors));
    }

    [Fact]
    public void Excel_ARowWithoutItsNumber_FollowsTheRowBefore_AsInExcel()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteRowWithoutItsNumber(stream);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Equal("Excel Row 6: Entity Name \"Five_E\" Is Already On Excel Row 5.", Assert.Single(result.Errors));
    }

    [Fact]
    public void Excel_ACellPastTheLastColumn_NamesItsExcelRow()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteCellPastTheLastColumn(stream);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.StartsWith("Excel Row 3: A Cell Is Past Excel's Last Column", Assert.Single(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Excel_ThatIsEmpty_SaysItsFirstRowMustBeTheHeaders()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteWithSharedStrings(stream, [], []);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Equal("The File Is Empty; The First Row Must Be The Column Headers.", Assert.Single(result.Errors));
    }

    [Fact]
    public void Excel_ThatIsNotAWorkbook_IsAnError()
    {
        EntityImportResult result = EntityImporter.Read(new MemoryStream("not a zip"u8.ToArray()), TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Contains("Not An Excel Workbook", Assert.Single(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Excel_WithAMissingSheetPart_IsAnError_NotACrash()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteWithMissingSheetPart(stream);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Contains("Excel", Assert.Single(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Excel_CellsListedOutOfOrder_GoUnderTheirOwnHeaders()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteCellsOutOfOrder(stream);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        EntityImportRow row = Assert.Single(result.Rows);
        Assert.Equal(("Reordered_E", string.Empty, "1:2:222:1:3:0:0"), (row.Name, row.EntityType, row.SisoText));
    }

    [Fact]
    public void Excel_KeepsCodeColumnsAsText_AndWritesNumbersExactly()
    {
        _sample.Workbook.SetCustomValue(_sample.System("System B").Id, _sample.Entity("System B", "Fighter_Gen4_A").Id, _sample.Rcs.Id, "1e3");
        ExportTable table = Everything(_sample.System("System B").Id);

        using MemoryStream file = Write(table, TableFileFormat.Xlsx);
        using var document = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(file, isEditable: false);
        var sheet = document.WorkbookPart!.WorksheetParts.Single().Worksheet!;
        var columns = sheet.Descendants<DocumentFormat.OpenXml.Spreadsheet.Column>().ToList();

        Assert.Equal([1u, 5u], columns.Where(c => c.Style?.Value == 2).Select(c => c.Min!.Value - 1));
        Assert.Equal("1000", sheet.Descendants<DocumentFormat.OpenXml.Spreadsheet.Cell>().Single(c => c.CellReference == "C2").CellValue!.Text);
        Assert.Empty(new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(document));
    }

    [Fact]
    public void Template_ForExcel_KeepsItsCodeColumnsAsText()
    {
        Assert.Equal([1, 5], EntityExporter.Template(_sample.Workbook).TextColumns!.Order());
    }

    [Fact]
    public void ACustomColumnNamedLikeACalculatedOne_IsImported_AndTheCalculatedOneSkipped()
    {
        CustomColumnDefinition check = _sample.Workbook.AddCustomColumn("Check", null, CustomColumnType.Text);
        SimulationSystem systemB = _sample.System("System B");
        _sample.Workbook.SetCustomValue(systemB.Id, systemB.Entities[0].Id, check.Id, "Reviewed");

        ExportTable table = Everything(systemB.Id);
        Assert.Equal(2, table.Headers.Count(h => h == "Check"));
        EntityImportResult result = EntityImporter.Read(Write(table, TableFileFormat.Csv), TableFileFormat.Csv, _sample.Workbook, _target.Id);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal("Reviewed", result.Rows[0].CustomValues[check.Id]);
    }

    [Fact]
    public void Template_IsTheImportHeaderOnly_AndImportsAsNothing()
    {
        ExportTable template = EntityExporter.Template(_sample.Workbook);

        Assert.Equal("Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,SISO Entity Type\r\n", TableFiles.ToCsv(template));
        EntityImportResult result = EntityImporter.Read(Write(template, TableFileFormat.Xlsx), TableFileFormat.Xlsx, _sample.Workbook, _target.Id);
        Assert.True(result.IsValid);
        Assert.Empty(result.Rows);
    }

    private ExportTable Everything(long systemId) => EntityExporter.Export(_sample.Workbook, systemId, EntityExporter.Columns(_sample.Workbook));

    private static MemoryStream Write(ExportTable table, TableFileFormat format)
    {
        var stream = new MemoryStream();
        TableFiles.Write(table, format, stream);
        stream.Position = 0;
        return stream;
    }

    private EntityImportResult Read(params string[] lines) => Read(_target.Id, lines);

    private EntityImportResult Read(long systemId, params string[] lines) =>
        EntityImporter.Read(new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\r\n", lines))), TableFileFormat.Csv, _sample.Workbook, systemId);

    private static List<string> Rows(SimulationSystem system) =>
        system.Entities
            .Select(e => $"{e.Name}|{e.EntityType}|{e.SisoText}|{string.Join(";", e.CustomValues.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"))}")
            .ToList();
}
