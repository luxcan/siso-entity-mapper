using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// A workbook made for the filter tests: several Kinds, Domains and countries, a deprecated entry and a deprecated
/// country, domain and kind, custom entries, entities that share a type, unmapped entities, a code not in the list, and
/// names with dots.
/// </summary>
internal sealed class FilterWorkbook
{
    public const string Tank = "1:1:222:1:1:0:0";        // Platform › Land › Russia: "Tank › T-80"
    public const string Abrams = "1:1:225:1:1:0:0";      // Platform › Land › USA
    public const string OldAfv = "1:1:222:2:0:0:0";      // deprecated entry
    public const string Su27 = "1:2:222:1:3:0:0";        // Platform › Air › Russia
    public const string F15 = "1:2:225:1:2:0:0";         // Platform › Air › USA: "Fighter › F-15 Mk.2"
    public const string Hydra = "1:3:82:6:1:0:0";        // Platform › Surface › Greece (a deprecated country)
    public const string R73 = "2:2:222:1:1:0:0";         // Munition › Anti-Air › Russia
    public const string Rifleman = "3:1:0:1:0:0:0";      // Life form
    public const string TankTrainer = "1:1:222:1:1:0:200"; // custom, used
    public const string F15Trainer = "1:2:225:1:2:0:200";  // custom, not used
    public const string Unknown = "1:9:9:9:9:9:9";       // not in the list
    public const string Kilo = "1:4:222:2:1:0:0";        // Platform › Subsurface (a deprecated domain) › Russia
    public const string OldEnvironmental = "4:1:0:1:0:0:0"; // Kind 4 (a deprecated kind)

    private static readonly (string Code, string Name, bool Deprecated)[] s_imported =
    [
        ("1:1:222:1:0:0:0", "Tank", false),
        (Tank, "Tank › T-80", false),
        ("1:1:222:1:2:0:0", "Tank › T-90", false),
        (OldAfv, "Armored Fighting Vehicle", true),
        ("1:1:225:1:0:0:0", "Tank", false),
        (Abrams, "Tank › M1 Abrams", false),
        ("1:2:222:1:0:0:0", "Fighter", false),
        (Su27, "Fighter › Su-27", false),
        ("1:2:225:1:0:0:0", "Fighter", false),
        (F15, "Fighter › F-15 Mk.2", false),
        ("1:3:82:6:0:0:0", "Frigate", false),
        (Hydra, "Frigate › Hydra Class", false),
        (R73, "Air-to-Air Missile › R-73", false),
        (Rifleman, "Rifleman", false),
        (Kilo, "Submarine › Kilo Class", false),
        (OldEnvironmental, "Old Environmental", false),
    ];

    public FilterWorkbook()
    {
        Workbook.ReplaceImported(
            s_imported.Select(e => new SisoEntry(SisoEntityType.Parse(e.Code), e.Name, SisoSource.Imported) { IsDeprecated = e.Deprecated }),
            "SISO-REF-010 test");
        Workbook.AddCustomEntry(SisoEntityType.Parse(TankTrainer), "T-80 Trainer");
        Workbook.AddCustomEntry(SisoEntityType.Parse(F15Trainer), "F-15 Trainer");
        Workbook.SetSisoFieldNames(new SisoFieldNames(
            new Dictionary<int, string> { [1] = "Platform", [2] = "Munition", [3] = "Life form", [4] = "Environmental" },
            [
                new SisoDomainNames(
                    new HashSet<int> { 1, 3 },
                    new Dictionary<int, string> { [1] = "Land", [2] = "Air", [3] = "Surface", [4] = "Subsurface" },
                    Deprecated: new HashSet<int> { 4 }),
                new SisoDomainNames(new HashSet<int> { 2 }, new Dictionary<int, string> { [2] = "Anti-Air" }),
            ],
            new Dictionary<int, string> { [82] = "Greece (GRC)", [222] = "Russia (RUS)", [225] = "United States of America (USA)" },
            deprecatedKinds: new HashSet<int> { 4 },
            deprecatedCountries: new HashSet<int> { 82 }));

        Alpha = Add("Alpha",
        [
            ("T80_A", "10:001:045:001:001:000:000", Tank),
            ("T80_B", "10:001:045:001:002:000:000", Tank),
            ("Abrams_A", "10:001:001:001:001:000:000", Abrams),
            ("SU27_A", "10:002:045:001:003:000:000", Su27),
            ("F15.A", "10:002:001:001:002:000:000", F15),
            ("Hydra_A", "10:003:082:006:001:000:000", Hydra),
            ("AFV_Old", "10:001:045:002:000:000:000", OldAfv),
            ("Trainer_A", "10:001:045:001:001:000:009", TankTrainer),
            ("Unmapped_A", "10:000:000:000:000:000:000", string.Empty),
            ("Bad_A", "10:009:009:009:009:009:009", Unknown),
        ]);
        Bravo = Add("Bravo",
        [
            ("T80_Bravo", "20:001:007:001:000:000:000", Tank),
            ("R73_B", "20:002:007:001:001:000:000", R73),
            ("Rifle_B", "20:003:000:001:000:000:000", Rifleman),
            ("Abrams_B", "20:001:001:001:000:000:000", Abrams),
            ("Unmapped_B", "20:000:000:000:000:000:000", string.Empty),
        ]);
        Charlie = Add("Charlie",
        [
            ("T80_C", "30:001:007:001:000:000:000", Tank),
            ("Abrams_C", "30:001:001:001:000:000:000", Abrams),
            ("Kilo_C", "30:004:007:002:000:000:000", Kilo),
            ("Env_C", "30:010:000:000:000:000:000", OldEnvironmental),
        ]);
    }

    public Workbook Workbook { get; } = new();

    public SimulationSystem Alpha { get; }

    public SimulationSystem Bravo { get; }

    /// <summary>A deprecated-domain and a deprecated-kind type, and the two types every system has.</summary>
    public SimulationSystem Charlie { get; }

    private SimulationSystem Add(string name, (string Name, string Type, string Siso)[] entities)
    {
        SimulationSystem system = Workbook.AddSystem(name);
        foreach ((string entityName, string type, string siso) in entities)
        {
            NativeEntity entity = Workbook.AddEntity(system.Id, entityName);
            Workbook.SetEntityType(system.Id, entity.Id, type);
            Workbook.SetEntitySiso(system.Id, entity.Id, siso);
        }

        return system;
    }
}
