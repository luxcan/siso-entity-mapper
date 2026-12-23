# PRP 06: System Sheet — Entities, Custom Columns, SISO Tag Filter, Autocomplete

> Depends on: [PRP 02](entity mapper 02 domain rules.md), [PRP 04](entity mapper 04 importers.md), [PRP 05](entity mapper 05 app shell.md). Read [PRP 00](entity mapper 00 overview.md) for the UI rules and colours.

## Goal

The per system sheet: one row per native entity. It holds the system's own entity type, the user's custom columns and the SISO Entity Type, typed with ranked autocomplete. SISO Name and Check are read only and update live.

## Why

This is where most mapping work happens. The user must be able to tag entities quickly and see at once what is untagged, colliding or not in the SISO list.

## What

### Columns

| Col | Header | Editable | Content |
|   |   |   |   |
| A | Entity Name | yes | Unique within the system together with Entity Type: the same name is allowed with a different type (two blank types count as the same) |
| B | Entity Type | yes | The system's own 7 part number, monospace (e.g. `20:110:007:003:000:000:000`) |
| C… | custom columns | yes | Header tinted `#E8F1FB` and labelled `Name (Unit)` when a unit is set. Number columns are right aligned. |
| next | SISO Entity Type | yes | Monospace, with the autocomplete editor |
| next | SISO Name | **no** (grey + lock) | From the SISO Entity List; blue bold text for custom entries |
| next | Check | **no** (grey + lock) | `EntityCheck` text (PRP 02), with status colours |

  Column names in the headers (no column letters) and row numbers on the left (header = row 1).
  Header tooltips say "(Editable)" or "(Calculated, Read Only)".
  **Fallback Target:** set from the row header context menu (`Mark As Fallback Target` / `Unmark`). Such rows show `Fallback Target` in Check and need no SISO type.

### Adding and removing rows

  **Add:** the empty last row shows the italic hint "Type An Entity Name To Add A Row…" (`CanUserAddRows`). Committing a name creates the entity.
  **Remove:** press Delete with whole rows selected, or use the row header context menu `Delete Row`. Ask for confirmation when the entity is referenced by an override or a fallback rule, and say which.
  There are no Insert/Delete Row buttons.

### Toolbar

```
SISO Tag: [All (n)] [Tagged (n)] [Not Tagged (n)]   [Columns…]  [Import CSV]  [Export CSV]  [Export CSV Template]   | [Validate]   info text
```

  **SISO Tag filter:** uses the TagState from PRP 02. Counts are always for the whole system.
    Fallback targets never count as Not Tagged.
    A row being edited **stays visible** until the selection leaves it, even if it no longer matches (Excel behaviour).
  **Info text:** "<System> · Own Entity Type → SISO Entity Type (Type To Get Suggestions)".
  **Import CSV:** uses PRP 04. On errors, show them all in a dialog (line + reason) and import nothing. On success, show "Imported N Entities".
  **Export CSV:** the PRP 04 export of this sheet, via a Save dialog (default name `<System>.csv`, UTF 8 with BOM).
  **Export CSV Template:** the header row only, with the current custom columns, via a Save dialog. Tell the user to format the code columns as Text in Excel.

### Custom Columns panel (opened by `Columns…`, docked on the right)

  Lists every custom column. Each one has:
    `Column Name` (text)
    `Unit (Optional)`, a free text label such as `dBsm` or `W/sr`, shown in the header as "RCS (dBsm)". It is only a label; there is no unit conversion.
    `Type`: **Text** or **Number** only. Number values are validated on commit; an invalid number is rejected with a message.
    `Remove Column`
  **`Remove Column` is a red danger button** (background `#C42B1C`, white text, `#A4262C` on hover). It **always asks for confirmation** first:
    Title: `Remove Column "<Name>"?`
    Body: `This deletes the column and its <n> values from this system. This can't be undone.`
    Buttons: **`Remove Column`** (red) and **`Cancel`** (default; Esc cancels).
  `Add Column` (accent button) adds "New Column N" of type Text, then focuses its name.
  Custom columns **belong to one system** (decided 2026-12-23): adding, changing or removing one leaves the other systems alone. A file from when they were shared gives each column to the systems with values in it; one with no values goes to the first system.
  **Column order:** every column, fixed or custom, moves by dragging its header (a `Remarks` column can go behind Check). The order is saved per system in the workbook. Copy, paste, the name box and the export follow it. A new custom column goes after the last custom one, else before SISO Entity Type.
  **Changing Type from Text to Number** when existing values are not numeric: show how many values are invalid and ask for confirmation. Keep the values as text and flag them; never delete silently.

### SISO Entity Type editor (autocomplete)

  A TextBox in the cell, with a Popup anchored under it, about 480 px wide.
  **Header line:** "From SISO Entity List (Imported + Custom) · <N Matches | Showing 7 Of N · Keep Typing To Narrow>".
  **Rows**, from `SisoSuggestionService` (PRP 02):
    code (monospace), SISO name
    a fixed width tag slot: `Custom` (blue) and the usage tag, either `Used Here` (amber) or `Used by A, C` (grey)
    the first row is highlighted
  **Keys:** Up/Down move the highlight; Enter or Tab commits the highlighted row; Esc closes the popup but keeps the typed text; clicking a row commits it.
  **Typed text is the cell value.** An unknown code commits as typed and shows `Not in SISO Entity List`.
  **No match:** show "Not In The SISO Entity List", plus the option `Add "<typed>" As Custom Entity…` when `CanAddAsCustom` is true. It creates a custom entry named "New Custom Entity" and fills the cell. The user renames it on the SISO Entity List sheet.
  The formula bar shows the selected cell (e.g. `Row 7 · SISO Entity Type`) and its value; while editing, it shows the typed text.

### Status bar

  "<x> Of <n> Entities Shown · <k> Custom Columns"
  No legend in the status bar (PRP 05); header tooltips say which columns are editable.

## All Needed Context

```yaml
  file: PRPs/reference/Sheet.dc.html
  why: exact look and behaviour: the toolbar, SISO Tag filter, autocomplete popup, custom columns panel, read only styling
  file: PRPs/entity mapper 02 domain rules.md
  why: EntityCheck, TagState, SisoSuggestionService, UsageIndex
  url: https://learn.microsoft.com/dotnet/desktop/wpf/controls/datagrid
  why: CanUserAddRows/NewItemPlaceholder, DataGridTemplateColumn, frozen headers, virtualization
  url: https://learn.microsoft.com/dotnet/desktop/wpf/controls/popup overview
  why: an autocomplete Popup that does not steal focus
```

### Gotchas

  **The new row hint** must be a template on the `NewItemPlaceholder` row, not a real data row.
  **Custom columns are generated** from the definitions (`DataGridTextColumn` per definition, bound through an indexer to `CustomValues[columnId]`). Regenerate them only when the definitions change, not on every edit.
  **Filtering:** use `CollectionView.Filter`; re apply it when the selection changes, not on every keystroke.
  **The popup** must not steal focus from the TextBox, and must close when the grid scrolls or the window deactivates.
  **Rebuild `UsageIndex` once per committed edit**, then refresh the Check, SISO Name and tag counts.
  **Persist each committed edit** through PRP 03 in one transaction.
  **Number columns:** parse with `CultureInfo.InvariantCulture` for storage; display with the current culture.

## Implementation Blueprint

```yaml
Task 1 – SystemSheetViewModel + EntityRowViewModel (wraps NativeEntity; exposes CheckText/CheckKind/SisoName/IsCustom).
Task 2 – SystemSheetView: DataGrid, column headers, row headers, fixed and generated columns, read only styles, context menus.
Task 3 – SISO Tag filter (counts, keep editing row visible rule).
Task 4 – SisoTypeEditor (TextBox + Popup + keyboard) + "Add As Custom Entity".
Task 5 – CustomColumnsPanel (Text/Number only, red Remove Column with confirmation, type change confirmation).
Task 6 – Import CSV / Export CSV / Export CSV Template wiring + status bar + formula bar publishing.
```

## Validation

Run the shared gates from PRP 00. View model tests (no UI) for:
  the tag counts and filter (including the edited row staying visible)
  live Check updates after edits
  "Add As Custom Entity" creating an entry and committing it
  removing a column only after confirmation, and its values being deleted in every system
  a Text→Number change with invalid values being flagged, not deleted

Manual walkthrough (state the result of each step):
1. Add three entities to System B. Leave one without a SISO type → "Not Tagged (1)".
2. Type `1:2:222:` → used codes first, with `Used Here` / `Used by …` tags → Enter → SISO Name fills, Check `OK`, Not Tagged (0).
3. Give a second entity the same code → `Collision (Row 2)`.
4. Type `1:2:222:1:3:0:200` → `Add "…" As Custom Entity…` → `OK (Custom Entity)` in blue.
5. Columns… → add "ABC" (Text), "RCS" (Number, unit dBsm) → the headers show "ABC" and "RCS (dBsm)". Type "abc" into RCS → rejected.
6. Remove Column on ABC → the red button opens the confirmation with the value count → Cancel keeps it; confirm removes it from every system.
7. Filter Not Tagged, tag the row being edited → it stays visible until the selection moves.

## Done

  [ ] Read only columns cannot be edited and show grey + lock. Labels are Title Case.
  [ ] Remove Column is red and always confirms. Column types are Text and Number only.

## As Built (2026 12 10)

  `SystemSheetViewModel` + `EntityRowViewModel` (setters go through `Workbook`; a rejected value shows why and the cell reverts), `SisoAutocompleteViewModel`, `CustomColumnViewModel`. Views: `SystemSheetView` (columns generated from the custom columns), `SisoTypeColumn` + `SisoTypeEditor` (TextBox + Popup).
  Each committed cell is saved at once: the grid glue commits the row right after every cell, because the WPF grid otherwise holds cell values until the row ends (Excel commits per cell).
  **Paste (Ctrl+V), like Excel, on all three sheets** (added 2026 12 10):
    Cells copied from Excel (tab separated text, quoted values allowed) go in from the top left selected cell, down the rows shown (filters respected), across the columns. One value with several cells selected fills them all.
    Read only cells are skipped. Values the workbook rejects are listed by cell ("Row 2 · RCS (dBsm): RCS Needs A Number."). Everything valid is applied and saved once. A clean paste shows no message.
    System sheets: rows below the last entity become new entities, when the paste starts in the Entity Name column and each new row has a name.
    SISO Entity List: custom names and unused custom codes only. SISO Mapping: an entity name sets the override or rule target; blank, "Not Mapped", "(Default)" or "(None)" clears it; text copied from the sheet (with "(Chosen Of 2)" and the like) pastes back without creating overrides.
  Delete on whole rows deletes them (always a red confirmation, naming overrides and fallback rules that point at them); Delete on cells empties the editable ones (Entity Name is required and stays).
  Text → Number keeps values that are not numbers; they show red and appear in Problems as "Not a Number".
  Toolbar and Custom Columns panel are their own focus scopes, so clicking a command keeps the sheet's selected cell.

### Walkthrough (2026 12 10, on screen)

1. Three entities added through the hint row (Tab and Enter both commit per cell) → "Not Tagged (3)". **Found and fixed:** no add row (WPF needs a public parameterless row constructor), names only applied at row end, paste ignored, the hint stayed on committed rows.
2. `1:2:222:` → "Showing 7 Of 438", code used by System A first, formula bar shows the typed text → Enter → SISO Name filled, `OK`. **Found and fixed:** typing into a selected SISO cell did not start the editor (the column now derives from the text column).
3. Same code on row 3 → "Used Here" in amber, then `Collision (Row 2)`.
4. `1:2:222:1:3:0:200` → "0 Matches", "Not In The SISO Entity List", `Add "…" As Custom Entity…` → "New Custom Entity", `OK (Custom Entity)` in blue.
5. Columns… → two columns renamed "ABC" (Text) and "RCS" (Number, dBsm) → headers "ABC" and "RCS (dBsm)", tinted; "abc" in RCS → "RCS Needs A Number."; "5" accepted, right aligned. Add Column now puts the cursor in the new name.
6. Remove Column on ABC → red confirmation "(1 Values)", Cancel default → Esc kept it; confirming removed it.
7. Not Tagged filter, tagging the selected row → it stays ("Not Tagged (0)") until the selection moves to another row or the add row. **Found and fixed:** moving to the add row did not hide it; a toolbar click cleared the selected cell.

## As Built (2026 12 18, version 0.2.2)

  **Removed:** fallback targets (`Mark As Fallback Target`) and collision checks. Several entities may share a SISO type; the walkthrough's step 3 (`Collision (Row 2)`) no longer applies. Deleting rows asks with a red confirmation ("This Deletes …"), with no override or rule to name.
  **Columns:** Entity Name, Entity Type, custom columns, SISO Entity Type, SISO Name (the type's own name; the whole name on hover and in the search), SISO Status, Check. Rows are numbered from 1.
  **Toolbar:** search box, Filters (SISO Tag, SISO Status, then by code), `Columns…`, and one `Import / Export ▾` button whose menu has Import, Export, Export Template and Export Mapping. The three CSV buttons are gone.
  **Import:** CSV or Excel (.xlsx), rules in PRP 04. Success says "Imported N entities." ("Imported 1 entity.") and names each column that was skipped, once.
  **Export dialog:** CSV or Excel; all rows or only those the filters show; columns ticked in groups, kept in the sheet's order, with quick picks For re import, Everything and Clear (Entity Name is always in); a preview; a note saying whether the file can be imported back; "Remember these columns" (an app setting, by column name).
  **Export Mapping dialog:** one system's mapping file (Entity Name, Entity Type, SISO Entity Type; SISO Name optional; unmapped entities optional), CSV or Excel. Export is off while a SISO type is not in the SISO Entity List.
  **Autocomplete rows:** code, then the own name, then a grey line with the country and the levels above it, e.g. "Australia (AUS) · Fighter/Air Defense"; country 0 reads "No country". Until the Country names are read (in the background at start up) the line shows the parent path alone. Hover shows the country and the whole name. Matching and ranking are unchanged.
  **Open edits:** a cell still being edited is applied before a search, before an import, and when the search box takes the focus (as clicking another cell would); a value the cell refuses keeps the cursor there with its reason, and the import does not start (`RequestEndEdit` returns false).

## As Built (2026 12 21): grouped by Kind › Domain › Category

  **On by default**, with a **Group** toggle in the toolbar (off: sheet order, as before). Rows sit under full width grey dividers for the Kind, Domain and Category of the SISO type they are mapped to: Kind darkest and bold (#C4C4C4), Domain mid and semibold (#D6D6D6), Category lightest (#E6E6E6); dark theme the same ladder lighter than its rows. No indent: the shade says the level.
  Each divider shows its name and code (`Platform · Kind 1`, `Land · Domain 1:1`, `Tank · Category 1:1:*:1`) and how many entities it holds; names come from SISO REF 010 (codes alone until they are read). **Category is grouped by its number across countries** and named after the lowest country's entry.
  **Click a divider to collapse or expand its group.** Collapsed groups are kept by name while the sheet is open, through regrouping and scrolling.
  Within a Category, rows are sorted by **entity name A–Z**. Entities with no SISO type, or one the list does not have, are last under `No SISO type in the list`.
  A row whose SISO Entity Type or name changes moves to its new group when its edit ends; the cursor stays on it. Dividers are not rows: row numbers, copy, paste, search and filters work on the entities.
  **Export:** `Group by Kind › Domain › Category` in the Export dialog (on when the sheet is grouped): a merged grey row per group, in Excel's outline (− / + boxes, 1 2 3 4 buttons; summary rows above). The file imports back (group rows are skipped).
  **Exports are Excel only** (decided 2026 12 21): Export, Export Template and Export Mapping write .xlsx; the CSV choice is gone. Import still reads CSV and Excel.

## As Built (2026 12 21): calm greys, grouping on every tab, remembered groups

  **Calm greys** (light theme): grey only means chrome. Cells are white, read only ones too (lock in the header, grey text); chrome #F5F5F5; one line colour #E3E3E3; control borders #C4C4C4; text #1B1B1B and #5C5C5C. Dark theme the same roles.
  **Grey group dividers** on all grouped tabs (option A on the design canvas, 2026 12 22): Kind #2B2B2B and Domain #6E6E6E, both with white text, Category #D4D4D4 (dark theme #6E6E6E / #4F4F4F / #3A3A3A). Excel export group rows use the same three colours, all bold.
  **SISO Mapping and SISO Entity List are grouped too**, by the type's own Kind › Domain › Category, with a Group toggle; their dividers count types. Every tab opens with every group open, the SISO Entity List (27,301 rows) too: it shows in about 2 s, because the grid builds only the rows on screen.
  **Each tab remembers which groups are open**, per system sheet, SISO Mapping and SISO Entity List, saved in the workbook (settings group_state:system:<id>, group_state:mapping and group_state:siso_list; each holds the groups turned from the default, by the code part of the divider ("Kind 1", "Category 1:2:*:50"), so renaming an entry or field keeps the state). Going to a row (a link, a problem, a new custom entry) opens its groups; while searching every group shows open, and the saved state comes back when the search is cleared.
  **Divider rule (speed):** a group's rows are shown from the start and hidden only when the group is closed. Rows that start hidden and are shown a moment later make the grid lay the whole group out at once (about 30 s for the list); a test guards it. The divider's name and count stay at the window's left edge when the sheet scrolls right.
  **Import into a grouped sheet** fills the rows ungrouped and groups them once (one by one, each row was placed past the rows before it: 4.6 s for 8,000 rows). Only a grouped export's merged grey rows are skipped on import; a lone name such as "Kind 1" in a CSV is an entity.
  **Paste of Entity Name with Entity Type** onto an existing row checks the pair together, so a shared name with its own type goes in. Delete on many cells clears every cell it can, saves them, and lists any it could not clear.
