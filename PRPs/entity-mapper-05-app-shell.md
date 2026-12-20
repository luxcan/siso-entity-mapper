# PRP 05: App Shell — Start Screen, Password Dialogs, Main Window Chrome

> Depends on: [PRP 01](entity-mapper-01-foundation.md), [PRP 03](entity-mapper-03-encrypted-storage.md). Read [PRP 00](entity-mapper-00-overview.md) for the UI rules and colours.

## Goal

The WPF shell that every sheet lives in:
- opening or creating an encrypted workbook with a password
- remembering the last workbook
- the spreadsheet chrome: toolbar host, formula bar, sheet host, bottom sheet tabs and status bar
- adding, renaming and deleting systems

## Why

Sheets (PRPs 06–08) plug into one consistent frame. The password flow must be right once, everywhere.

## What

### Start and opening

- **On start:**
  - If `LastWorkbookPath` exists, open it: straight away if it has no password, else via the **Password dialog**.
  - If that file is missing, say so ("Last Workbook Not Found: <path>") and show the **Start screen**.
  - If nothing is remembered, show the Start screen.
- **Start screen:** just two choices, `New Workbook` (pick a location, then set a password) and `Open Workbook` (pick a file, then enter its password). No recent list. See the App shell page of the design canvas.
- **New Workbook…:**
  1. A Save dialog, defaulting to the **app folder** with `SisoEntityMapper.db`.
  2. Then the **New Workbook dialog**: Protection `Protect with a Password` (default, recommended) or `No Password`. With a password: typed twice, must match, at least 8 characters, with the warning "A Lost Password Cannot Be Recovered. The Data Will Be Lost."
  3. The new workbook imports the bundled SISO-REF-010 XML (PRP 04), so it opens with the full SISO Entity List. A missing or unreadable bundled file does not stop the workbook being created: show a message naming the file and the reason.
  4. If the folder is not writable (typed `FolderNotWritable` from PRP 03), explain it ("This Folder Is Read-Only, E.g. Program Files. Choose Another Folder.") and reopen the Save dialog.
- **Open Workbook…:** an Open dialog for `*.db` (and all files), then the Password dialog only if the workbook has a password.
- **Password dialog:**
  - shows the file name and full path, with a `PasswordBox`
  - on a wrong password: "Wrong Password Or Not A SISO Entity Mapper Workbook", and the user can retry
  - `Open Another…` closes it and shows the Open dialog
  - Cancel returns to the Start screen
  - **a protected workbook asks for its password on every open**, including switching workbooks
- **After a successful open:** update `LastWorkbookPath` (PRP 03).
- **File menu:** `New Workbook… (Ctrl+N)`, `Open Workbook… (Ctrl+O)`, `Change Password…` and `Remove Password…` (protected workbook) or `Add Password…` (no password), `Close Workbook`, `Exit`. No Back Up.
  - There is **no Save**: edits persist immediately.
  - Change Password asks for the current password, then the new one twice.
  - Remove Password is a red confirmation that asks for the current password. Add Password asks for the new one twice.

### Main window chrome

- **Title:** `<file name> — SISO Entity Mapper`, with the full path in a tooltip on the title area.
- **Toolbar host:** each sheet supplies its own commands, and the shell hosts them. `Validate` (primary button) is always present, last. There is no `Filter` button.
- **Problems panel (`Validate`):**
  - `Validate` toggles a right-hand panel, `Problems (n)`, on every sheet. It shares the side-panel slot with `Columns…`: opening one closes the other. `Validate` shows as pressed while the panel is open.
  - **What it lists:** every non-OK Check in the whole workbook, in this order: system sheets in tab order (each entity whose Check is `No SISO Type`, `Not in SISO Entity List` or `Collision (Row n)`), then custom SISO entries whose Check is `Conflicts with SISO` or `Outside Custom Range`. `OK`, `OK (Custom Entity)` and `Fallback Target` are not problems. Not Mapped cells in SISO Mapping are expected and are not listed.
  - **Each item:** the sheet name, the cell by row and column name (e.g. `Row 7 · SISO Entity Type`; the cell that is wrong, usually the SISO Entity Type), the Check text, and the subject (the entity name, or the code and name of the custom entry).
  - **Severity:** `No SISO Type` and `Not in SISO Entity List` are errors (red left bar); collisions and custom-entry issues are warnings (amber left bar).
  - **Click (or Enter):** switches to that sheet, clears the sheet's filters if they would hide the row, selects the row and puts the focus on the cell.
  - **Live:** while open, the list recomputes after each edit (debounced 300 ms, off the UI thread for large workbooks). Empty list → `No Problems Found` (green).
  - The panel reuses the Core checks (`EntityCheck`, `CustomEntryCheck`) through a `WorkbookValidator` in Core that returns `Problem(SheetKind, SystemId?, RowIndex, ColumnKey, Text, Subject, Severity)`. No check logic in the UI.
- **Formula bar:** a name box (the selected cell, e.g. `Row 7 · SISO Entity Type`, empty when nothing is selected), then `fx`, then the read-only value of the selected cell. Sheets publish the selection through a shared interface.
- **Sheet host:** shows the active sheet view.
- **Bottom tabs:**
  - System tabs in `sort_order`, then a `+` button, then a spacer, then `SISO Mapping` and `SISO Entity List`.
  - The active tab is white and bold with an accent bar along its top edge.
  - `+` → prompt "New System Name" (unique, non-empty) → creates the system and its sheet.
  - Right-clicking a system tab → `Rename…`, `Delete…` (confirmation names the system and its entity count), `Move Left`, `Move Right`.
- **Status bar:** `Ready` and the sheet's status text only (e.g. "7 Of 9 Entities Shown · 3 Custom Columns"). No row hint and no colour legend.
- **Styles:** `Styles/Sheet.xaml` defines the cell, header, read-only, status, selection and tab styles using the PRP 00 colours, plus a lock icon (Path geometry) for read-only headers. All UI strings live in `Resources/Strings.resx`, cased as PRP 00 says.

### As built (2026-12-09)

- **Structure:** `MainViewModel` (shell), `SheetTabViewModel`, `SheetViewModel`, `ProblemItemViewModel`; every dialog behind `IDialogService` (`DialogService` in WPF), so view-model tests run with a fake. Passwords go from each dialog's `PasswordBox` straight into an attempt callback; no view-model property holds one.
- **Sheets are read-only placeholders** (`SheetTables`) until PRPs 06–08: real data, column headers, row numbers and the formula bar work; editing does not yet.
- **Title tooltip:** the native title bar cannot show a tooltip, so the full workbook path is on the right of the status bar instead.
- **Strings:** `Resources/Strings.resx` with a checked-in `Strings.Designer.cs` (Visual Studio regenerates it); the build-time generated class is invisible to the XAML compiler.
- **Build output:** one `artifacts/` folder (`UseArtifactsOutput`); the app builds for `win-x64` so only one native `sqlite3mc.dll` ships.

### As built (2026-12-18, version 0.2.2)

- **Menus:** File (New Workbook…, Open Workbook…, Import From SISO-REF-010 XML, the password commands, Close Workbook, Exit), View (Details F4; Theme › Light / Dark, remembered) and Help › About.
- **Help › About**, like PDF Tool's (`AboutDialog`, `AboutInfo`): icon, name, "Version 0.2.2 (commit) · Built <day>" read from the build (the App project stamps `BuildDate`), the one-line description and the SISO permission line. An Updates card opens or copies `github.com/luxcan/siso-entity-mapper/releases/latest`; footer links Report an Issue, View Source, Third-Party Notices. **The app never goes online:** links are handed to the browser. Third-Party Notices opens `NoticesDialog`, a read-only window with `THIRD-PARTY-NOTICES.md` and every licence text, all embedded in the exe (`ThirdPartyNotices`).
- **Toolbar:** per sheet, a search box (Ctrl+F), one Filters button (the sheet's filters, then by code) and the sheet's commands; on the right Validate and Details. While anything is filtered, a strip shows each filter as a chip with ×, plus Clear All.
- **Details pane (F4, or the Details button):** slides in from the right for the selected row's SISO entity type; F6 moves into it and back; open or closed is remembered. Below 1200 px window width only one of Details and Problems stays open. A row with a blank SISO Entity Type reads "This row isn't mapped to a SISO entity type yet. Type one in its SISO Entity Type cell."; an invalid one "This row has no valid SISO entity type."
- **Problems panel:** lists what `WorkbookValidator` returns (PRP 02): SISO types not in the list (errors), Number values that are not numbers and custom-entry issues (warnings). There is no collision or fallback entry any more.
- **Status bar:** `Ready` and the sheet's status on the left; the SISO-REF-010 version and the workbook file name (full path on hover) on the right.
- **An open cell edit is applied, not dropped,** before switching sheets, New/Open/Close Workbook, Import From SISO-REF-010 XML, Exit, closing the window, adding, renaming, deleting or moving a system, and going to a row from Problems or Details, as clicking another cell would (`MainViewModel.EndActiveEdit`). If the cell refuses its value, the action does not go ahead: the cell keeps the cursor and its reason, and nothing typed is lost.
- **Theme:** `ThemeResources` swaps `Themes/Light.xaml` and `Themes/Dark.xaml` and gives every window a dark title bar in the dark theme.

## All Needed Context

```yaml
- file: PRPs/entity-mapper-00-overview.md
  why: UI rules, colours, Title Case, no Insert/Delete buttons
- file: PRPs/reference/Sheet.dc.html
  why: look of the toolbar, formula bar, tabs and status bar
- url: https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/
  why: ObservableObject, RelayCommand, messaging between the shell and sheets
- url: https://learn.microsoft.com/dotnet/api/system.windows.controls.passwordbox
  why: PasswordBox does not support binding by design; read SecurePassword/Password in the dialog's code-behind and hand it straight to the open call
```

### Gotchas

- **Never bind `PasswordBox` to a string property.** Read the password in the dialog's code-behind, pass it to `WorkbookDatabase.Open`/`Create`, then clear the box. This is the one accepted piece of code-behind.
- **Opening a big workbook** (10k+ SISO rows) must not freeze the UI. Load on a background thread (`async`, with the `Async` suffix) and show a busy indicator.
- **Switching workbooks:** close the old session, clear the SQLite pools (PRP 03), then open the new one.
- **Deleting a system** cascades to its entities, rule targets and overrides. Say so in the confirmation.
- **The app folder may be read-only:** never write there silently or elsewhere without asking.

## Implementation Blueprint

```yaml
Task 1 – App startup (Batteries init, settings load) + StartView.
Task 2 – PasswordDialog, NewPasswordDialog, ChangePasswordDialog.
Task 3 – WorkbookViewModel (session, systems, active sheet, commands) + File menu + shortcuts.
Task 4 – MainWindow chrome: toolbar host, FormulaBar, sheet host, SheetTabs (+ context menu), status bar, Problems panel (WorkbookValidator in Core, with tests: sample workbook gives exactly the non-OK Checks of the prototype).
Task 5 – Styles/Sheet.xaml + Strings.resx (casing per PRP 00).
```

## Validation

Run the shared gates from PRP 00. Add view-model tests (no UI) for:
- the start flow decisions (remembered/missing/none)
- system add/rename/delete/move
- tab ordering
- formula bar values for a given selection

Manual walkthrough (state the result of each step):
1. First start with nothing remembered → Start screen → New Workbook → the Save dialog defaults to the app folder → password twice → a workbook with no systems opens with the `SISO Mapping` and `SISO Entity List` tabs, and the SISO Entity List holds the bundled SISO-REF-010 entries.
2. `+` → "System A", then "System B" → tabs appear in order. Rename B, move it left, delete it (the confirmation shows the entity count).
3. Close the app and start it again → the Password dialog for the last workbook. A wrong password shows the error; the right one opens it.
4. Open a workbook from another folder → restart → that one is remembered.
5. Change Password → reopen with the new one. Remove Password → reopens without a prompt. Add Password → asks again on the next open.
6. Try New Workbook in a read-only folder → explained, and asked to choose another folder.

## Done

- [x] No business logic in code-behind (apart from the PasswordBox hand-off and sheet-grid view glue). All strings in resources, cased as PRP 00 says.
- [x] The password is never stored, logged or bound to a string property.
- [x] Manual walkthrough on screen (2026-12-09). Results:
  1. Start screen as designed; New Workbook → Save dialog in the app folder with `SisoEntityMapper.db` → password twice → workbook opens with 27,301 SISO entries. **Found and fixed:** every dialog crashed on open (a style set `WindowStartupLocation`, which is not a dependency property); a XAML smoke test now loads every window.
  2. `+` adds systems in order; a duplicate name is refused in the dialog; Rename, Move Left and Delete (red, counts, Cancel default) work and persist.
  3. Restart → Enter Password for the last workbook; a wrong password shows the error and allows a retry; the right one opens it.
  4. A workbook without a password reopens with no prompt.
  5. Remove Password (file becomes plain SQLite), Add Password (encrypted again), Change Password (mismatch caught; old password then fails, new one works).
  6. Read-only folder: Windows' own Save dialog refuses Program Files first; the app's FolderNotWritable message stays as a fallback (unit-tested).
  7. Problems panel lists the right cells and jumps to them. **Found and fixed:** problem cards were centred (the button template ignored HorizontalContentAlignment).
  - Noted for later: menus open to the left on PCs with right-handed pen settings (a Windows setting); PRP 08 should decide whether unknown codes count as "Mapped SISO Types".
