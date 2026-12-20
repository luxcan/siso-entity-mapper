# PRP 03: Encrypted SQLite Storage and App Settings

> Depends on: [PRP 01](entity-mapper-01-foundation.md). Read [PRP 00](entity-mapper-00-overview.md) for conventions and the dependency policy.

## Goal

Persist a `Workbook` in a SQLite file, **encrypted with a password if the user chooses one**, and remember the last opened workbook.

- Every change is written immediately, inside a transaction.
- **The password is optional per workbook** (decided 2026-12-09). When a workbook has one, it is needed on every open and is never stored.

## Why

The user wants:
- a default database in the app's own folder
- the option to open databases from other folders
- the app to remember the last one opened
- encryption that asks for the password each time a database is opened

## What

### Behaviour (the UI for it is in PRP 05)

- **One workbook = one SQLite file.** Default name `SisoEntityMapper.db`, in `AppContext.BaseDirectory`; any name and folder is allowed.
- `WorkbookDatabase`:
  - `Create(path, password)`: fails if the file exists.
  - `Open(path, password)`: returns an open session, or a typed `WrongPasswordOrInvalidFile` result. Never a partial load.
  - `ChangePassword(session, current, @new)`
  - `AddPassword(new)`, `RemovePassword(current)` (no backup feature: decided 2026-12-09)
  - `Close(session)`
- `SqliteWorkbookRepository`: loads the full aggregate on open, and persists each domain change (cell edit, import, rule, override, column, system) in **one transaction** per user action.
- `AppSettingsStore` reads and writes `%LOCALAPPDATA%\SisoEntityMapper\settings.json`:
  - `LastWorkbookPath`
  - **never** the password or any key
- **Password rules:** minimum 8 characters. Never logged, cached or written. Keep it in memory only while opening the connection.

### Schema (version 1, stored in `PRAGMA user_version`)

```sql
CREATE TABLE setting (key TEXT PRIMARY KEY, value TEXT NOT NULL);
-- keys: 'siso_version', 'custom_extra_min' ('200'), 'created_utc'

CREATE TABLE siso_entry (
  code TEXT PRIMARY KEY,                       -- canonical 'k:d:c:cat:sub:spec:extra'
  kind INTEGER NOT NULL, domain INTEGER NOT NULL, country INTEGER NOT NULL,
  category INTEGER NOT NULL, subcategory INTEGER NOT NULL, specific INTEGER NOT NULL, extra INTEGER NOT NULL,
  name TEXT NOT NULL,
  source TEXT NOT NULL CHECK (source IN ('Imported','Custom'))
);
CREATE INDEX ix_siso_entry_sort ON siso_entry(kind, domain, country, category, subcategory, specific, extra);

CREATE TABLE system (id INTEGER PRIMARY KEY, name TEXT NOT NULL UNIQUE COLLATE NOCASE, sort_order INTEGER NOT NULL);

CREATE TABLE custom_column (
  id INTEGER PRIMARY KEY, name TEXT NOT NULL, unit TEXT NOT NULL DEFAULT '',
  type TEXT NOT NULL CHECK (type IN ('Text','Number')), sort_order INTEGER NOT NULL
);

CREATE TABLE entity (
  id INTEGER PRIMARY KEY,
  system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
  row_order INTEGER NOT NULL,
  name TEXT NOT NULL,
  entity_type TEXT NOT NULL DEFAULT '',          -- the system's own 7-part number
  siso_text TEXT NOT NULL DEFAULT '',            -- as typed; may be unknown or invalid; no FK on purpose
  is_fallback_target INTEGER NOT NULL DEFAULT 0,
  UNIQUE (system_id, name COLLATE NOCASE)
);
CREATE INDEX ix_entity_siso ON entity(siso_text);

CREATE TABLE entity_custom_value (
  entity_id INTEGER NOT NULL REFERENCES entity(id) ON DELETE CASCADE,
  column_id INTEGER NOT NULL REFERENCES custom_column(id) ON DELETE CASCADE,
  value TEXT NOT NULL,
  PRIMARY KEY (entity_id, column_id)
);

CREATE TABLE fallback_rule (id INTEGER PRIMARY KEY, pattern TEXT NOT NULL UNIQUE, sort_order INTEGER NOT NULL);
CREATE TABLE fallback_rule_target (
  rule_id INTEGER NOT NULL REFERENCES fallback_rule(id) ON DELETE CASCADE,
  system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
  entity_id INTEGER NOT NULL REFERENCES entity(id) ON DELETE CASCADE,
  PRIMARY KEY (rule_id, system_id)
);

CREATE TABLE mapping_override (
  siso_code TEXT NOT NULL,
  system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
  entity_id INTEGER NOT NULL REFERENCES entity(id) ON DELETE CASCADE,
  PRIMARY KEY (siso_code, system_id)
);
```

- Run `PRAGMA foreign_keys = ON` on every connection. Use WAL journal mode.
- Rules and overrides reference entities **by id**, so renaming an entity never breaks them.
- Re-importing SISO data (called from PRP 07) is **one transaction**: delete `source='Imported'`, insert the new rows, update `siso_version`. Custom rows and `entity.siso_text` stay untouched.
- **Migrations:** an ordered list of scripts keyed by `user_version`, run on open inside a transaction. Refuse to open a file with a newer `user_version` than the app supports ("Made By A Newer Version").

### As built (differences from the plan above)

- **Saving:** `WorkbookSession.SaveChanges()` rewrites the user's content (systems, entities, values, columns, rules, overrides, custom SISO entries, settings) in **one transaction per user action**: small and simple, no per-action save methods. `SaveSisoImport()` replaces the ~27k imported entries in one transaction, only after an import.
- **Schema v1 changes:** `siso_entry` has `is_deprecated` and the key `(code, source)` (a re-import may bring an imported code equal to a custom one; Check shows "Conflicts with SISO"); `fallback_rule` has `description`.
- **Loading:** `Workbook` has internal `Restore…` methods (Core `InternalsVisibleTo` Infrastructure) that keep stored ids and still enforce every rule. Bad data → `DamagedContent`, nothing loaded.
- **Keying:** the key is set with `PRAGMA key` as the very first statement, with the literal quoted in C#. Running `SELECT quote($p)` first (or any statement) reads the file unkeyed and every later open fails. The password is never in the connection string, so the connection does not keep it. Passwords may not contain NUL.
- **Re-key:** encrypted backup (SQLite backup API) → `journal_mode=DELETE` → `PRAGMA rekey` → reopen with the new password → on any failure restore the backup and reopen with the old one.
- **Optional password:** `Create(path, null)` makes a plain SQLite file. `Open(path)` without a password returns `PasswordRequired` for an encrypted file; the app then asks for it. `PRAGMA rekey` with a password encrypts a plain file, and with an empty one decrypts it; both go through the same safety copy and restore as a password change.
- **No backup feature:** the internal safety copy during a password change is the only copy the app makes.
- **Windows path limit:** the App and Infrastructure.Tests build for `win-x64` without the RID output folder, so `sqlite3mc.dll` sits flat in the output folder. Deep folders can still exceed 260 characters; keep the repository in a short path.

## All Needed Context

```yaml
- url: https://learn.microsoft.com/dotnet/standard/data/sqlite/
  why: Microsoft.Data.Sqlite connections, parameters, transactions
- url: https://learn.microsoft.com/dotnet/standard/data/sqlite/encryption
  why: using an encryption-capable bundle, the Password connection-string keyword, PRAGMA rekey
- url: https://github.com/utelle/SQLite3MultipleCiphers
  why: the chosen encryption library (MIT); cipher choice, PRAGMA key/rekey semantics
- url: https://www.nuget.org/packages/SQLite3MC.PCLRaw.bundle/
  why: the chosen bundle package (MIT)
- url: https://github.com/ericsink/SQLitePCL.raw/wiki/SQLite-encryption-options-for-use-with-SQLitePCLRaw
  why: why the SQLitePCLRaw-hosted encryption bundles are not used (deprecated from 3.0)
- url: https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/overview
  why: settings.json (built into the BCL)
```

### Packages

- `Microsoft.Data.Sqlite.Core`, plus `SQLite3MC.PCLRaw.bundle` (**decided**: free for commercial use, MIT).
- Use the AEGIS cipher (`aegis-256`, Argon2id `tcost=2`, `mcost=19456`, `pcost=1`), set explicitly on every connection rather than left to the library defaults. Do not change these settings later: the file does not record them, and different settings cannot open existing workbooks. (Versions up to 0.2.2 used the library default, ChaCha20-Poly1305; those protected workbooks are not supported.)
- Call `SQLitePCL.Batteries_V2.Init()` once at startup.
- **When adding the bundle:**
  - confirm the MIT licence in the package and that it supports .NET 10
  - record the choice, version and reason in `README.md`, and keep its licence text in `THIRD-PARTY-NOTICES.md`
- Do not reference the `Microsoft.Data.Sqlite` meta-package; it pulls in the non-encrypting bundle.

### Gotchas

- **The key must come first:** the Password keyword (or `PRAGMA key`) must be applied before any other statement.
- **A wrong key fails late:** it usually surfaces only on the first real query, as "file is not a database". Run a probe (`SELECT count(*) FROM sqlite_master`) right after opening, and map that error to `WrongPasswordOrInvalidFile`.
- **Connection pooling:** call `SqliteConnection.ClearAllPools()` when closing or switching workbooks, and after a password change, so the old key or a file lock does not linger.
- **Re-keying:**
  1. Back up the file.
  2. Run `PRAGMA rekey` on the open, keyed connection.
  3. Close, clear the pools, and reopen with the new key to verify.
  4. Only then report success. On failure, restore the backup.
- **Backups and WAL:** WAL creates `-wal` and `-shm` side files. `Backup` must use the SQLite backup API, or checkpoint first with `PRAGMA wal_checkpoint(TRUNCATE)`. The backup keeps the same password.
- **Read-only app folder:** the app folder may be read-only (Program Files). Creating the default database there must fail cleanly with a typed `FolderNotWritable` result. PRP 05 shows it.
- **Parameterised SQL only:** never concatenate values into SQL.
- **Settings file:** write it atomically (write a temp file, then replace), and tolerate a corrupt or missing file by falling back to defaults.

## Implementation Blueprint

```yaml
Task 1 – Package choice + Batteries init + README note.
Task 2 – WorkbookDatabase: Create/Open/probe/Close, schema v1, migrations runner, typed results.
Task 3 – SqliteWorkbookRepository: Load(aggregate) and per-action Save methods (one transaction each).
Task 4 – ChangePassword, AddPassword, RemovePassword.
Task 5 – AppSettingsStore.
```

## Validation

Run the shared gates from PRP 00. Required tests (temp folder per test, cleaned up afterwards):

- Create → write the sample workbook → close → open with the password → the loaded aggregate equals the original (systems, entities, custom values, SISO entries, rules, overrides, settings).
- Open with a wrong password → `WrongPasswordOrInvalidFile`; nothing loaded; the file is unchanged.
- The raw file bytes contain neither the plaintext header `SQLite format 3` nor a known entity name. This proves encryption.
- Change password → the old password fails, the new one works. A simulated failure mid-rekey restores the backup.
- No password → a plain SQLite file that opens without a password; a protected file opened without one → `PasswordRequired`; Add Password encrypts; Remove Password decrypts; a failure while adding a password leaves the plain file.
- Re-import transaction keeps custom entries and `siso_text` values; a failure mid-import rolls back completely.
- A file with a newer `user_version` → `MadeByNewerVersion`.
- Settings: the last path round-trips (a missing file is still returned, so the app can say "Last Workbook Not Found"); the settings file never contains the password.
- Create in a read-only folder → `FolderNotWritable`.

## Done

- [x] `SQLite3MC.PCLRaw.bundle` is referenced, its licence recorded, and all tests above pass.
- [x] No SQL string concatenation of values (PRAGMA key/rekey literals are quoted in one place); no password in logs, settings, exceptions or connection strings.
