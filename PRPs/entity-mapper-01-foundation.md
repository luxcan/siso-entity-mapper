# PRP 01: Foundation — Solution and Core Model

> Depends on: nothing. Read [PRP 00](entity-mapper-00-overview.md) first (conventions, glossary, layout).

## Goal

Create the solution skeleton and the pure domain model in `SisoEntityMapper.Core`: value objects and the workbook aggregate. Everything is unit-tested, and there is no UI or I/O.

## Why

Every later PRP builds on these types. Getting parsing, ranges and the aggregate's invariants right here keeps the rules out of the UI and the database code.

## What

### Solution

- `SisoEntityMapper.sln` with `src/SisoEntityMapper.Core`, `src/SisoEntityMapper.Infrastructure` (empty for now), `src/SisoEntityMapper.App` (an empty WPF app that starts), `tests/SisoEntityMapper.Core.Tests` and `tests/SisoEntityMapper.Infrastructure.Tests`.
- `Directory.Build.props`: `Nullable=enable`, `TreatWarningsAsErrors=true`, `LangVersion=latest`, `ImplicitUsings=enable`.
- `.editorconfig` encoding the conventions in PRP 00 (naming rules, `var` preferences, file-scoped namespaces).

### Value objects

```csharp
public readonly record struct SisoEntityType(
    byte Kind, byte Domain, ushort Country, byte Category, byte Subcategory, byte Specific, byte Extra)
    : IComparable<SisoEntityType>
{
    // Accepts ':' or '.', trims whitespace, strips leading zeros, requires exactly 7 numeric parts.
    // Country 0–65535; every other field 0–255.
    public static bool TryParse(string? text, out SisoEntityType value);
    public static SisoEntityType Parse(string text);   // throws FormatException with the reason
    public override string ToString();                 // canonical "1:2:222:1:3:0:0"
    public int CompareTo(SisoEntityType other);        // numeric, field by field
}

public sealed record SisoPattern
{
    // Trailing wildcards only: "1:2:222:1:*:*:*" or the short form "1:2:*" (missing trailing fields = '*').
    // "1:*:3" is invalid (a fixed field after a wildcard).
    public IReadOnlyList<int?> Fields { get; }         // length 7, null = '*'
    public int Specificity { get; }                    // number of fixed fields
    public bool Matches(SisoEntityType type);
    public static bool TryParse(string? text, out SisoPattern? pattern);
    public override string ToString();                 // canonical long form
}

public readonly record struct NativeEntityType
{
    // The system's own number: 7 colon-separated numeric parts, widths free (open question 2), stored as entered.
    // Empty is allowed (not yet known).
    public static bool TryParse(string? text, out NativeEntityType value);
    public string Value { get; }
}
```

### Aggregate

```csharp
public enum SisoSource { Imported, Custom }
public sealed record SisoEntry(SisoEntityType Code, string Name, SisoSource Source);

public enum CustomColumnType { Text, Number }   // only these two in v1
public sealed class CustomColumnDefinition { long Id; string Name; string Unit; CustomColumnType Type; int SortOrder; }

public sealed class NativeEntity
{
    long Id; string Name; NativeEntityType EntityType;
    string? SisoText;            // as typed: may be empty, valid-but-unknown, or not parseable
    bool IsFallbackTarget;
    IReadOnlyDictionary<long, string> CustomValues;   // column id -> value
    SisoEntityType? SisoType;    // parsed SisoText, null if empty or invalid
}

public sealed class SimulationSystem { long Id; string Name; int SortOrder; IReadOnlyList<NativeEntity> Entities; }

public sealed class FallbackRule { long Id; SisoPattern Pattern; int SortOrder; IReadOnlyDictionary<long, long> EntityBySystem; } // systemId -> entityId
public sealed record MappingOverride(SisoEntityType Code, long SystemId, long EntityId);

public sealed class SisoEntityList   // imported + custom, lookup by code (dictionary), sorted enumeration
public sealed class Workbook          // aggregate root
{
    string SisoVersion; byte CustomExtraMin = 200;
    // Systems: Add(name) / Rename / Remove (cascades entities, rule targets, overrides)
    // Entities: Add / Update / Remove within a system; names unique per system (case-insensitive)
    // Custom columns: Add / Rename / SetUnit / SetType / Remove (removes the values)
    // SISO list: AddCustom(code, name), UpdateCustom, RemoveCustom, ReplaceImported(entries, version) keeps custom entries
    // Fallback rules: Add(pattern) unique, SetTarget(ruleId, systemId, entityId?), Remove
    // Overrides: Set(code, systemId, entityId) / Clear(code, systemId)
}
```

Members are shown as fields for brevity. Use properties with private setters and mutation through methods, so the invariants hold:
- unique names
- no rule or override pointing at an entity of another system
- removing an entity clears the rule targets and overrides that point at it

## All Needed Context

```yaml
- file: PRPs/entity-mapper-00-overview.md
  why: conventions, glossary, dependency policy
- file: PRPs/reference/Sheet.dc.html
  why: sample data (SISO_LIST, SYS, MAP_ROWS) to reuse as test data
- url: https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions
```

### Gotchas

- SISO **Country is 16-bit** (0–65535); every other field is 8-bit. Do not use `byte` for Country.
- `TryParse` must not throw. Return false for null, empty, the wrong part count, non-numeric parts or out-of-range values.
- Keep `SisoText` (what the user typed) separate from the parsed `SisoType`, so an unknown or invalid code survives a round trip.
- Fallback-target entities keep `SisoText` empty by design.

## Implementation Blueprint

```yaml
Task 1 – Skeleton: create the sln, projects, Directory.Build.props and .editorconfig. The App shows an empty window.
Task 2 – SisoEntityType, SisoPattern, NativeEntityType with tests.
Task 3 – SisoEntry, SisoEntityList, CustomColumnDefinition, NativeEntity, SimulationSystem, FallbackRule,
         MappingOverride, Workbook with tests.
```

## Validation

Run the shared gates from PRP 00. Required tests:

- `SisoEntityType`:
  - `1.2.222.1.3.0.0` equals `1:2:222:1:3:0:0`; ` 01:02:0222:1:3:0:0 ` parses; Country `65535` is ok, `65536` fails
  - any other field `256` fails; 6 or 8 parts fail; `a:b:…` fails
  - `ToString` is canonical; `CompareTo` orders `1:2:222:2:…` before `1:2:222:20:…`
- `SisoPattern`: `1:2:*` equals `1:2:*:*:*:*:*`; `1:*:3` is rejected; Specificity; Matches for exact, wildcard and non-matching cases.
- `NativeEntityType`: 7 numeric parts ok; empty ok; 6 parts or letters rejected.
- `Workbook`:
  - duplicate system name rejected
  - renaming a column keeps its values; removing it removes them
  - `ReplaceImported` keeps custom entries and updates `SisoVersion`
  - removing an entity clears its rule targets and overrides; removing a system cascades
  - an override cannot point at an entity of another system

## Done

- [ ] The solution builds; the empty App starts.
- [ ] All tests above pass; Core references no WPF or I/O assemblies.
