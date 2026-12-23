# PRP 00: SISO Entity Mapper v1 — Overview and Shared Context

> Read this first. It holds what every other SISO Entity Mapper PRP relies on: the product, the build order, conventions, UI rules, colours and open questions.
> Each feature PRP (01–08) is implemented and validated on its own, in the order below.
> Visual reference: `PRPs/reference/Sheet.dc.html` is the interactive prototype the user approved (sample data only). Port its behaviour, not its code.

## Product

A Windows desktop app (C# / WPF) with a **spreadsheet look**. One integration engineer uses it to track how the native entity types of N simulation systems map to SISO-REF-010 entity types, so the systems interoperate when they join a common HLA/DIS federation.

**Why**
- Each system has its own entity numbering. In a federation everything is translated through SISO entity types: hub and spoke, N mappings instead of N².
- Manual tracking is error-prone. A system cannot represent a type it receives, two native types collapse to one SISO type, or a code is not a real SISO code.
- The user thinks of this data as a spreadsheet and rejected a form/dashboard UI.

**v1 end state:** the user opens a SQLite workbook (encrypted with a password, if they chose one) and sees:
- one sheet per system
- two reference sheets, **SISO Mapping** and **SISO Entity List**

They type mappings with autocomplete and see at a glance what is untagged, colliding or falling back. Every edit is saved immediately.

**Out of scope for v1:** HLA object classes, RCS/IR comparison between systems, the earlier "assessment" dashboard, munitions and other enumerations.

## PRP set and build order

| PRP | Title | Depends on | Delivers |
|---|---|---|---|
| [01](entity-mapper-01-foundation.md) | Foundation: solution and core model | — | Solution skeleton, value objects, workbook aggregate |
| [02](entity-mapper-02-domain-rules.md) | Domain rules | 01 | Checks, usage index, mapping resolver (removed, see As built), autocomplete search |
| [03](entity-mapper-03-encrypted-storage.md) | Encrypted SQLite storage | 01 | Workbook database, optionally password-encrypted; settings (last opened) |
| [04](entity-mapper-04-importers.md) | Importers and export | 01 | SISO-REF-010 XML import, entity CSV import, neutral CSV export |
| [05](entity-mapper-05-app-shell.md) | App shell | 01, 03 | Start screen, password dialogs, main window chrome, sheet tabs |
| [06](entity-mapper-06-system-sheet.md) | System sheet | 02, 04, 05 | Per-system grid, custom columns, SISO Tag filter, autocomplete |
| [07](entity-mapper-07-siso-entity-list.md) | SISO Entity List sheet | 02, 04, 05 | Imported + custom list, filters, import UI |
| [08](entity-mapper-08-siso-mapping.md) | SISO Mapping sheet | 02, 05 | Cross-system mapping view (built as a read-only coverage view; overrides and fallback rules removed) |

PRPs 02, 03 and 04 can be done in parallel after 01, and so can 06, 07 and 08 after 05. Each PRP ends with its own validation gates. Do not start a PRP until its dependencies pass theirs.

## Glossary

| Term | Meaning |
|---|---|
| Workbook | One encrypted SQLite file holding N systems, the SISO Entity List, custom columns, fallback rules and overrides |
| System | A simulation system (CGF, simulator, …) that joins federations; one sheet each |
| Entity | A row on a system sheet: one native entity of that system |
| Entity Type | The **system's own** 7-part number, e.g. `20:110:007:003:000:000:000`. Never a SISO code. |
| SISO Entity Type | SISO-REF-010 7-tuple `kind:domain:country:category:subcategory:specific:extra`, e.g. `1:2:222:1:3:0:0` |
| Imported / Custom entry | A SISO Entity List row from the SISO-REF-010 import / added by the user |
| Tagged | The entity's SISO Entity Type exists in the SISO Entity List |
| Fallback Target | **Removed.** A receive-only generic entity (e.g. `Generic_Land`); needs no SISO type |
| Fallback Rule | **Removed.** A wildcard SISO pattern (trailing `*` only) mapped to one entity per system |
| Override | **Removed.** The user's explicit choice of entity for a (SISO type, system) cell on the SISO Mapping sheet |
| Collision | **No longer a warning.** Two or more entities of one system share a SISO Entity Type; this is allowed (many to one) |
| Not Mapped | An entity with a blank SISO Entity Type: a choice, not a problem |

## Target solution layout (filled in by PRPs 01–08)

```bash
SisoEntityMapper.sln
Directory.Build.props              # Nullable=enable, TreatWarningsAsErrors=true, LangVersion=latest, ImplicitUsings=enable
.editorconfig                      # Microsoft C# conventions + the rules below
src/
  SisoEntityMapper.Core/               # pure domain: no WPF, no I/O            (PRP 01, 02)
  SisoEntityMapper.Infrastructure/     # SQLite, settings, importers           (PRP 03, 04)
  SisoEntityMapper.App/                # WPF, MVVM                             (PRP 05–08)
tests/
  SisoEntityMapper.Core.Tests/         # xUnit                                 (PRP 01, 02)
  SisoEntityMapper.Infrastructure.Tests/                                      (PRP 03, 04)
    Fixtures/
```

- Target frameworks: `net10.0` for Core, Infrastructure and tests; `net10.0-windows` for App.
- References: App → Infrastructure → Core.

## C# conventions (from the user's global instructions, mandatory in every PRP)

- Follow `.editorconfig` first, then Microsoft's C# coding and naming conventions.
- PascalCase for types and members; camelCase for locals and parameters; `_camelCase` for private fields; `I` prefix for interfaces; `Async` suffix on async methods.
- Use C# aliases (`int`, `string`); use `var` only when the type is obvious.
- One public type per file, with the file named after the type. Nullable reference types enabled.
- Keep domain logic (Core), I/O (Infrastructure) and presentation (App) separate. Prefer pure functions in Core. No business logic in code-behind.
- Before adding any helper, search for an existing one. Extract repeated logic; do not invent abstractions without a second use.
- No dead code, commented-out blocks or debug prints.
- Handle errors explicitly. Validate inputs at boundaries (file import, user input, public methods).
- Add or update tests for changed behaviour: normal path, edge cases, failure cases. State what was tested.

### Dependencies (the only packages allowed in v1)

| Package | Project | Why |
|---|---|---|
| `CommunityToolkit.Mvvm` | App | Removes INotifyPropertyChanged/ICommand boilerplate; the BCL has no equivalent |
| `Microsoft.Data.Sqlite.Core` | Infrastructure | Official ADO.NET SQLite provider; the BCL has no SQLite access |
| `SQLite3MC.PCLRaw.bundle` (SQLite3 Multiple Ciphers) | Infrastructure | Plain SQLite cannot encrypt. **Decided:** MIT-licensed, free for commercial use, and maintained by the SQLite3 Multiple Ciphers author. The SQLitePCLRaw-hosted encryption bundles (`bundle_e_sqlcipher`, `bundle_e_sqlite3mc`) are deprecated from SQLitePCLRaw 3.0. Confirm the licence in the package before adding it and record it in the README. See PRP 03. |
| `xunit` (+ runner, test SDK) | tests | Tests only |

No ORM (EF Core, Dapper). Do not reference the plain `Microsoft.Data.Sqlite` meta-package, because it pulls in the non-encrypting bundle. Any other package needs a written justification.

## UI rules (apply to every screen)

- **Validate, not Filter:** every sheet's toolbar ends with `Validate` (primary). There is no generic `Filter` button: each sheet has its own filter groups (SISO Tag, Source, Usage). `Validate` opens the Problems panel (PRP 05).
- **Spreadsheet chrome everywhere:**
  - a toolbar
  - a **formula bar**: the name box shows the selected cell by row and column name (e.g. `Row 7 · SISO Entity Type`), then `fx`, then the cell value
  - column names only (no A, B, … letters; decided 2026-12-10) and row numbers; the header row is sheet row 1, so data starts at row 2 (as built: data rows are numbered from 1, the header has no number)
  - sheet tabs at the bottom and a status bar
- **Casing:** Title Case for titles, menus, buttons, tabs, headers, labels and check values, with short words (a, an, the, and, but, or, nor, for, so, of, in, on, at, to, by, as, from, with) in lowercase unless first or last; sentence case for hints, tooltips, status lines, messages and errors. No ellipses ("…"). Keep all UI strings in one resources file.
- **Editable vs read-only must be visible:** read-only columns have a grey fill and a lock icon in the header; editable cells are white. Status colours override the grey.
- **No Insert Row / Delete Row buttons:**
  - Add a row by typing in the always-present empty row at the bottom. It shows an italic hint such as "Type An Entity Name To Add A Row…".
  - Remove a row with the Delete key or the row-header context menu.
- **Status never relies on colour alone:** the cell text always says what it is.
- **Accessibility:** all text pairs reach ≥ 4.5:1 contrast. Everything works by keyboard.
- **Errors are never swallowed:** import, open, save and export failures are shown to the user with the file name and the reason.
- **Destructive actions** (Remove Column, Delete System, Delete Row with references, Delete Rule in use) use a red danger button and always confirm. The confirmation names the item and what will be lost; Cancel is the default.

### Colours and fonts (from the prototype)

| Use | Value |
|---|---|
| Ground / surface / grid line | `#F3F3F3` / `#FFFFFF` / `#E1E1E1` |
| Text / secondary text | `#1B1B1B` / `#555555` |
| Accent / selected cell outline | `#0F6CBD` |
| Read-only cell / read-only header | `#F5F5F5` / `#EBEBEB` |
| Custom entity text / custom column header | `#0F4C81` bold / `#E8F1FB` |
| Amber (check, fallback) | background `#FFF4CE`, text `#8A4B00` |
| Red (missing, not mapped) | background `#FDE7E9`, text `#A4262C` |
| OK text | `#0E5C0E` |
| Selected row | `#EBF3FC` (status backgrounds stay visible on the selected row) |
| Fonts | Segoe UI Variable / Segoe UI; codes in Cascadia Mono |

## Shared validation gates (every PRP runs these in addition to its own)

```powershell
dotnet build SisoEntityMapper.sln -warnaserror
dotnet format SisoEntityMapper.sln --verify-no-changes
dotnet test SisoEntityMapper.sln --logger "console;verbosity=normal"
```

Fix the code, not the tests, unless a test contradicts a PRP.

## Anti-patterns (all PRPs)

- Modelling native entity types as SISO types.
- Hard-coding the prototype's sample systems or data in the app.
- Rebuilding indexes or re-sorting 10k rows on every keystroke.
- Adding HLA class, RCS/IR comparison or assessment features. They are out of scope.

## Open questions (confirm with the user; defaults in brackets)

1. **Custom columns:** shared by all systems, or per system? **Decided 2026-12-23: per system** → PRP 06
2. **Native Entity Type format:** always 7 colon-separated numeric parts, or per-system formats? [7 numeric parts, widths free] → PRP 01
3. **Export formats:** what config file does each real system need? [neutral CSV stub] → PRP 04
4. **Re-import of a newer SISO version:** how to show retired codes still in use, and custom codes that became official? [keep them; flag in a later version] → PRP 04, 07
5. **Several federations:** one workbook per federation, or several in one? [one per federation] → PRP 03
6. **Users:** single editor, or shared editing with history? [single editor; not opened from a network share by two people] → PRP 03
7. **Deployment:** portable folder (default workbook writable next to the exe) or installer (Program Files is read-only)? [portable] → PRP 03, 05
8. **Password policy:** longer minimum, complexity, auto-lock? [8 characters minimum, no auto-lock] → PRP 03, 05
9. **Nearest SISO parent** for custom codes: needed in v1? [no] → PRP 07

## As built (2026-12-18, version 0.2.2)

The plan above is kept as written; where the product changed, the feature PRPs' "As built" sections say how. In short:

- **Removed:** fallback targets, fallback rules, SISO Mapping overrides and collision warnings. An entity is mapped to one SISO type or not mapped; several entities may share a type. Old workbooks still open; their rules and overrides are dropped on the next save.
- **SISO Mapping** is a read-only coverage view (PRP 08). **SISO Entity List** adds custom entries through an inline row from the right-click menu; the Add Custom Entity dialog is gone (PRP 07).
- **Every sheet:** a search box (Ctrl+F) that highlights its matches; one Filters button with the sheet's filters plus a by-code filter (Kind, Domain, Country, Category), combined with AND and shown as chips with Clear All; a Details pane (F4) for the selected row's SISO entity type; Ctrl+C copies cells to Excel as a table.
- **Rows are numbered from 1**; the header row has no number (was: header = row 1).
- **Casing:** as in UI rules above.
- **Fonts:** Segoe UI Variable everywhere, codes with tabular digits (no Cascadia Mono in the grid).
- **Theme:** View › Theme › Light / Dark (dark: neutral greys, Windows blue accent).
- **Menus:** File, View, Help (Help › About, PRP 05).
- **Releases:** GitHub releases of `luxcan/siso-entity-mapper`; the app never goes online. From 0.2.2 a release is one `SisoEntityMapper.exe` with the .NET runtime, the SISO-REF-010 list and the licence texts inside it (`scripts/Publish-Release.ps1`); earlier releases were a zip.
