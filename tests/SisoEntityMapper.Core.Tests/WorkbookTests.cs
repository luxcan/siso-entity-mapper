using SisoEntityMapper.Core.Sheets;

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
        Assert.Contains("already exists", error.Message, StringComparison.Ordinal);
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
    public void AddEntity_AllowsTheSameName_WithADifferentEntityType()
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        workbook.AddEntity(a.Id, "R_Tank", "20:100:007:001:000:000:000");

        NativeEntity second = workbook.AddEntity(a.Id, "r_tank", "20:100:007:002:000:000:000");

        Assert.Equal(2, a.Entities.Count);
        Assert.Equal("20:100:007:002:000:000:000", second.EntityType.Value);
    }

    [Fact]
    public void SetEntityNameAndType_ChecksTheNewNameAgainstTheNewType()
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        workbook.AddEntity(a.Id, "Tank", null);
        NativeEntity truck = workbook.AddEntity(a.Id, "Truck", null);

        workbook.SetEntityNameAndType(a.Id, truck.Id, "Tank", "20:1:2"); // a rename alone would meet "Tank" with no type
        Assert.Equal(("Tank", "20:1:2:0:0:0:0"), (truck.Name, truck.EntityType.Value));

        Assert.Throws<DomainRuleException>(() => workbook.SetEntityNameAndType(a.Id, truck.Id, "Tank", null));
        Assert.Equal(("Tank", "20:1:2:0:0:0:0"), (truck.Name, truck.EntityType.Value)); // unchanged when refused
    }

    [Theory]
    [InlineData("20:100:007:001:000:000:000")] // as typed
    [InlineData("20:100:7:1:0:0:0")] // the same numbers, typed without leading zeros
    [InlineData("20:100:7:1")] // completed with 0s
    public void AddEntity_RejectsTheSameNameWithTheSameEntityType(string sameType)
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        workbook.AddEntity(a.Id, "R_Tank", "20:100:007:001:000:000:000");

        DomainRuleException error = Assert.Throws<DomainRuleException>(() => workbook.AddEntity(a.Id, "R_TANK", sameType));

        Assert.True(NativeEntityType.TryComplete(sameType, out NativeEntityType completed, out _));
        Assert.Equal(
            $"System A already has an entity called \"R_TANK\" with the entity type {completed}. The same name needs a different entity type.",
            error.Message);
        Assert.Single(a.Entities);
    }

    [Fact]
    public void TwoBlankEntityTypes_AreTheSameType()
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        workbook.AddEntity(a.Id, "R_Truck");

        DomainRuleException error = Assert.Throws<DomainRuleException>(() => workbook.AddEntity(a.Id, "R_Truck"));

        Assert.Equal("System A already has an entity called \"R_Truck\" with no entity type. Give one of them an entity type, or another name.", error.Message);
    }

    [Fact]
    public void SetEntityType_RejectsATypeThatTheSameNameAlreadyHas()
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        workbook.AddEntity(a.Id, "R_Tank", "20:100:007:001:000:000:000");
        NativeEntity second = workbook.AddEntity(a.Id, "R_Tank", "20:100:007:002:000:000:000");

        Assert.NotNull(workbook.EntityTypeProblem(a.Id, second.Id, "20:100:7:1:0:0:0"));
        Assert.Throws<DomainRuleException>(() => workbook.SetEntityType(a.Id, second.Id, "20:100:7:1:0:0:0"));
        Assert.Equal("20:100:007:002:000:000:000", second.EntityType.Value);

        Assert.Null(workbook.EntityTypeProblem(a.Id, second.Id, "20:100:007:003:000:000:000"));
        Assert.Null(workbook.EntityTypeProblem(a.Id, second.Id, "20:100:007:002:000:000:000")); // its own type
    }

    [Fact]
    public void RenameEntity_ChecksTheNewNameWithTheEntitysOwnType()
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        workbook.AddEntity(a.Id, "R_Tank", "20:100:007:001:000:000:000");
        NativeEntity other = workbook.AddEntity(a.Id, "R_Car", "20:100:007:001:000:000:000");
        NativeEntity truck = workbook.AddEntity(a.Id, "R_Truck", "20:100:007:006:000:000:000");

        Assert.NotNull(workbook.EntityNameProblem(a.Id, other.Id, "r_tank"));
        Assert.Throws<DomainRuleException>(() => workbook.RenameEntity(a.Id, other.Id, "r_tank"));

        Assert.Null(workbook.EntityNameProblem(a.Id, truck.Id, "R_Tank"));
        workbook.RenameEntity(a.Id, truck.Id, "R_Tank");
        Assert.Equal("R_Tank", truck.Name);
    }

    [Theory]
    [InlineData("20:100:007:001:000:000:000", "20:100:7:1:0:0:0", true)]
    [InlineData("20:100:007:001:000:000:000", "20:100:007:002:000:000:000", false)]
    [InlineData("", "", true)]
    [InlineData("", "20:100:007:001:000:000:000", false)]
    public void IsSameTypeAs_ComparesTheNumbers(string a, string b, bool same)
    {
        Assert.Equal(same, NativeEntityType.Parse(a).IsSameTypeAs(NativeEntityType.Parse(b)));
    }

    [Fact]
    public void SetEntityType_FillsMissingPartsWithZero_AndRejectsTextThatCannotBeOne()
    {
        var sample = new SampleWorkbook();
        long systemId = sample.System("System B").Id;
        NativeEntity entity = sample.Entity("System B", "Helo_Attack_B");

        Assert.Throws<DomainRuleException>(() => sample.Workbook.SetEntityType(systemId, entity.Id, "20::007"));
        Assert.Equal("20:120:007:001:000:000:000", entity.EntityType.Value);

        sample.Workbook.SetEntityType(systemId, entity.Id, "20:120:007");
        Assert.Equal("20:120:007:0:0:0:0", entity.EntityType.Value);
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

        CustomColumnDefinition rcs = sample.Rcs;

        sample.Workbook.RenameCustomColumn(rcs.Id, "Radar Cross Section");

        Assert.Equal("Radar Cross Section (dBsm)", rcs.HeaderText);
        Assert.Equal("5", sample.Entity("System B", "Fighter_Gen4_A").CustomValues[rcs.Id]);
        Assert.Equal("RCS (dBsm)", sample.Column("System A", "RCS").HeaderText); // System A's own is not renamed
    }

    [Fact]
    public void RemoveCustomColumn_RemovesItAndItsValues_AndLeavesOtherSystemsAlone()
    {
        var sample = new SampleWorkbook();
        CustomColumnDefinition rcs = sample.Rcs;
        SimulationSystem systemB = sample.System("System B");
        Assert.Equal(2, sample.Workbook.CountValues(rcs.Id));

        sample.Workbook.RemoveCustomColumn(rcs.Id);

        Assert.Equal(["IR", "ABC"], systemB.CustomColumns.Select(c => c.Name));
        Assert.DoesNotContain(systemB.Columns, c => c.CustomColumnId == rcs.Id);
        Assert.All(systemB.Entities, e => Assert.False(e.CustomValues.ContainsKey(rcs.Id)));
        Assert.Equal("5", sample.Entity("System A", "Fighter_RedA").CustomValues[sample.Column("System A", "RCS").Id]);
    }

    [Fact]
    public void ACustomColumn_IsOnlyOnTheSystemItWasAddedTo()
    {
        var workbook = new Workbook();
        SimulationSystem a = workbook.AddSystem("System A");
        SimulationSystem b = workbook.AddSystem("System B");
        NativeEntity tank = workbook.AddEntity(b.Id, "Tank");

        CustomColumnDefinition remarks = workbook.AddCustomColumn(a.Id, "Remarks", null, CustomColumnType.Text);

        Assert.Equal([remarks], a.CustomColumns);
        Assert.Empty(b.CustomColumns);
        Assert.Equal((7, 6), (a.Columns.Count, b.Columns.Count));
        Assert.Throws<DomainRuleException>(() => workbook.SetCustomValue(b.Id, tank.Id, remarks.Id, "note"));
    }

    [Fact]
    public void SetColumnOrder_PutsACustomColumnLast_AndTheNextOneGoesAfterIt()
    {
        var workbook = new Workbook();
        SimulationSystem system = workbook.AddSystem("System A");
        SystemColumn[] fixedColumns = [.. system.Columns];
        SystemColumn remarks = new(SystemColumnKind.Custom, workbook.AddCustomColumn(system.Id, "Remarks", null, CustomColumnType.Text).Id);
        Assert.Equal(2, system.Columns.ToList().IndexOf(remarks)); // a new one goes before SISO Entity Type

        workbook.SetColumnOrder(system.Id, [.. fixedColumns, remarks]);
        Assert.Equal([.. fixedColumns, remarks], system.Columns);

        long next = workbook.AddCustomColumn(system.Id, "Owner", null, CustomColumnType.Text).Id;
        Assert.Equal([.. fixedColumns, remarks, new(SystemColumnKind.Custom, next)], system.Columns);
    }

    [Fact]
    public void SetColumnOrder_IgnoresUnknownColumns_AndKeepsTheOnesLeftOut()
    {
        var workbook = new Workbook();
        SimulationSystem system = workbook.AddSystem("System A");

        workbook.SetColumnOrder(system.Id, [new(SystemColumnKind.Check), new(SystemColumnKind.Custom, 99), new(SystemColumnKind.EntityName), new(SystemColumnKind.Check)]);

        Assert.Equal(
            [SystemColumnKind.Check, SystemColumnKind.EntityName, SystemColumnKind.EntityType, SystemColumnKind.SisoEntityType, SystemColumnKind.SisoName, SystemColumnKind.SisoStatus],
            system.Columns.Select(c => c.Kind));
    }

    [Fact]
    public void SetCustomValue_NumberColumnRejectsText()
    {
        var sample = new SampleWorkbook();
        NativeEntity entity = sample.Entity("System B", "Helo_Attack_B");
        long systemId = sample.System("System B").Id;

        DomainRuleException error = Assert.Throws<DomainRuleException>(() =>
            sample.Workbook.SetCustomValue(systemId, entity.Id, sample.Rcs.Id, "abc"));
        Assert.Contains("RCS must be a number", error.Message, StringComparison.Ordinal);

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
    public void ReplaceImported_KeepsTheVersionThatFirstAddedEachType()
    {
        var workbook = new Workbook();
        SisoEntry tank = new(Code("1:1:222:1:1:0:0"), "Tank", SisoSource.Imported);
        SisoEntry bomber = new(Code("1:2:222:3:1:0:0"), "Bomber", SisoSource.Imported);

        workbook.ReplaceImported([tank], "v37");
        workbook.ReplaceImported([tank with { Name = "Main Battle Tank" }, bomber], "v38");
        Assert.Equal(["v37", "v38"], workbook.SisoList.Entries.Select(e => e.AddedWith));

        // A type SISO took out and brought back counts from when it came back.
        workbook.ReplaceImported([bomber], "v39");
        workbook.ReplaceImported([tank, bomber], "v40");
        Assert.Equal(["v40", "v38"], workbook.SisoList.Entries.Select(e => e.AddedWith));

        Assert.Null(workbook.AddCustomEntry(Code("1:1:222:1:1:0:200"), "Mine").AddedWith);
    }

    [Fact]
    public void ReplaceImported_KeepsTheVersionThatFirstDeprecatedEachType()
    {
        var workbook = new Workbook();
        SisoEntry tank = new(Code("1:1:222:1:1:0:0"), "Tank", SisoSource.Imported);
        SisoEntry bomber = new(Code("1:2:222:3:1:0:0"), "Bomber", SisoSource.Imported) { IsDeprecated = true };

        workbook.ReplaceImported([tank, bomber], "v37");
        Assert.Equal([null, "v37"], workbook.SisoList.Entries.Select(e => e.DeprecatedWith));

        workbook.ReplaceImported([tank with { IsDeprecated = true }, bomber], "v38");
        Assert.Equal([("v37", "v38"), ("v37", "v37")], workbook.SisoList.Entries.Select(e => (e.AddedWith, e.DeprecatedWith)));

        // No longer deprecated: the version goes too, and a later deprecation counts anew.
        workbook.ReplaceImported([tank, bomber], "v39");
        Assert.Null(workbook.SisoList.Entries[0].DeprecatedWith);
        workbook.ReplaceImported([tank with { IsDeprecated = true }, bomber], "v40");
        Assert.Equal(["v40", "v37"], workbook.SisoList.Entries.Select(e => e.DeprecatedWith));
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
    public void RemoveEntity_TakesItOutOfWhoMapsToTheType()
    {
        var sample = new SampleWorkbook();
        long systemB = sample.System("System B").Id;

        sample.Workbook.RemoveEntity(systemB, sample.Entity("System B", "Fighter_Gen4_A").Id);

        Assert.Equal(
            ["Fighter_RedA", "Fighter_Gen4_A_Late", "AIR_FTR_01", "mdl_fighter_a"],
            sample.Workbook.EntitiesMappedTo(Code("1:2:222:1:3:0:0")).Select(u => u.Entity.Name));
    }

    [Fact]
    public void RemoveSystem_TakesItsEntitiesWithIt()
    {
        var sample = new SampleWorkbook();
        long systemB = sample.System("System B").Id;

        sample.Workbook.RemoveSystem(systemB);

        Assert.DoesNotContain(sample.Workbook.Systems, s => s.Id == systemB);
        Assert.DoesNotContain(sample.Workbook.EntitiesMappedTo(Code("1:2:222:1:3:0:0")), u => u.System.Id == systemB);
    }

    [Theory]
    [InlineData("12.5", true)]
    [InlineData("-1e3", true)]
    [InlineData("", true)]
    [InlineData("NaN", false)]
    [InlineData("Infinity", false)]
    [InlineData("1e400", false)]
    [InlineData("12,5", false)]
    public void NumberColumns_TakeOnlyFiniteNumbers(string value, bool valid)
    {
        Assert.Equal(valid, CustomColumnDefinition.IsValidValue(CustomColumnType.Number, value));
    }

    [Fact]
    public void MoveSystem_ReordersSheets()
    {
        var sample = new SampleWorkbook();

        sample.Workbook.MoveSystem(sample.System("System D").Id, 0);

        Assert.Equal(["System D", "System A", "System B", "System C"], sample.Workbook.Systems.Select(s => s.Name));
    }

    [Theory]
    [InlineData(false, new[] { "alpha", "Bravo", "System 2", "System 10" })]
    [InlineData(true, new[] { "System 10", "System 2", "Bravo", "alpha" })]
    public void SortSystems_ByName_IgnoringCase_NumbersByValue(bool descending, string[] expected)
    {
        var workbook = new Workbook();
        foreach (string name in new[] { "System 10", "Bravo", "System 2", "alpha" })
        {
            workbook.AddSystem(name);
        }

        workbook.SortSystems(descending);

        Assert.Equal(expected, workbook.Systems.Select(s => s.Name));
    }

    [Fact]
    public void Revision_ChangesWithEveryEdit()
    {
        var workbook = new Workbook();
        SimulationSystem system = workbook.AddSystem("System A");
        workbook.AddSystem("System B");
        NativeEntity entity = workbook.AddEntity(system.Id, "Tank");
        CustomColumnDefinition column = workbook.AddCustomColumn(system.Id, "Notes", null, CustomColumnType.Text);
        SisoEntityType custom = Code("1:1:225:1:0:0:200");
        workbook.AddCustomEntry(custom, "Custom tank");
        var edits = new (string Name, Action Edit)[]
        {
            ("AddSystem", () => workbook.AddSystem("System C")),
            ("RenameSystem", () => workbook.RenameSystem(system.Id, "System A2")),
            ("MoveSystem", () => workbook.MoveSystem(system.Id, 1)),
            ("SortSystems", () => workbook.SortSystems(descending: false)),
            ("AddEntity", () => workbook.AddEntity(system.Id, "Truck")),
            ("RenameEntity", () => workbook.RenameEntity(system.Id, entity.Id, "Tank2")),
            ("SetEntityType", () => workbook.SetEntityType(system.Id, entity.Id, "20:100")),
            ("SetEntityNameAndType", () => workbook.SetEntityNameAndType(system.Id, entity.Id, "Tank3", "20:101")),
            ("SetEntitySiso", () => workbook.SetEntitySiso(system.Id, entity.Id, "1:1:225:1:0:0:0")),
            ("SetCustomValue", () => workbook.SetCustomValue(system.Id, entity.Id, column.Id, "note")),
            ("AddCustomColumn", () => workbook.AddCustomColumn(system.Id, "Size", "m", CustomColumnType.Number)),
            ("SetColumnOrder", () => workbook.SetColumnOrder(system.Id, system.Columns.Reverse())),
            ("RenameCustomColumn", () => workbook.RenameCustomColumn(column.Id, "Remarks")),
            ("SetCustomColumnUnit", () => workbook.SetCustomColumnUnit(column.Id, "kg")),
            ("SetCustomColumnType", () => workbook.SetCustomColumnType(column.Id, CustomColumnType.Number)),
            ("AddCustomEntry", () => workbook.AddCustomEntry(Code("1:1:225:2:0:0:200"), "Another")),
            ("RenameCustomEntry", () => workbook.RenameCustomEntry(custom, "Renamed tank")),
            ("ChangeCustomEntryCode", () => workbook.ChangeCustomEntryCode(Code("1:1:225:2:0:0:200"), Code("1:1:225:3:0:0:200"))),
            ("RemoveCustomEntry", () => workbook.RemoveCustomEntry(Code("1:1:225:3:0:0:200"))),
            ("ReplaceImported", () => workbook.ReplaceImported([new SisoEntry(Code("1:1:225:1:0:0:0"), "Tank", SisoSource.Imported)], "v2")),
            ("SetSisoFieldNames", () => workbook.SetSisoFieldNames(SisoFieldNames.Empty)),
            ("SetCustomExtraMin", () => workbook.SetCustomExtraMin(210)),
            ("RemoveCustomColumn", () => workbook.RemoveCustomColumn(column.Id)),
            ("RemoveEntity", () => workbook.RemoveEntity(system.Id, entity.Id)),
            ("RemoveSystem", () => workbook.RemoveSystem(system.Id)),
        };

        foreach ((string name, Action edit) in edits)
        {
            int before = workbook.Revision;
            edit();
            Assert.True(workbook.Revision > before, name + " did not change the revision.");
        }
    }

    [Fact]
    public void Revision_StaysForARefusedEdit_AndForGroupStates()
    {
        var workbook = new Workbook();
        SimulationSystem system = workbook.AddSystem("System A");
        workbook.AddSystem("System B");
        int before = workbook.Revision;

        Assert.Throws<DomainRuleException>(() => workbook.RenameSystem(system.Id, "system b"));
        Assert.Throws<DomainRuleException>(() => workbook.AddEntity(system.Id, " "));
        workbook.SetGroupState("mapping", ["Platform"]);

        Assert.Equal(before, workbook.Revision);
    }
}
