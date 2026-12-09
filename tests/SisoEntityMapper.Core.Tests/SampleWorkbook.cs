namespace SisoEntityMapper.Core.Tests;

/// <summary>The approved prototype's sample data (PRPs/reference/Sheet.dc.html) as a workbook for tests.</summary>
internal sealed class SampleWorkbook
{
    private static readonly (string Code, string Name)[] s_imported =
    [
        ("1:1:222:1:1:0:0", "Main Battle Tank"),
        ("1:1:222:2:1:0:0", "Armoured Fighting Vehicle"),
        ("1:1:222:3:1:0:0", "Armoured Personnel Carrier"),
        ("1:1:222:28:1:0:0", "SAM Launcher"),
        ("1:1:225:1:1:0:0", "Main Battle Tank (USA)"),
        ("1:2:222:1:3:0:0", "Fighter, Type 1"),
        ("1:2:222:1:4:0:0", "Fighter, Type 2"),
        ("1:2:222:3:1:0:0", "Bomber"),
        ("1:2:222:20:1:0:0", "Attack Helicopter"),
        ("1:2:222:21:1:0:0", "Utility Helicopter"),
        ("1:2:222:50:1:0:0", "UAV, Reconnaissance"),
        ("1:2:225:1:2:0:0", "Fighter (USA)"),
        ("1:2:225:4:1:0:0", "Tanker Aircraft (USA)"),
        ("1:2:225:20:1:0:0", "Attack Helicopter (USA)"),
        ("1:3:222:6:1:0:0", "Frigate"),
        ("1:3:225:6:1:0:0", "Frigate (USA)"),
        ("1:4:222:2:1:0:0", "Submarine"),
        ("3:1:222:1:1:0:0", "Infantry, Rifleman"),
    ];

    private static readonly (string Code, string Name)[] s_custom =
    [
        ("1:2:222:1:3:0:200", "Fighter, Type 1 (Training Variant)"),
        ("1:1:222:28:1:0:200", "SAM Launcher (Decoy)"),
        ("1:2:222:50:1:0:200", "UAV, Target Drone"),
    ];

    // (system, entity name, own entity type, SISO text, fallback target)
    private static readonly (string System, string Name, string EntityType, string Siso, bool Fallback)[] s_entities =
    [
        ("System A", "Fighter_RedA", "01:002:045:010:003:000:000", "1:2:222:1:3:0:0", false),
        ("System A", "Fighter_BlueA", "01:002:001:010:002:000:000", "1:2:225:1:2:0:0", false),
        ("System A", "Helo_Attack_01", "01:002:045:020:001:000:000", "1:2:222:20:1:0:0", false),
        ("System A", "UAV_Recon_03", "01:002:045:050:001:000:000", "1:2:222:50:1:0:0", false),
        ("System A", "Tank_MBT_01", "01:001:045:001:001:000:000", "1:1:222:1:1:0:0", false),
        ("System A", "SAM_TEL_01", "01:001:045:028:001:000:000", "1:1:222:28:1:0:0", false),
        ("System A", "Ship_FFG_01", "01:003:045:006:001:000:000", "1:3:222:6:1:0:0", false),
        ("System A", "Fighter_RedA_Trainer", "01:002:045:010:003:000:009", "1:2:222:1:3:0:200", false),
        ("System B", "Fighter_Gen4_A", "20:110:007:003:000:000:000", "1:2:222:1:3:0:0", false),
        ("System B", "Fighter_Gen4_A_Late", "20:110:007:003:001:000:000", "1:2:222:1:3:0:0", false),
        ("System B", "Fighter_Gen4_C", "20:110:001:002:000:000:000", "1:2:225:1:2:0:0", false),
        ("System B", "Helo_Attack_B", "20:120:007:001:000:000:000", "1:2:222:20:1:0:0", false),
        ("System B", "Helo_Utility_B", "20:120:007:002:000:000:000", "1:2:222:21:1:0:0", false),
        ("System B", "UAV_Recon_B", "20:150:007:001:000:000:000", "", false),
        ("System B", "Truck_Cargo_B", "10:120:007:006:000:000:000", "", false),
        ("System B", "Generic_Fighter", "20:110:000:000:000:000:000", "", true),
        ("System B", "Generic_Land", "10:100:000:000:000:000:000", "", true),
        ("System C", "AIR_FTR_01", "03:200:096:011:000:000:000", "1:2:222:1:3:0:0", false),
        ("System C", "AIR_FTR_02", "03:200:014:011:000:000:000", "1:2:225:1:2:0:0", false),
        ("System C", "AIR_HEL_01", "03:210:096:001:000:000:000", "1:2:222:20:1:0:0", false),
        ("System C", "AIR_UAV_01", "03:230:096:001:000:000:000", "1:2:222:50:1:0:0", false),
        ("System C", "GND_MBT_01", "03:100:096:001:000:000:000", "1:1:222:1:1:0:0", false),
        ("System C", "GND_SAM_01", "03:140:096:001:000:000:000", "1:1:222:28:1:0:0", false),
        ("System C", "SEA_FFG_01", "03:300:096:006:000:000:000", "1:3:222:6:1:0:0", false),
        ("System C", "GND_TRUCK_01", "03:120:096:006:000:000:000", "", false),
        ("System D", "mdl_fighter_a", "99:001:000:001:000:000:000", "1:2:222:1:3:0:0", false),
        ("System D", "mdl_fighter_blue", "99:001:000:002:000:000:000", "1:2:225:1:2:0:0", false),
        ("System D", "mdl_helo_atk", "99:001:000:010:000:000:000", "1:2:222:20:1:0:0", false),
        ("System D", "mdl_mbt_red", "99:002:000:001:000:000:000", "1:1:222:1:1:0:0", false),
        ("System D", "mdl_frigate", "99:003:000:001:000:000:000", "1:3:222:6:1:0:0", false),
        ("System D", "mdl_target_drone", "99:001:000:050:000:000:000", "1:2:222:50:1:0:200", false),
        ("System D", "mdl_placeholder", "99:000:000:000:000:000:000", "", true),
    ];

    // (pattern, A, B, C, D) — null means the system has no target for the rule.
    private static readonly (string Pattern, string? A, string? B, string? C, string? D)[] s_rules =
    [
        ("1:2:222:1:*", "Fighter_RedA", "Generic_Fighter", "AIR_FTR_01", "mdl_fighter_a"),
        ("1:1:*", "Tank_MBT_01", "Generic_Land", "GND_MBT_01", "mdl_placeholder"),
        ("1:*", null, null, null, "mdl_placeholder"),
    ];

    public SampleWorkbook()
        : this(new Workbook())
    {
    }

    /// <summary>Fills <paramref name="workbook"/> (e.g. the empty workbook of a new storage session) with the sample data.</summary>
    public SampleWorkbook(Workbook workbook)
    {
        Workbook = workbook;
        Workbook.ReplaceImported(
            s_imported.Select(e => new SisoEntry(SisoEntityType.Parse(e.Code), e.Name, SisoSource.Imported)),
            "SISO-REF-010 v30");
        foreach ((string code, string name) in s_custom)
        {
            Workbook.AddCustomEntry(SisoEntityType.Parse(code), name);
        }

        Rcs = Workbook.AddCustomColumn("RCS", "dBsm", CustomColumnType.Number);
        Ir = Workbook.AddCustomColumn("IR", "W/sr", CustomColumnType.Number);
        Abc = Workbook.AddCustomColumn("ABC", null, CustomColumnType.Text);

        foreach (string systemName in s_entities.Select(e => e.System).Distinct())
        {
            Workbook.AddSystem(systemName);
        }

        foreach ((string systemName, string name, string entityType, string siso, bool fallback) in s_entities)
        {
            SimulationSystem system = System(systemName);
            NativeEntity entity = Workbook.AddEntity(system.Id, name);
            Workbook.SetEntityType(system.Id, entity.Id, entityType);
            Workbook.SetEntitySiso(system.Id, entity.Id, siso);
            Workbook.SetFallbackTarget(system.Id, entity.Id, fallback);
        }

        SetValues("System B", "Fighter_Gen4_A", rcs: "5", ir: "900", abc: "Lot 1");
        SetValues("System B", "Fighter_Gen4_A_Late", rcs: "5", ir: "950", abc: "Lot 2");
        SetValues("System A", "Fighter_RedA", rcs: "5", ir: "900", abc: null);

        foreach ((string pattern, string? a, string? b, string? c, string? d) in s_rules)
        {
            Assert.True(SisoPattern.TryParse(pattern, out SisoPattern? parsed));
            FallbackRule rule = Workbook.AddFallbackRule(parsed!);
            SetRuleTarget(rule, "System A", a);
            SetRuleTarget(rule, "System B", b);
            SetRuleTarget(rule, "System C", c);
            SetRuleTarget(rule, "System D", d);
        }

        Workbook.SetOverride(SisoEntityType.Parse("1:2:222:1:3:0:0"), System("System B").Id, Entity("System B", "Fighter_Gen4_A").Id);
    }

    public Workbook Workbook { get; }

    public CustomColumnDefinition Rcs { get; }

    public CustomColumnDefinition Ir { get; }

    public CustomColumnDefinition Abc { get; }

    public SimulationSystem System(string name) => Workbook.Systems.Single(s => s.Name == name);

    public NativeEntity Entity(string systemName, string entityName) =>
        System(systemName).Entities.Single(e => e.Name == entityName);

    private void SetValues(string systemName, string entityName, string rcs, string ir, string? abc)
    {
        long systemId = System(systemName).Id;
        long entityId = Entity(systemName, entityName).Id;
        Workbook.SetCustomValue(systemId, entityId, Rcs.Id, rcs);
        Workbook.SetCustomValue(systemId, entityId, Ir.Id, ir);
        Workbook.SetCustomValue(systemId, entityId, Abc.Id, abc);
    }

    private void SetRuleTarget(FallbackRule rule, string systemName, string? entityName)
    {
        if (entityName is not null)
        {
            Workbook.SetFallbackTarget(rule.Id, System(systemName).Id, Entity(systemName, entityName).Id);
        }
    }
}
