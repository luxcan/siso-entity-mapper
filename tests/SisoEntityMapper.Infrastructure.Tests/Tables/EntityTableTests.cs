using System.Text;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Sheets;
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
        _sample.AddColumns(_target.Id);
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
        Assert.Equal("5", fighter.CustomValues[_sample.Column("System E", "RCS").Id]);
        Assert.Equal("900", fighter.CustomValues[_sample.Column("System E", "IR").Id]);
        Assert.Equal("Lot 1", fighter.CustomValues[_sample.Column("System E", "ABC").Id]);

        NativeEntity generic = _target.Entities[1];
        Assert.Equal("9:9:9", generic.SisoText);
        Assert.Null(generic.SisoType);
        Assert.Equal("Lot, \"Two\"", generic.CustomValues[_sample.Column("System E", "ABC").Id]);
        Assert.False(generic.CustomValues.ContainsKey(_sample.Column("System E", "IR").Id));
    }

    [Fact]
    public void Import_UnknownHeaders_AreSkippedAndListed_AndBlankHeadersSkippedQuietly()
    {
        EntityImportResult result = Read("Entity Name,Radar X,Entity Type,,RCS (W/sr),SISO Entity Type,Colour", "a,1,,x,2,1:2:222:1:3:0:0,3");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(["Radar X", "RCS (W/sr)", "Colour"], result.SkippedHeaders);
        EntityImportRow row = Assert.Single(result.Rows);
        Assert.Equal(("a", "1:2:222:1:3:0:0"), (row.Name, row.SisoText));
        Assert.Empty(row.CustomValues);
    }

    [Theory]
    [InlineData("Entity Note")] // two letters from "Entity Name": a column of its own
    [InlineData("Entity Date")]
    [InlineData("Notes")]
    public void Import_AColumnOfItsOwnNearAKnownName_IsSkippedNotAnError(string header)
    {
        EntityImportResult result = Read($"Entity Name,Entity Type,{header}", "a,,x");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal([header], result.SkippedHeaders);
    }

    [Fact]
    public void Import_ANumberedColumnNextToACustomOne_IsSkippedNotAnError()
    {
        _sample.Workbook.AddCustomColumn(_target.Id, "Weapon 1", null, CustomColumnType.Text);

        EntityImportResult result = Read("Entity Name,Entity Type,Weapon 1,Weapon 2", "a,,x,y");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(["Weapon 2"], result.SkippedHeaders);
    }

    [Fact]
    public void Import_UnknownHeaderRepeated_IsListedOnce()
    {
        EntityImportResult result = Read("Entity Name,Notes,Entity Type,notes", "a,x,,y");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(["Notes"], result.SkippedHeaders);
    }

    [Theory]
    [InlineData("SISO Entity Types", "SISO Entity Type")]
    [InlineData("SISO-Entity-Type", "SISO Entity Type")]
    [InlineData("RCS [dBsm]", "RCS (dBsm)")]
    [InlineData("Entity Nme", "Entity Name")]
    public void Import_HeaderThatLooksLikeAKnownColumn_IsAnError(string header, string known)
    {
        EntityImportResult result = Read($"Entity Name,Entity Type,{header}", "a,,1");

        Assert.Equal(
            $"The column \"{header}\" is not a known column, but it looks like \"{known}\". Rename it to \"{known}\" to import its values, or remove it.",
            result.Errors[0]);
    }

    [Fact]
    public void Import_WithoutSisoEntityType_ImportsTheEntitiesUnmapped()
    {
        EntityImportResult result = Read("Entity Name,Entity Type,RCS", "Fighter_E,20:110:007:003:000:000:000,5");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Empty(result.SkippedHeaders);
        EntityImporter.Apply(_sample.Workbook, _target.Id, result);
        NativeEntity fighter = Assert.Single(_target.Entities);
        Assert.Equal((string.Empty, (SisoEntityType?)null), (fighter.SisoText, fighter.SisoType));
        Assert.Equal("5", fighter.CustomValues[_sample.Column("System E", "RCS").Id]);
    }

    [Fact]
    public void Import_MissingRequiredAndDuplicateHeaders_AreErrors()
    {
        EntityImportResult result = Read("Entity Name,RCS,RCS (dBsm)", "a,1,2");

        Assert.Contains("The columns \"RCS\" and \"RCS (dBsm)\" both go into the RCS (dBsm) column. Remove one of them.", result.Errors);
        Assert.Contains(
            "The file has no \"Entity Type\" column. Every import needs Entity Name and Entity Type; SISO Entity Type and custom columns are optional.",
            result.Errors);
        Assert.Equal(2, result.Errors.Count);
    }

    [Fact]
    public void Import_MissingBothRequiredHeaders_NamesBothInOneSentence()
    {
        EntityImportResult result = Read("SISO Entity Type,Notes", "1:2:222:1:3:0:0,x");

        Assert.StartsWith("The file has no \"Entity Name\" and \"Entity Type\" column.", Assert.Single(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Import_InvalidEntityType_SaysWhatIsWrongInOneSentence()
    {
        EntityImportResult result = Read("Entity Name,Entity Type", "Bad_E,1:2:3");

        Assert.Equal(
            "Line 2: Entity Type \"1:2:3\" is not valid. An entity type needs 7 numbers separated by ':', e.g. 20:110:007:003:000:000:000, but this has 3 parts.",
            Assert.Single(result.Errors));
    }

    [Fact]
    public void Import_RowErrors_HaveLineNumbers_AndTheGoodRowsImport()
    {
        EntityImportResult result = Read(
            "Entity Name,Entity Type,SISO Entity Type,RCS",
            "Good,1:2:3:4:5:6:7,,1",
            "Bad Number,1:2:3:4:5:6:7,,big",
            "good,1:2:3:4:5:6:7,,",
            "Bad Type,1:2:3,,",
            ",1:2:3:4:5:6:7,,",
            "Fighter_Gen4_A,,,,",
            "Bad Number,1:2:3:4:5:6:7,,2");

        Assert.False(result.IsValid);
        Assert.Equal(5, result.SkippedRows);
        Assert.Equal([2, 8], result.Rows.Select(r => r.LineNumber)); // line 8 repeats line 3, which did not import
        Assert.Contains("Line 3: RCS (dBsm) must be a number, but it is \"big\".", result.Errors);
        Assert.Contains("Line 4: \"good\" with the entity type 1:2:3:4:5:6:7 is already on line 2. The same name needs a different entity type.", result.Errors);
        Assert.Contains(result.Errors, e => e.StartsWith("Line 5: Entity Type", StringComparison.Ordinal));
        Assert.Contains("Line 6: Entity Name is empty. Every entity needs a name.", result.Errors);
        Assert.Contains("Line 7 has 5 values, but the header line has only 4. Put any value that contains a comma in quotes.", result.Errors);
        EntityImporter.Apply(_sample.Workbook, _target.Id, result);
        Assert.Equal(["Good", "Bad Number"], _target.Entities.Select(e => e.Name));
    }

    [Fact]
    public void Import_NameAndTypeAlreadyInTheSystem_IsAnError()
    {
        SimulationSystem systemB = _sample.System("System B");

        // Fighter_Gen4_A is 20:110:007:003:000:000:000: the same numbers, typed without leading zeros.
        EntityImportResult result = Read(systemB.Id, "Entity Name,Entity Type,SISO Entity Type", "fighter_gen4_a,20:110:7:3:0:0:0,");

        Assert.Equal(
            "Line 2: System B already has an entity called \"fighter_gen4_a\" with the entity type 20:110:7:3:0:0:0. The same name needs a different entity type.",
            Assert.Single(result.Errors));
    }

    [Fact]
    public void Import_TheSameName_WithDifferentEntityTypes_IsImported()
    {
        SimulationSystem systemB = _sample.System("System B");
        int before = systemB.Entities.Count;

        // One name already in System B with another type, and one name twice in the file with two types.
        EntityImportResult result = Read(
            systemB.Id,
            "Entity Name,Entity Type,SISO Entity Type",
            "Fighter_Gen4_A,20:110:007:003:009:000:000,",
            "R_Tank,20:100:007:001:000:000:000,1:1:13:1:1:0:0",
            "R_Tank,20:100:007:002:000:000:000,");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        EntityImporter.Apply(_sample.Workbook, systemB.Id, result);

        Assert.Equal(before + 3, systemB.Entities.Count);
        Assert.Equal(2, systemB.Entities.Count(e => e.Name == "Fighter_Gen4_A"));
        Assert.Equal(
            ["20:100:007:001:000:000:000", "20:100:007:002:000:000:000"],
            systemB.Entities.Where(e => e.Name == "R_Tank").Select(e => e.EntityType.Value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r\n\r\n")]
    public void Import_EmptyFile_IsAnError(string text)
    {
        Assert.StartsWith("The file is empty.", Assert.Single(Read(text).Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Import_ANameThatLooksLikeAGroupLabel_IsStillAnEntity_OutsideAMergedGroupRow()
    {
        EntityImportResult result = Read("Entity Name,Entity Type,SISO Entity Type", "Kind 1,,", "No SISO type in the list,,");

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(["Kind 1", "No SISO type in the list"], result.Rows.Select(r => r.Name));
    }

    [Fact]
    public void Import_MalformedCsv_IsAnError()
    {
        Assert.Contains("no closing quote", Assert.Single(Read("Entity Name,Entity Type,SISO Entity Type", "\"open,,").Errors), StringComparison.Ordinal);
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

        Assert.Equal("Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,Kind,Domain,Category,SISO Entity Type,SISO Name,SISO Status,Check", lines[0]);
        Assert.StartsWith("Fighter_Gen4_A,20:110:007:003:000:000:000,5,900,Lot 1,", lines[1], StringComparison.Ordinal);
        Assert.Contains(",1:2:222:1:3:0:0,", lines[1], StringComparison.Ordinal); // after Kind, Domain and Category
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
        Assert.Contains("UAV_Recon_B,20:150:007:001:000:000:000,,,,,,,,,,Not Mapped", csv, StringComparison.Ordinal); // no SISO type: no name, no status
        Assert.True(EntityImporter.Read(Write(table, TableFileFormat.Csv), TableFileFormat.Csv, _sample.Workbook, _target.Id).IsValid);
    }

    [Fact]
    public void Export_ChosenColumns_KeepTheSheetOrder()
    {
        IReadOnlyList<EntityExportColumn> all = EntityExporter.Columns(_sample.System("System B"));
        EntityExportColumn[] chosen = [all.Single(c => c.Header == EntityColumns.SisoName), all.Single(c => c.Header == "ABC"), all[0]];

        ExportTable table = EntityExporter.Export(_sample.Workbook, _sample.System("System B").Id, chosen);

        Assert.Equal(["Entity Name", "ABC", "SISO Name"], table.Headers);
    }

    [Fact]
    public void Export_NamesEachEntitysKindDomainAndCategory_LikeTheGroupRows_AndImportSkipsThem()
    {
        SimulationSystem systemB = _sample.System("System B");
        IReadOnlyList<EntityExportColumn> all = EntityExporter.Columns(_sample.System("System B"));
        EntityExportColumn[] chosen = [all[0], .. all.Where(c => c.Kind is EntityExportColumnKind.Kind or EntityExportColumnKind.Domain or EntityExportColumnKind.Category)];

        ExportTable table = EntityExporter.Export(_sample.Workbook, systemB.Id, chosen);
        var groups = new SisoGroups(_sample.Workbook.SisoList, _sample.Workbook.SisoFieldNames);
        SisoGroup fighter = groups.Of(_sample.Entity("System B", "Fighter_Gen4_A").SisoType);

        Assert.Equal(["Entity Name", "Kind", "Domain", "Category"], table.Headers);
        Assert.Equal(
            ["Fighter_Gen4_A", fighter.KindLabel, fighter.DomainLabel, fighter.CategoryLabel],
            table.Rows.Single(r => r[0].Text == "Fighter_Gen4_A").Select(c => c.Text));
        Assert.Equal(["UAV_Recon_B", "", "", ""], table.Rows.Single(r => r[0].Text == "UAV_Recon_B").Select(c => c.Text)); // no SISO type
        EntityImportResult result = EntityImporter.Read(Write(Everything(systemB.Id), TableFileFormat.Xlsx), TableFileFormat.Xlsx, _sample.Workbook, _target.Id);
        Assert.Empty(result.SkippedHeaders);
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
    public void Excel_CellsRightOfTheLastHeader_AreIgnored()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteWithSharedStrings(stream, ["Entity Name", "Entity Type"], ["Extra_E", "20:110:007:003:000:000:000", "a note"]);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal("Extra_E", Assert.Single(result.Rows).Name);
    }

    [Fact]
    public void Excel_RowErrors_NameTheExcelRow_NotASheetRow()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteWithSharedStrings(stream, ["Entity Name", "Entity Type", "SISO Entity Type"], [null, null, "1:2:222:1:3:0:0"]);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Equal("Excel row 2: Entity Name is empty. Every entity needs a name.", Assert.Single(result.Errors));
    }

    [Fact]
    public void Excel_ARowWithoutItsNumber_FollowsTheRowBefore_AsInExcel()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteRowWithoutItsNumber(stream);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Equal("Excel row 6: \"Five_E\" with no entity type is already on Excel row 5. The same name needs a different entity type.", Assert.Single(result.Errors));
    }

    [Fact]
    public void Excel_ACellPastTheLastColumn_NamesItsExcelRow()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteCellPastTheLastColumn(stream);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.StartsWith("Excel row 3: a cell is past Excel's last column", Assert.Single(result.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Excel_ThatIsEmpty_SaysItsFirstRowMustBeTheHeaders()
    {
        using var stream = new MemoryStream();
        XlsxFixture.WriteWithSharedStrings(stream, [], []);
        stream.Position = 0;

        EntityImportResult result = EntityImporter.Read(stream, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Equal("The file is empty. Its first row must hold the column headers, e.g. Entity Name, Entity Type.", Assert.Single(result.Errors));
    }

    [Fact]
    public void Excel_ThatIsNotAWorkbook_IsAnError()
    {
        EntityImportResult result = EntityImporter.Read(new MemoryStream("not a zip"u8.ToArray()), TableFileFormat.Xlsx, _sample.Workbook, _target.Id);

        Assert.Contains("not an Excel workbook", Assert.Single(result.Errors), StringComparison.Ordinal);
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

        Assert.Equal([1u, 8u], columns.Where(c => c.Style?.Value == 2).Select(c => c.Min!.Value - 1));
        Assert.Equal("1000", sheet.Descendants<DocumentFormat.OpenXml.Spreadsheet.Cell>().Single(c => c.CellReference == "C2").CellValue!.Text);
        Assert.Empty(new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(document));
    }

    [Fact]
    public void GroupedExcel_HasAGreyRowPerGroup_InExcelsOutline_AndImportsBack()
    {
        SimulationSystem systemB = _sample.System("System B");
        ExportTable table = EntityExporter.Export(_sample.Workbook, systemB.Id, EntityExporter.Columns(systemB), grouped: true);

        using MemoryStream file = Write(table, TableFileFormat.Xlsx);
        using (var document = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Open(file, isEditable: false))
        {
            var sheet = document.WorkbookPart!.WorksheetParts.Single().Worksheet!;
            var rows = sheet.Descendants<DocumentFormat.OpenXml.Spreadsheet.Row>().Skip(1)
                .Select(r => (Text: r.Elements<DocumentFormat.OpenXml.Spreadsheet.Cell>().First().InnerText, Level: r.OutlineLevel?.Value ?? 0))
                .ToList();

            // System B: three fighters (two countries, one Category), two helicopters, four with no SISO type in the list.
            Assert.Equal(
                [
                    ("Kind 1", 0), ("Domain 1:2", 1),
                    ("Category 1:2:*:1", 2), ("Fighter_Gen4_A", 3), ("Fighter_Gen4_A_Late", 3), ("Fighter_Gen4_C", 3),
                    ("Category 1:2:*:20", 2), ("Helo_Attack_B", 3),
                    ("Category 1:2:*:21", 2), ("Helo_Utility_B", 3),
                    ("No SISO type in the list", 0), ("Generic_Fighter", 1), ("Generic_Land", 1), ("Truck_Cargo_B", 1), ("UAV_Recon_B", 1),
                ],
                rows.Select(r => (r.Text, (int)r.Level)));
            Assert.Equal(6, sheet.Descendants<DocumentFormat.OpenXml.Spreadsheet.MergeCell>().Count());
            Assert.False(sheet.Descendants<DocumentFormat.OpenXml.Spreadsheet.OutlineProperties>().Single().SummaryBelow!.Value);
            Assert.Empty(new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(document));
        }

        file.Position = 0;
        EntityImportResult result = EntityImporter.Read(file, TableFileFormat.Xlsx, _sample.Workbook, _target.Id);
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(9, result.Rows.Count); // the group rows are skipped
    }

    [Fact]
    public void GroupedCsv_IsInTheGroupedOrder_WithNoGroupRows()
    {
        SimulationSystem systemB = _sample.System("System B");
        ExportTable table = EntityExporter.Export(_sample.Workbook, systemB.Id, EntityExporter.Columns(systemB), grouped: true);

        string[] names = TableFiles.ToCsv(table).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => l.Split(',')[0]).ToArray();

        Assert.Equal(
            ["Fighter_Gen4_A", "Fighter_Gen4_A_Late", "Fighter_Gen4_C", "Helo_Attack_B", "Helo_Utility_B", "Generic_Fighter", "Generic_Land", "Truck_Cargo_B", "UAV_Recon_B"],
            names);
    }

    [Fact]
    public void Template_ForExcel_KeepsItsCodeColumnsAsText()
    {
        Assert.Equal([1, 5], EntityExporter.Template(_target).TextColumns!.Order());
    }

    [Fact]
    public void ACustomColumnNamedLikeACalculatedOne_IsImported_AndTheCalculatedOneSkipped()
    {
        SimulationSystem systemB = _sample.System("System B");
        CustomColumnDefinition check = _sample.Workbook.AddCustomColumn(systemB.Id, "Check", null, CustomColumnType.Text);
        CustomColumnDefinition targetCheck = _sample.Workbook.AddCustomColumn(_target.Id, "Check", null, CustomColumnType.Text);
        _sample.Workbook.SetCustomValue(systemB.Id, systemB.Entities[0].Id, check.Id, "Reviewed");

        ExportTable table = Everything(systemB.Id);
        Assert.Equal(2, table.Headers.Count(h => h == "Check"));
        EntityImportResult result = EntityImporter.Read(Write(table, TableFileFormat.Csv), TableFileFormat.Csv, _sample.Workbook, _target.Id);

        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal("Reviewed", result.Rows[0].CustomValues[targetCheck.Id]);
    }

    [Fact]
    public void Export_FollowsTheSheetsColumnOrder_AndImportSkipsAColumnTheSystemDoesNotHave()
    {
        SimulationSystem systemB = _sample.System("System B");
        var remarks = new SystemColumn(SystemColumnKind.Custom, _sample.Workbook.AddCustomColumn(systemB.Id, "Remarks", null, CustomColumnType.Text).Id);
        _sample.Workbook.SetCustomValue(systemB.Id, systemB.Entities[0].Id, remarks.CustomColumnId!.Value, "Check again");
        _sample.Workbook.SetColumnOrder(systemB.Id, [.. systemB.Columns.Where(c => c != remarks), remarks]);

        ExportTable table = Everything(systemB.Id);
        Assert.Equal(["SISO Name", "SISO Status", "Check", "Remarks"], table.Headers.TakeLast(4));
        Assert.Equal("Check again", table.Rows[0][^1].Text);

        EntityImportResult result = EntityImporter.Read(Write(table, TableFileFormat.Csv), TableFileFormat.Csv, _sample.Workbook, _target.Id);
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.Equal(["Remarks"], result.SkippedHeaders);
        Assert.DoesNotContain(EntityExporter.Columns(_target), c => c.Header == "Remarks");
    }

    [Fact]
    public void Template_IsTheImportHeaderOnly_AndImportsAsNothing()
    {
        ExportTable template = EntityExporter.Template(_target);

        Assert.Equal("Entity Name,Entity Type,RCS (dBsm),IR (W/sr),ABC,SISO Entity Type\r\n", TableFiles.ToCsv(template));
        EntityImportResult result = EntityImporter.Read(Write(template, TableFileFormat.Xlsx), TableFileFormat.Xlsx, _sample.Workbook, _target.Id);
        Assert.True(result.IsValid);
        Assert.Empty(result.Rows);
    }

    private ExportTable Everything(long systemId) => EntityExporter.Export(_sample.Workbook, systemId, EntityExporter.Columns(_sample.Workbook.FindSystem(systemId)!));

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
            .Select(e => $"{e.Name}|{e.EntityType}|{e.SisoText}|{string.Join(";", system.CustomColumns.Select(c => $"{c.Name}={e.CustomValues.GetValueOrDefault(c.Id)}"))}")
            .ToList();
}
