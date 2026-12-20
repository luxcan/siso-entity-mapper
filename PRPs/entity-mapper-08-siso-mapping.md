# PRP 08: SISO Mapping Sheet — Cross-System View, Overrides, Fallback Rules

> **Superseded (2026-12):** the sheet is now a read-only coverage view; overrides, fallback rules and collisions were removed. The plan below is kept for history; see "As Built (2026-12-18)" at the end for what is built.

> Depends on: [PRP 02](entity-mapper-02-domain-rules.md), [PRP 05](entity-mapper-05-app-shell.md). Read [PRP 00](entity-mapper-00-overview.md) for the UI rules and colours.

## Goal

One sheet that shows, for every SISO type the systems use, **what each system shows it as**: entity name and the system's own entity type. Here the user resolves collisions with overrides and maintains the wildcard fallback rules.

## Why

The federation works through SISO types. The integration engineer needs to see, row by row, whether every system can represent each type, exactly, through a fallback, or not at all, before an exercise.

## What

### Rows (two sections, each with a grey section header row)

1. **Mapped Entity Types (Used by At Least One System)**
   - one row per SISO code that at least one system maps directly (from `MappingResolver` in PRP 02)
   - sorted numerically by code
2. **Fallback Rules (Wildcards, Most Specific Wins)**
   - one row per rule, sorted by `sort_order`
   - the empty last row shows "Type A Wildcard Pattern (E.g. 1:2:*) To Add A Fallback Rule…"
   - patterns are validated with `SisoPattern.TryParse`: trailing wildcards only, and unique

### Columns

| Header | Editable | Notes |
|---|---|---|
| SISO Entity Type | **no** (grey + lock); rule rows: the pattern is editable | Monospace. Blue bold text for custom entries. |
| SISO Name | no (grey + lock) | Rule rows: an editable description |
| System X Entity Name (one per system, in tab order) | yes | Editing sets an **override** (type rows) or the rule's target (rule rows). A ComboBox lists that system's entities. Clearing it removes the override or target. |
| System X Entity Type (one per system) | no (grey + lock) | That entity's own number, from the system sheet |

### Cell display (from `MappingResolver`)

| Kind | Entity Name cell | Entity Type cell | Style |
|---|---|---|---|
| Override | `Fighter_Gen4_A  (Chosen Of 2)` or just the name | its number | italic + left accent bar `#0F6CBD` |
| Direct | name (or `name  (Collision: n Candidates)`) | its number | normal; amber when n > 1 |
| Fallback | `Generic_Land  (rule 1:1:*)` | the fallback entity's number | amber `#FFF4CE` / `#8A4B00` |
| Not Mapped | `Not Mapped` | empty | red `#FDE7E9` / `#A4262C` in both cells |

### Toolbar

```
[Reset Cell To Default]   Source: [All (n)] [Imported (n)] [Custom (n)]   | [Validate]   info text
```

- **Reset Cell To Default:** removes the override on the selected cell. Disabled when there is none.
- **Source filter:** filters section 1 rows by whether the SISO code is imported or custom. **Fallback rule rows always show.** Counts are for the whole section.
- **Info text:** "Rows: SISO Types Used by At Least One System · Columns: What Each System Shows Them As".

### Status bar

- Recomputed for the **visible** rows: "<N> Mapped SISO Types · <F> Fallback Cells · <M> Not Mapped · <O> Overridden". Count Entity Name cells only.
- No legend in the status bar (PRP 05).

### Removing rules

- Delete key or row-header context menu on a rule row. Confirm when the rule currently resolves cells: "This Rule Is Used by <n> Cells".

## All Needed Context

```yaml
- file: PRPs/reference/Sheet.dc.html
  why: the "SISO Mapping" tab: two-column-per-system layout, section rows, styles, Source filter, status counts
- file: PRPs/entity-mapper-02-domain-rules.md
  why: MappingResolver (order: override > direct > most-specific fallback > not mapped), display text, summary
```

### Gotchas

- **Column count grows with N systems** (2 per system). Generate the columns from the systems; allow horizontal scrolling; freeze the first two columns.
- **Recompute the resolver once per committed change,** not per cell render. Cache the results per row.
- **An override must name an entity of that system.** The ComboBox lists only that system's entities, fallback targets included.
- **Overrides stay after their collision disappears.** They then show without "(Chosen Of n)".
- **Rule rows:** each system cell holds the rule's target entity, and the Entity Type cell shows that entity's number.
- **Renaming an entity** on a system sheet must update this sheet. Rules and overrides reference entities by id (PRP 03).

## Implementation Blueprint

```yaml
Task 1 – SisoMappingSheetViewModel: rows (type rows + rule rows), generated per-system column pairs, Source filter, summary.
Task 2 – SisoMappingSheetView: section rows, styles per MappingKind, frozen first columns, ComboBox editors.
Task 3 – Override set/clear (Reset Cell To Default), rule add/edit/remove with validation and confirmation.
Task 4 – Live refresh on workbook-changed messages.
```

## Validation

Run the shared gates from PRP 00. View-model tests, using the prototype's sample data:
- the four display kinds
- "(Chosen Of 2)" after choosing between colliding entities
- Reset removes the override
- the Source filter with fallback rules always visible
- summary counts for All, Imported and Custom
- an invalid pattern `1:*:3` rejected; a duplicate pattern rejected
- deleting a used rule asks for confirmation

Manual walkthrough (state the result of each step):
1. Two systems both map `1:2:222:1:3:0:0` → one row, each system's name and own number shown.
2. Give System B a second entity with the same code → amber "(Collision: 2 Candidates)" → pick one in the ComboBox → italic "(Chosen Of 2)" → Reset → back to the collision.
3. Add rule `1:1:*` → System B: Generic_Land → land types System B doesn't map show amber "Generic_Land (rule 1:1:*)" with Generic_Land's number.
4. Source → Custom → only custom SISO rows plus the rules; the status counts change.
5. Rename Generic_Land on System B's sheet → this sheet shows the new name.

## Done

- [ ] Each system shows Entity Name + Entity Type. Resolution order matches PRP 02. Overrides and rules persist.
- [ ] Styles distinguish Override, Fallback and Not Mapped by text as well as colour.

## As Built (2026-12-10)

- `SisoMappingSheetViewModel`, `MappingRowViewModel` (section / type / rule / add-rule), `MappingCellViewModel` (drop-down choices: "(Default)" or "(None)", then the system's entities). Overrides and rule targets update the cells in place; adding or removing a rule rebuilds the rows.
- Decision on unknown codes: a code that systems use but that is not in the SISO Entity List keeps its row (SISO Name "Not in SISO Entity List" in red) and counts as a Mapped SISO Type; the Source filter shows it under All only.
- Collisions are amber (background and text), overrides italic with the blue bar, fallbacks amber, Not Mapped red; the text says the kind too.

### Walkthrough (2026-12-10, on screen)

1. System A and System B both map `1:2:222:1:3:0:0` → one row with each system's name and own number.
2. System B's two candidates → "Fighter_Gen4_A (Collision: 2 Candidates)" → drop-down → Fighter_Gen4_A_Late → italic "(Chosen Of 2)" with the bar → Reset Cell To Default → back to the collision. **Found and fixed:** clicking any toolbar button cleared the grid's current cell, so Reset did nothing (the toolbar is now its own focus scope).
3. Rule `1:1:*` typed in the hint row → System B target chosen → System B's unmapped land rows show amber "Generic_Land (rule 1:1:*)" with that entity's number.
4. Source → Custom → the custom row plus the rule rows; status "1 Mapped SISO Types · 0 Fallback Cells · 1 Not Mapped · 0 Overridden".
5. Entity renamed on System B → the Mapping sheet shows the new name. After a restart the rule, its target and the rename were all still there.

## As Built (2026-12-18, version 0.2.2)

The sections, overrides, fallback rules and their paste support described above were **removed**: each entity maps to one SISO type or none, and several may share one. Old workbooks still open; their rules and overrides are dropped on the next save. The sheet is now a **read-only coverage view** (`SisoMappingSheetViewModel`, `MappingRowViewModel`, `MappedEntityViewModel`, built from `MappingCoverage` in Core):

- **Rows:** one per SISO type that at least one entity maps to, by code. A code that is not in the SISO Entity List keeps its row, with "Not in SISO Entity List" as its SISO Name. Rows are numbered from 1.
- **Columns:** SISO Entity Type, SISO Name, Source, SISO Status, Coverage ("N of M" systems; amber when some system has none), then one column per system in tab order. Each system cell lists every entity of that system that maps to the type, with its own Entity Type; `—` when none.
- **Mappings are made on the system sheets.** Clicking an entity, or Enter on a system cell (its first entity), opens that entity's row on its system sheet. Paste is refused here.
- **Filters panel:** Source, SISO Status, Coverage (All / In Every System / Missing in Some), then by code.
- **Status bar:** "N SISO Types In Use · N In Every System · N Missing in Some". Empty workbook: "Nothing Is Mapped Yet", with where mappings come from.
- The Details pane follows the selected row's type.
