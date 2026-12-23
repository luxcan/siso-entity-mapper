# PRP 02: Domain Rules — Checks, Usage, Mapping Resolver, Autocomplete Search

> Depends on: [PRP 01](entity-mapper-01-foundation.md). Read [PRP 00](entity-mapper-00-overview.md) for conventions.

## Goal

Implement every rule that decides what the sheets display, as pure, tested Core services:
- the Check values for system rows and custom SISO entries
- the usage index
- the SISO Mapping cell resolver
- autocomplete search and ranking

## Why

The UI PRPs (06–08) should only bind to these results. Keeping the rules in Core makes them testable without WPF and keeps every sheet consistent.

## What

### Usage index

`UsageIndex.Build(Workbook)` maps each SISO code to the systems that map it **directly**: entities whose `SisoType` equals the code. Fallback targets and fallback-rule coverage are excluded. Build it once per change, never per row.

### System-row Check (`EntityCheck`)

First match wins. The result has a kind and Title Case display text.

| # | Condition | Kind | Text |
|---|---|---|---|
| 1 | Entity is a fallback target | FallbackTarget | `Fallback Target` |
| 2 | SISO text empty | NoSisoType | `No SISO Type` |
| 3 | Not parseable, or code not in the SISO Entity List | NotInList | `Not in SISO Entity List` |
| 4 | An earlier entity in the same system (fallback targets excluded) has the same code | Collision | `Collision (Row n)`: n is the sheet row of the first one (entity index + 2) |
| 5 | Code is a custom entry | OkCustom | `OK (Custom Entity)` |
| 6 | Otherwise | Ok | `OK` |

### Tag state (for the SISO Tag filter)

- `Tagged`: Check is Ok, OkCustom or Collision.
- `Untagged`: Check is NoSisoType or NotInList.
- `FallbackTarget`: neither; such entities are never counted as Not Tagged.

### Custom-entry Check (`CustomEntryCheck`)

First match wins; it applies to custom entries only.

| # | Condition | Text |
|---|---|---|
| 1 | Not 7 numeric parts, or a field out of range (Country 0–65535, others 0–255) | `Field Out Of Range` |
| 2 | The same code exists as an imported entry | `Conflicts with SISO` |
| 3 | Extra < workbook `CustomExtraMin` (default 200) | `Outside Custom Range` |
| 4 | Otherwise | `OK` |

A custom entry's **code is locked** (not editable) while the usage index lists any system for it. Its name stays editable.

### Mapping resolver (`MappingResolver`)

- **Rows** = the SISO codes used directly by at least one system, plus every fallback rule.
- **Cells**: for each row and each system, the first match wins.

```csharp
public enum MappingKind { Override, Direct, Fallback, NotMapped }
public sealed record MappingCell(MappingKind Kind, NativeEntity? Entity, SisoPattern? ViaRule, int CandidateCount);

MappingCell Resolve(SisoEntityType type, SimulationSystem system, Workbook wb)
{
    var direct = DirectMatches(type, system);              // SisoType == type, not fallback targets, in row order
    if (wb.TryGetOverride(type, system.Id, out var chosen))
        return new(MappingKind.Override, chosen, null, direct.Count);
    if (direct.Count > 0)
        return new(MappingKind.Direct, direct[0], null, direct.Count);  // Count > 1 => unresolved collision
    var rule = wb.FallbackRules
        .Where(r => r.Pattern.Matches(type) && r.EntityBySystem.ContainsKey(system.Id))
        .MaxBy(r => r.Pattern.Specificity);                // trailing-only wildcards => no ties
    return rule is null
        ? new(MappingKind.NotMapped, null, null, 0)
        : new(MappingKind.Fallback, EntityById(rule.EntityBySystem[system.Id]), rule.Pattern, 0);
}
```

- **Fallback-rule rows:** each cell is the rule's entity for that system, or NotMapped.
- **Display text** is produced here, so every sheet shows the same wording:
  - Override with CandidateCount > 1 → `"<name>  (Chosen Of n)"`; otherwise just the name.
  - Direct with CandidateCount > 1 → `"<name>  (Collision: n Candidates)"`.
  - Fallback → `"<name>  (rule <pattern short form>)"`, e.g. `Generic_Land  (rule 1:1:*)`.
  - NotMapped → `Not Mapped`.
- **Summary** for a set of rows: mapped SISO types (non-rule rows), and counts of fallback cells, not-mapped cells and overrides.

### Autocomplete search (`SisoSuggestionService`)

`Search(string query, long currentSystemId, UsageIndex usage, int max = 25)` returns `(IReadOnlyList<Suggestion> Items, int Total)`. It always searches the **whole** SISO Entity List, imported plus custom, ignoring any sheet filter. The popup shows about seven rows at a time and scrolls to the rest (25 since 2026-12-23, 7 before).

- **Normalise the query:** replace `.` with `:`, trim, lower-case, and strip leading zeros in each field.
- **Code hit:** the code starts with the query. **Name hit:** the name contains the query, case-insensitive.
- **Score** (lower is better; ties broken by code order):
  - +8 if no system uses the code
  - +16 more if no system uses it and SISO marks it deprecated (unused deprecated codes come last)
  - +1 if the current system already uses it (it would collide)
  - code hit on whole fields (the query ends with `:`, equals the code, or is followed by `:` in the code) → +0; code hit on a partial field → +2; name hit only → +4
  - +1 if the name hit is not at a word start
- **Suggestion fields:** Code, Name, IsCustom, and the usage tag:
  - `UsedHere` when the current system already uses the code
  - `UsedBy(list of system names)` when other systems use it
  - `None` otherwise
- **Header text:**
  - total > max → `Showing 7 Of N · Keep Typing To Narrow`
  - otherwise → `N Matches` (`1 Match` when there is one)
- **No match:** the UI offers `Add "<query>" As Custom Entity…`. Expose a `CanAddAsCustom(query)` that is true when the query parses as a SISO code that is not already in the list.
- **Performance:** precompute normalised code and name strings once per list change. A query over 20k entries must take < 100 ms.

## All Needed Context

```yaml
- file: PRPs/reference/Sheet.dc.html
  why: working reference logic in the Component class: checkFor(), customCheck(), matches(), usageMap(),
       tagOf(), and MAP_ROWS for expected resolver output. Port the behaviour, not the code.
- file: PRPs/entity-mapper-01-foundation.md
  why: the types these services consume
```

### Gotchas

- Collision row numbers are **sheet rows** (index + 2), because the header is row 1.
- `UsageIndex` counts direct mappings only. Do not count fallback coverage as usage.
- A new custom entry that nobody uses yet is `Not Used`. The usage index must be rebuilt after every mapping edit.
- Overrides survive the collision they resolved disappearing. They then become plain overrides (CandidateCount ≤ 1).

## Implementation Blueprint

```yaml
Task 1 – UsageIndex.
Task 2 – EntityCheck + TagState + CustomEntryCheck.
Task 3 – MappingResolver (+ display text + summary).
Task 4 – SisoSuggestionService (+ normalisation cache).
```

## Validation

Run the shared gates from PRP 00. Required tests, using the prototype's sample data as fixtures:

- **EntityCheck:** one test per row of the table, plus precedence (a fallback target with a colliding code → `Fallback Target`; empty beats collision).
- **CustomEntryCheck:** `1:2:222:1:3:0:200` → `OK`; `1:2:222:1:3:0:90` → `Outside Custom Range`; a code equal to an imported one → `Conflicts with SISO`; `1:2:70000:…` → `Field Out Of Range`.
- **Resolver:**
  - `Fighter_Gen4_A  (Chosen Of 2)` (override over a collision)
  - `Generic_Land  (rule 1:1:*)` for `1:1:222:28:1:0:0` on System B
  - custom `1:2:222:1:3:0:200` falling back via `1:2:222:1:*` on System B
  - `Not Mapped`
  - the most specific rule wins over `1:*`
  - summary counts
- **Search:**
  - `1:2:222:` lists used codes first
  - `heli` matches by name
  - `1:2:222:2` returns `…:20:…` and `…:21:…`
  - a `UsedHere` code ranks below the same tier used elsewhere
  - `01:002:0222:` equals `1:2:222:`
  - header text cases
  - benchmark: 20k entries, < 100 ms

## Done

- [ ] All services are pure, with no WPF or I/O. Every rule in this PRP has a test.

## As built (2026-12-18)

- **Removed:** fallback targets, fallback rules, overrides and collision warnings, so `MappingResolver`, `MappingKind` and `SisoPattern` are gone. The SISO Mapping sheet uses `MappingCoverage.Build(Workbook)` instead: one row per SISO type some entity maps to, with every entity of each system that maps to it (several are fine) and in how many systems it is mapped.
- **`EntityCheck`** (first match wins): blank SISO text → `Not Mapped` (`NotMapped`: a choice, not a problem); not parseable or not in the list → `Not in SISO Entity List`; custom entry → `OK (Custom Entity)`; otherwise `OK`. Rows are numbered from 1 (`EntityCheck.FirstDataRow`).
- **Tag state:** `Untagged` for Not Mapped and Not in SISO Entity List, otherwise `Tagged`. No third state.
- **`CustomEntryCheck`:** `Conflicts with SISO`, `Outside Custom Range` or `OK`. `Field Out Of Range` cannot occur: an invalid code is refused when it is typed.
- **`WorkbookValidator`** lists, per system in tab order, SISO types not in the list (errors) and Number-column values that are not numbers (warnings), then custom entries with a non-OK check (warnings). Not Mapped is not listed.
- **Search:**
  - `Matches(normalizedQuery, code, lowerCaseName, typedQuery)` also matches the name against the query as typed, so "Mk.2" finds names with dots (normalising turns dots into colons). The same rule drives every sheet's search box, not only the autocomplete.
  - The word-start rule (+1 when the name hit is not at a word start) uses `ContainsAtWordStart`, a plain scan that agrees with the regex `\b` + value (tests cross-check it against `Regex`), instead of building two `Regex` objects per keystroke. Same results, about twice as fast on the full 27,301-entry list.
