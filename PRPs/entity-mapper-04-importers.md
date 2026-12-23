# PRP 04: Importers and Export — SISO-REF-010 XML, Entity CSV, Neutral CSV Export

> Depends on: [PRP 01](entity-mapper-01-foundation.md). Read [PRP 00](entity-mapper-00-overview.md) for conventions.

## Goal

Infrastructure services that turn external files into domain data and back:

1. `SisoRef010XmlImporter`: reads the SISO-REF-010 XML and returns every entity type with a readable name and the release version.
2. `EntityCsvImporter`: reads one system's entities from CSV.
3. `EntityCsvExporter`: "Export CSV" of one system sheet, plus "Export CSV Template" (header row only).

## Why

- The SISO Entity List starts as a **full import** of SISO-REF-010. The real mapping is a subset of it, and the user adds custom entries on top.
- Systems often already have entity lists in spreadsheets, so CSV import saves retyping.
- Real per-system config formats are not yet known (open question 3), so export is a neutral CSV for now.

## What

### SISO-REF-010 XML importer

- `Import(Stream xml) → SisoImportResult(string Version, IReadOnlyList<SisoEntry> Entries, IReadOnlyList<string> Warnings)`. Every entry has `Source = Imported`.
- **Entity types form a hierarchy.** Each country/kind/domain block contains category → subcategory → specific → extra, and each level has a value and a description. Emit one entry for **every level that is a complete entity type in the file**, building the full 7-tuple with missing lower fields set to 0. Then fallback rules (e.g. `1:2:222:1:*`) and custom variants have named parents.
- **Verified structure (SISO-REF-010 v37):** root `<ebv title="SISO-REF-010-v37" date="…">`; the entity types are in `<cet uid="30">` (ignore other `cet` tables, e.g. uid 207 aggregates). Each `<entity kind domain country>` holds `category → subcategory → specific → extra`, each with `value` and `description`. Implemented in `SisoRef010XmlImporter` (static); the real file gives 27,301 entries in about 0.2 s.
- **Child with value 0** (e.g. subcategory 0 "Flare, Other") has its parent's code: keep the parent's entry, still read its children. Not a duplicate.
- **Deprecated:** `deprecated="true"` or `"1"` sets `SisoEntry.IsDeprecated`, inherited by children. Deprecated entries are imported so old mappings still resolve; autocomplete ranks unused deprecated codes last (PRP 02).
- **`subcategory_xref`** (values come from another table; 2 in v37): skipped with a warning.
- **Name** = the description path joined with ` › `, e.g. `Fighter › Type 1 › Variant`. Do not use the leaf description alone; it is often meaningless out of context.
- **Version** comes from the file's own metadata. If it is missing, use the file name and add a warning.
- **Duplicates** (the same 7-tuple twice): keep the first and add a warning.
- **Errors:** reject a malformed file with a clear message naming the file and the reason. Never import partially.
- **Merging is not done here.** `Workbook.ReplaceImported(entries, version)` from PRP 01 replaces the imported entries and keeps custom ones; PRP 07 calls both and persists through PRP 03. Return a summary for the confirmation dialog: counts of added, removed and unchanged entries, plus the number of removed codes still used by systems.

### Entity CSV importer

- `Import(Stream csv, IReadOnlyList<CustomColumnDefinition> columns) → CsvImportResult(rows, errors)`.
- UTF-8 (with or without BOM). Comma separator. Quoted fields per RFC 4180. Header row required.
- **Required headers:** `Entity Name`, `Entity Type`. Optional: `SISO Entity Type` (left out → the entities import unmapped), and custom columns by name (case-insensitive), with or without their unit in brackets, e.g. `RCS` or `RCS (dBsm)`.
- **Validation:**
  - Unknown headers are **skipped quietly** (decided 2026-12-21: the success message no longer names them). A header that looks like a known column (same letters and digits, or one typo away for names of 6+ letters, e.g. `SISO Entity Types`; `Entity Note` is a column of its own and is skipped) is an **error**, so a typo never drops its values.
  - Within a row: an invalid Entity Type, a non-numeric value in a Number column, or a duplicate entity (the same name with the same Entity Type; the same name with another type is fine) → errors collected per row (line number + reason). A row with any problem is left out whole; **the other rows import** (decided 2026-12-23, all or nothing before), and the message says how many came in and lists the rows left out. A problem with the file or its headers still imports nothing.
  - Unknown or unparseable SISO codes are **allowed**. They are kept as typed and show `Not in SISO Entity List` in Check.

### Bundled SISO entity list

- The app ships the latest SISO-REF-010 XML as `src/SisoEntityMapper.App/Data/SISO-REF-010.xml` (copied to the output folder, not embedded, so it can be replaced without a rebuild).
- **New Workbook** imports the bundled file automatically, so every new workbook starts with the full SISO Entity List (PRP 05).
- `Import From SISO-REF-010 XML` (PRP 07) offers two choices: `Bundled Version (<version>)` and `Choose File…`.
- If the bundled file is missing or fails to parse, New Workbook still succeeds with an empty list, and shows a message naming the file and the reason.
- To update: replace the file, and record the version in `README.md`.
- **As built (2026-12-18, version 0.2.2): the release is one exe.** The XML is embedded in it (`EmbeddedResource`, read through `BundledSisoList`) instead of copied beside it. Nothing beside the exe overrides it (an old `Data` folder from a zip release would otherwise hide a newer list); a newer list goes into a workbook through File › Import From SISO-REF-010 XML. A missing or broken list names where it was read from: the path, or "The Copy Inside SisoEntityMapper.exe".

### As built: entity CSV

- `EntityImporter.Read(stream, format, workbook, systemId)` reads CSV or Excel (.xlsx) → `EntityImportResult(Rows, Errors, SkippedHeaders)` with `SkippedRows`; `Apply(...)` adds the good rows. (Planned as `EntityCsvImporter`; renamed when Excel import was added.)
- **Headers are matched by name, in any order** (case and extra spaces ignored). Custom columns by name or `Name (Unit)`; a clearly different unit is an unknown header and is skipped. `SISO Name`, `SISO Status` and `Check` are accepted and ignored, so an exported file imports back unchanged; so is `Fallback Target` from older files. Excel cells right of the last header are ignored.
- **Errors** (all reported, nothing imported): a header that looks like a known column, a missing required header (Entity Name, Entity Type), two headers for the same column, more values than headers (CSV only), blank entity name, or the same name with the same Entity Type (in the file or already in the system; the same name with a different type imports), invalid Entity Type, non-number in a Number column, malformed quotes. Messages are plain sentences that say what to do, e.g. "Line 3: Entity Type "1:2:3" is not valid. An entity type needs 7 numbers separated by ':', …".
- **Export** (the Export dialog, PRP 06) writes the chosen columns in the sheet's order, as CSV or Excel: Entity Name (always), Entity Type, custom columns (`Name (Unit)`), SISO Entity Type, SISO Name, SISO Status, Check. Fallback Target is no longer exported. CRLF; write the file as UTF-8 with BOM (`EntityCsvColumns.FileEncoding`) so Excel reads non-ASCII names.
- The custom-column number rule lives in `CustomColumnDefinition.IsValidValue` (Core), shared by the sheet and the import.

### Neutral CSV export

- `Export(SimulationSystem, IReadOnlyList<CustomColumnDefinition>, SisoEntityList) → CSV` with columns `Entity Name, Entity Type, SISO Entity Type, SISO Name, <custom columns with units>`. A later import must read it back unchanged.

## All Needed Context

```yaml
- doc: SISO-REF-010 (Reference for Enumerations for Simulation Interoperability), XML edition
  where: SISO Data Files page, https://www.sisostandards.org/page/DataFiles (the download is in the SISO
         Communities library and needs a free Guest Member login; automated download is blocked)
  critical: Get the REAL file from the user (or a trimmed excerpt). Put a trimmed copy in
            tests/SisoEntityMapper.Infrastructure.Tests/Fixtures/siso-ref-010-excerpt.xml and write the parser against it.
            The hierarchy described above is from memory: verify the element and attribute names before coding.
- doc: SISO licence terms
  why: **decided: the app ships the latest SISO-REF-010 XML itself.** The app is free to download and not
       commercial, so SISO's licence allows this (it covers non-commercial use of all the material). Required:
       the attribution "Reprinted with permission from SISO Inc." in the About box, README and
       THIRD-PARTY-NOTICES.md. SISO publishes the machine-readable
       enumerations royalty-free; keep SISO's copyright and licence notice with the bundled file and in
       THIRD-PARTY-NOTICES.md.
- url: https://www.rfc-editor.org/rfc/rfc4180
  why: CSV quoting rules
```

### Gotchas

- The XML is large. Use `XmlReader` (streaming) or a single `XDocument` load, but not repeated XPath scans per entity. Importing the full file should take seconds, not minutes.
- Country is 16-bit. Parse it with `ushort` and reject values over 65535 with a warning, not a crash.
- Descriptions may contain commas, quotes and non-ASCII characters. Keep them as Unicode, and escape them properly in the CSV export.
- Do not write a CSV parser from scratch if a short, correct RFC 4180 reader fits in one small class. Search the codebase first. **Do not add a CSV package**; the BCL plus ~80 lines is enough.

## Implementation Blueprint

```yaml
Task 1 – Obtain the real XML from the user; create the trimmed fixture (a few countries, all levels, one duplicate).
Task 2 – SisoRef010XmlImporter + tests.
Task 3 – Csv reader (RFC 4180) + EntityCsvImporter + tests.
Task 4 – EntityCsvExporter + round-trip test.
```

## Validation

Run the shared gates from PRP 00. Required tests:

- **XML:** the fixture yields the expected count, a few exact codes with their path names, the version string, a warning for the duplicate, and a clear error (nothing imported) for a truncated file.
- **CSV import:**
  - the happy path with custom columns, with and without units in the header
  - unknown headers → skipped (the result still lists them; the app does not show them); a look-alike header (`SISO Entity Types`) → error
  - a non-numeric Number value → a row error with its line number
  - the same name with the same Entity Type → error; the same name with a different type → imported
  - an unknown SISO code is kept
  - quoted commas and quotes inside values
- **CSV export:** export → import gives the same entities and values.

## Done

- [x] The importer is verified against the real SISO-REF-010 XML structure (fixture from the user's file).
- [x] No CSV or XML packages added; all tests pass.

### Grouped export rows (2026-12-21)

- An Excel export grouped by Kind › Domain › Category has a grey group row before each group ("Platform · Kind 1", "Land · Domain 1:1", "Tank · Category 1:1:*:1", "No SISO type in the list"). The import skips a row whose only filled cell reads like one (`SisoGroup.IsGroupRow`), so the file imports back.
