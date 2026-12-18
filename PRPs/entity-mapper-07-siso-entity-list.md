# PRP 07: SISO Entity List Sheet — Imported And Custom Entries

> Depends on: [PRP 02](entity-mapper-02-domain-rules.md), [PRP 04](entity-mapper-04-importers.md), [PRP 05](entity-mapper-05-app-shell.md). Read [PRP 00](entity-mapper-00-overview.md) for the UI rules and colours.

## Goal

The sheet that holds **every SISO-REF-010 entity type** (imported) plus the user's **custom** entries, makes clear which is which and which are actually used, and runs the import.

## Why

- By default the user wants all SISO entities available. The real mapping is a subset of them.
- Users add custom entries for things SISO lacks, so they must always be able to tell imported from custom.
- This list feeds the autocomplete on every system sheet.

## What

### Content and order

- All entries, imported and custom, **sorted numerically** by the 7 fields, so a custom variant sits right under the SISO entry it extends.
- Expect 10k+ rows; the grid must be virtualized.

### Columns

| Header | Editable | Notes |
|---|---|---|
| SISO Entity Type | custom rows only, and only while **no system uses it** | Monospace. Locked (grey) once used; the name stays editable. |
| SISO Name | custom rows only | Imported: grey. Custom: bold blue `#0F4C81`. |
| Source | no | `Imported` or `Custom` (blue) |
| Kind, Domain, Country, Category, Subcategory, Specific, Extra | no | Split from the code |
| Used By Systems | no | e.g. "System A, System C", or "Not Used" (grey). Direct mappings only (`UsageIndex`). |
| Check | no | Custom rows only: `CustomEntryCheck` text (PRP 02). Empty for imported rows. |

- Imported rows are fully read-only: grey cells, and the headers carry the lock. The SISO Entity Type and SISO Name headers' tooltip reads "(Editable On Unused Custom Rows Only)".

### Adding and removing custom entries

- **Add:** the empty last row shows "Type A New SISO Entity Type To Add A Custom Entity…". Entering a code creates a custom entry named "New Custom Entity", and the focus moves to its name. Entries can also arrive from the system sheet's autocomplete (PRP 06).
  - The hint row is shown only when the filters allow custom rows: Source is not `Imported` and Usage is not `Used`.
- **Remove** (custom only): press Delete or use the row-header context menu.
  - If systems use the entry, list them and ask for confirmation. Their cells will then show `Not In SISO Entity List`.
  - Imported rows cannot be deleted.

### Toolbar

```
[Import From SISO-REF-010 XML]   Source: [All (n)] [Imported (n)] [Custom (n)]   Usage: [All (n)] [Used (n)] [Not Used (n)]   | [Validate]   info text
```

- The two filter groups **combine**. Counts are always for the whole list.
- **Info text:** "All Of <SISO version> Plus Your Custom Entities · Custom Codes Use Extra 200–255". The range comes from the workbook setting.
- **Import From SISO-REF-010 XML:**
  1. Open dialog → `SisoRef010XmlImporter` (PRP 04), with a busy indicator.
  2. A **summary dialog** before applying: the version, counts of added, removed and unchanged entries, and a warning when removed codes are still used by systems ("<n> Codes No Longer In SISO Are Still Used: …").
  3. `Apply` → `Workbook.ReplaceImported`, persisted in one transaction (PRP 03). `Cancel` changes nothing.
  - Custom entries are always kept.
  - Importer warnings appear in the summary.

### Status bar

- "<N> Imported · <M> Custom · <K> Used By A System"
- No legend in the status bar (PRP 05).
- Row hint: "Right-Click A Row Number Or Press Delete To Remove A Custom Entity"

## All Needed Context

```yaml
- file: PRPs/reference/Sheet.dc.html
  why: look and behaviour of this sheet (the "SISO Entity List" tab): filters, Source column, custom styling, lock rules
- file: PRPs/entity-mapper-02-domain-rules.md
  why: CustomEntryCheck, UsageIndex, lock rule
- file: PRPs/entity-mapper-04-importers.md
  why: importer result and the summary counts
```

### Gotchas

- **Performance with 10k+ rows:**
  - row virtualization with `VirtualizationMode=Recycling`
  - sort once when the list changes, not per render
  - re-apply the filter only when a filter button changes or the list changes
- **"Used" must refresh** whenever a system sheet commits an edit. Subscribe to the workbook-changed message, and rebuild `UsageIndex` once.
- **Lock rule:** a custom code locks as soon as any system uses it. When the last usage goes away, it unlocks.
- **Re-import edge cases:**
  - A removed SISO code that is still used must not crash anything. The affected entities simply show `Not In SISO Entity List`.
  - A custom code that the new release now contains shows `Conflicts With SISO`.
- **Sample data:** do not show sample data in the real app. A new workbook has an empty list until the first import, with an empty-state message: "No SISO Entities Yet. Import SISO-REF-010 XML To Begin."

## Implementation Blueprint

```yaml
Task 1 – SisoListSheetViewModel (+ row VM with Source, IsLocked, UsedBy, CheckText).
Task 2 – SisoListSheetView: virtualized grid, per-row editability, styles, empty state.
Task 3 – Source + Usage filters with counts; add-row hint rule.
Task 4 – Import flow with summary dialog; remove custom entry with usage warning.
```

## Validation

Run the shared gates from PRP 00. View-model tests for:
- the filter combinations and counts
- the lock and unlock rule
- the add-row hint visibility
- the import summary counts (added, removed, unchanged, removed-but-used)
- deleting a used custom entry asking for confirmation

Manual walkthrough (state the result of each step):
1. A new workbook shows the empty state. Import the XML → the summary → Apply → "<N> Imported · 0 Custom".
2. Type `1:2:222:1:3:0:200` in the hint row → a custom entry, focus on its name → rename it "Fighter, Type 1 (Training Variant)".
3. Use it on System A → on the list, its code is now locked and Used By shows "System A".
4. Filter Custom + Not Used → only unused custom entries. Filter Imported + Used → only the SISO entries actually mapped.
5. Re-import the same file → the summary shows 0 added and 0 removed, and the custom entries are still there.
6. Scroll the full list and switch filters → no visible lag.

## Done

- [ ] Imported and custom are visible at a glance everywhere on this sheet. Custom entries survive a re-import.
- [ ] Used custom codes are locked. Filters combine correctly, with correct counts.

## As Built (2026-12-10)

- `SisoListSheetViewModel` + `SisoEntryRowViewModel`; rows and their view are rebuilt as a whole (never one by one) so 27k entries stay fast. Per-cell editability (`CanEdit`) is enforced by the view's BeginningEdit.
- `SisoReimportSummary` (Core) computes added / removed / unchanged, removed-but-used and custom codes now in SISO; the summary dialog also lists the importer's warnings.
- A new workbook imports the bundled list, so the empty state ("No SISO Entities Yet…") only shows for a workbook whose import failed.

### Walkthrough (2026-12-10, on screen, bundled v37 list)

1. The list opens at once: "27,301 Imported · 1 Custom · 4 Used By A System", info text with the SISO version.
2. Custom + Not Used → only the hint row → `1:2:222:3:1:0:200` → the entry appears at its sorted row (8369) with its name selected for editing → renamed "Bomber (Decoy)".
3. The custom code used by System B is locked (F2 does nothing on the code; the name edits).
4. Custom + Used → that one entry; Imported + Used → the three mapped SISO entries; row numbers keep their sheet positions.
5. Re-import of the same file → "Added: 0 · Removed: 0 · Unchanged: 27,301", "Custom Entities Are Always Kept.", 2 importer warnings → Apply → custom entries still there.
6. Filter switches over the full list were instant.

## As Built (2026-12-18, version 0.2.2)

- **Columns:** SISO Entity Type, SISO Name (the own name), Parent (grey: the levels above it, the whole name on hover), Source, Status (`Current`, `Deprecated`, or which of Kind, Domain or Country SISO deprecated), Kind … Extra, Used By Systems, Check. Rows are numbered from 1.
- **Adding a custom entry:** right-click a row → Add Custom Entity opens a new row just below it, its code cell ready to type, with the grey `:0` fill while the code can still be valid. The code is saved once it is valid and new; an invalid or already-listed code keeps the cursor and a card under the cell says why (an existing entry's row is highlighted). Esc, or leaving it empty, removes the row. The hint row and the Add Custom Entity dialog are gone (`CanUserAddRows` is off).
- **Changing a custom code:** type the whole code in its SISO Entity Type cell, with the same fill and card, while no system uses it.
- **Toolbar:** search box and Filters (Source, Usage, Status, then by code). `Import From SISO-REF-010 XML` moved to the File menu. Status bar: "N Imported · N Custom · N Used By Any System".
- **Search** finds codes by field prefix (`1.1.0.81` or `1:1:0:81`) and any part of the own name or the parent path, and highlights what it matched.
