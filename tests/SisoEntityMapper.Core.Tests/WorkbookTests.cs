namespace SisoEntityMapper.Core.Tests;

public class WorkbookTests
{
    private static SisoEntityType Code(string text) => SisoEntityType.Parse(text);

    [Fact]
    public void AddSystem_RejectsDuplicateNameIgnoringCase()
    {
        var workbook = new Workbook();
        workbook.AddSystem("System A");

        DomainRuleException error = Assert.Throws<DomainRuleException>(() => workbook.AddSystem(" system a "));
        Assert.Contains("Already Exists", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddEntity_RejectsDuplicateNameWithinSystemOnly()
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        SimulationSystem b = workbook.AddSystem("System B");
        workbook.AddEntity(a.Id, "Tank");

        Assert.Throws<DomainRuleException>(() => workbook.AddEntity(a.Id, "TANK"));
        workbook.AddEntity(b.Id, "Tank");
        Assert.Single(b.Entities);
    }

    [Fact]
    public void SetEntityType_RejectsTextThatIsNotSevenNumericParts()
    {
        var sample = new SampleWorkbook();
        NativeEntity entity = sample.Entity("System B", "Helo_Attack_B");

        Assert.Throws<DomainRuleException>(() =>
            sample.Workbook.SetEntityType(sample.System("System B").Id, entity.Id, "20:120:007"));
        Assert.Equal("20:120:007:001:000:000:000", entity.EntityType.Value);
    }

    [Fact]
    public void SetEntitySiso_KeepsUnknownOrInvalidTextAsTyped()
    {
        var sample = new SampleWorkbook();
        long systemId = sample.System("System B").Id;
        NativeEntity entity = sample.Entity("System B", "UAV_Recon_B");

        sample.Workbook.SetEntitySiso(systemId, entity.Id, "1:2:222:");
        Assert.Equal("1:2:222:", entity.SisoText);
        Assert.Null(entity.SisoType);

        sample.Workbook.SetEntitySiso(systemId, entity.Id, "1.2.222.99.9.0.0");
        Assert.Equal(Code("1:2:222:99:9:0:0"), entity.SisoType);
    }

    [Fact]
    public void RenameCustomColumn_KeepsValues()
    {
        var sample = new SampleWorkbook();

        sample.Workbook.RenameCustomColumn(sample.Rcs.Id, "Radar Cross Section");

        Assert.Equal("Radar Cross Section (dBsm)", sample.Rcs.HeaderText);
        Assert.Equal("5", sample.Entity("System B", "Fighter_Gen4_A").CustomValues[sample.Rcs.Id]);
    }

    [Fact]
    public void RemoveCustomColumn_RemovesItsValuesInEverySystem()
    {
        var sample = new SampleWorkbook();
        Assert.Equal(3, sample.Workbook.CountValues(sample.Rcs.Id));

        sample.Workbook.RemoveCustomColumn(sample.Rcs.Id);

        Assert.DoesNotContain(sample.Rcs, sample.Workbook.CustomColumns);
        Assert.All(
            sample.Workbook.Systems.SelectMany(s => s.Entities),
            e => Assert.False(e.CustomValues.ContainsKey(sample.Rcs.Id)));
    }

    [Fact]
    public void SetCustomValue_NumberColumnRejectsText()
    {
        var sample = new SampleWorkbook();
        NativeEntity entity = sample.Entity("System B", "Helo_Attack_B");
        long systemId = sample.System("System B").Id;

        DomainRuleException error = Assert.Throws<DomainRuleException>(() =>
            sample.Workbook.SetCustomValue(systemId, entity.Id, sample.Rcs.Id, "abc"));
        Assert.Contains("RCS Needs A Number", error.Message, StringComparison.Ordinal);

        sample.Workbook.SetCustomValue(systemId, entity.Id, sample.Rcs.Id, "-10.5");
        Assert.Equal("-10.5", entity.CustomValues[sample.Rcs.Id]);
    }

    [Fact]
    public void SetCustomColumnType_KeepsValuesAndReportsInvalidOnes()
    {
        var sample = new SampleWorkbook();

        Assert.Equal(2, sample.Workbook.CountInvalidValues(sample.Abc.Id, CustomColumnType.Number));
        sample.Workbook.SetCustomColumnType(sample.Abc.Id, CustomColumnType.Number);

        Assert.Equal(CustomColumnType.Number, sample.Abc.Type);
        Assert.Equal("Lot 1", sample.Entity("System B", "Fighter_Gen4_A").CustomValues[sample.Abc.Id]);
    }

    [Fact]
    public void ReplaceImported_KeepsCustomEntriesAndMappings()
    {
        var sample = new SampleWorkbook();
        SisoEntry[] newRelease =
        [
            new(Code("1:2:222:1:3:0:0"), "Fighter, Type 1", SisoSource.Imported),
            new(Code("1:2:222:1:3:0:200"), "Fighter, Type 1 (Official Variant)", SisoSource.Imported),
        ];

        sample.Workbook.ReplaceImported(newRelease, "SISO-REF-010 v31");

        Assert.Equal("SISO-REF-010 v31", sample.Workbook.SisoVersion);
        Assert.Equal(2, sample.Workbook.SisoList.ImportedCount);
        Assert.Equal(3, sample.Workbook.SisoList.CustomCount);
        Assert.True(sample.Workbook.SisoList.IsImported(Code("1:2:222:1:3:0:200")));
        Assert.True(sample.Workbook.SisoList.IsCustom(Code("1:2:222:1:3:0:200")));
        Assert.Equal("1:2:222:20:1:0:0", sample.Entity("System B", "Helo_Attack_B").SisoText);
    }

    [Fact]
    public void ReplaceImported_RejectsDuplicatesAndCustomSourceWithoutChangingTheList()
    {
        var sample = new SampleWorkbook();
        SisoEntry tank = new(Code("1:1:222:1:1:0:0"), "Main Battle Tank", SisoSource.Imported);

        Assert.Throws<DomainRuleException>(() => sample.Workbook.ReplaceImported([tank, tank], "v31"));
        Assert.Throws<DomainRuleException>(() =>
            sample.Workbook.ReplaceImported([tank with { Source = SisoSource.Custom }], "v31"));
        Assert.Equal(18, sample.Workbook.SisoList.ImportedCount);
        Assert.Equal("SISO-REF-010 v30", sample.Workbook.SisoVersion);
    }

    [Fact]
    public void AddCustomEntry_RejectsCodesAlreadyInTheList()
    {
        var sample = new SampleWorkbook();

        Assert.Throws<DomainRuleException>(() => sample.Workbook.AddCustomEntry(Code("1:2:222:1:3:0:0"), "Copy"));
        Assert.Throws<DomainRuleException>(() => sample.Workbook.AddCustomEntry(Code("1:2:222:1:3:0:200"), "Copy"));
    }

    [Fact]
    public void ChangeCustomEntryCode_IsLockedWhileASystemUsesIt()
    {
        var sample = new SampleWorkbook();

        Assert.Throws<DomainRuleException>(() =>
            sample.Workbook.ChangeCustomEntryCode(Code("1:2:222:1:3:0:200"), Code("1:2:222:1:3:0:201")));

        sample.Workbook.ChangeCustomEntryCode(Code("1:1:222:28:1:0:200"), Code("1:1:222:28:1:0:201"));
        Assert.True(sample.Workbook.SisoList.IsCustom(Code("1:1:222:28:1:0:201")));
    }

    [Fact]
    public void SisoListEntries_SortCustomVariantUnderItsParent()
    {
        var sample = new SampleWorkbook();
        List<string> codes = sample.Workbook.SisoList.Entries.Select(e => e.Code.ToString()).ToList();

        int parent = codes.IndexOf("1:2:222:1:3:0:0");
        Assert.Equal("1:2:222:1:3:0:200", codes[parent + 1]);
        Assert.Equal("1:2:222:1:4:0:0", codes[parent + 2]);
    }

    [Fact]
    public void RemoveEntity_ClearsRuleTargetsAndOverridesThatPointAtIt()
    {
        var sample = new SampleWorkbook();
        long systemB = sample.System("System B").Id;
        NativeEntity chosen = sample.Entity("System B", "Fighter_Gen4_A");
        NativeEntity generic = sample.Entity("System B", "Generic_Fighter");

        sample.Workbook.RemoveEntity(systemB, chosen.Id);
        sample.Workbook.RemoveEntity(systemB, generic.Id);

        Assert.False(sample.Workbook.TryGetOverride(Code("1:2:222:1:3:0:0"), systemB, out _));
        Assert.False(sample.Workbook.FallbackRules[0].EntityBySystem.ContainsKey(systemB));
    }

    [Fact]
    public void RemoveSystem_CascadesRuleTargetsAndOverrides()
    {
        var sample = new SampleWorkbook();
        long systemB = sample.System("System B").Id;

        sample.Workbook.RemoveSystem(systemB);

        Assert.DoesNotContain(sample.Workbook.Systems, s => s.Id == systemB);
        Assert.DoesNotContain(sample.Workbook.Overrides, o => o.SystemId == systemB);
        Assert.All(sample.Workbook.FallbackRules, r => Assert.False(r.EntityBySystem.ContainsKey(systemB)));
    }

    [Fact]
    public void SetOverride_RejectsAnEntityOfAnotherSystem()
    {
        var sample = new SampleWorkbook();

        Assert.Throws<DomainRuleException>(() => sample.Workbook.SetOverride(
            Code("1:2:222:1:3:0:0"), sample.System("System B").Id, sample.Entity("System A", "Fighter_RedA").Id));
    }

    [Fact]
    public void AddFallbackRule_RejectsDuplicatePattern()
    {
        var sample = new SampleWorkbook();
        Assert.True(SisoPattern.TryParse("1:1:*:*:*:*:*", out SisoPattern? samePattern));

        Assert.Throws<DomainRuleException>(() => sample.Workbook.AddFallbackRule(samePattern!));
    }

    [Fact]
    public void MoveSystem_ReordersSheets()
    {
        var sample = new SampleWorkbook();

        sample.Workbook.MoveSystem(sample.System("System D").Id, 0);

        Assert.Equal(["System D", "System A", "System B", "System C"], sample.Workbook.Systems.Select(s => s.Name));
    }
}
