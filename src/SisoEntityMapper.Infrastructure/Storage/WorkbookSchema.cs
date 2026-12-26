using Microsoft.Data.Sqlite;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>The workbook file schema. The version lives in PRAGMA user_version; migrations run in order on open.</summary>
internal static class WorkbookSchema
{
    /// <summary>Migration n turns a version n-1 file into version n. Never edit a released script; add a new one.</summary>
    private static readonly string[] s_migrations =
    [
        """
        CREATE TABLE setting (key TEXT PRIMARY KEY, value TEXT NOT NULL);

        CREATE TABLE siso_entry (
          code TEXT NOT NULL,
          kind INTEGER NOT NULL, domain INTEGER NOT NULL, country INTEGER NOT NULL,
          category INTEGER NOT NULL, subcategory INTEGER NOT NULL, specific INTEGER NOT NULL, extra INTEGER NOT NULL,
          name TEXT NOT NULL,
          source TEXT NOT NULL CHECK (source IN ('Imported','Custom')),
          is_deprecated INTEGER NOT NULL DEFAULT 0,
          PRIMARY KEY (code, source)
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
          entity_type TEXT NOT NULL DEFAULT '',
          siso_text TEXT NOT NULL DEFAULT '',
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

        CREATE TABLE fallback_rule (
          id INTEGER PRIMARY KEY, pattern TEXT NOT NULL UNIQUE, description TEXT NOT NULL DEFAULT '', sort_order INTEGER NOT NULL
        );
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
        """,

        // Version 2: an entity is unique by its name and its entity type, not its name alone, so a system may hold the
        // same name with different types. SQLite cannot change a table's UNIQUE rule, so the table is rebuilt. With
        // foreign keys on (they cannot be turned off inside the migration's transaction), dropping the old table deletes
        // its custom values by cascade: they are kept aside and put back.
        """
        CREATE TABLE entity_v2 (
          id INTEGER PRIMARY KEY,
          system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
          row_order INTEGER NOT NULL,
          name TEXT NOT NULL,
          entity_type TEXT NOT NULL DEFAULT '',
          siso_text TEXT NOT NULL DEFAULT '',
          is_fallback_target INTEGER NOT NULL DEFAULT 0,
          UNIQUE (system_id, name COLLATE NOCASE, entity_type)
        );
        INSERT INTO entity_v2 (id, system_id, row_order, name, entity_type, siso_text, is_fallback_target)
          SELECT id, system_id, row_order, name, entity_type, siso_text, is_fallback_target FROM entity;
        CREATE TEMP TABLE entity_custom_value_kept AS SELECT entity_id, column_id, value FROM entity_custom_value;
        DROP TABLE entity;
        ALTER TABLE entity_v2 RENAME TO entity;
        CREATE INDEX ix_entity_siso ON entity(siso_text);
        DELETE FROM entity_custom_value;
        INSERT INTO entity_custom_value (entity_id, column_id, value) SELECT entity_id, column_id, value FROM entity_custom_value_kept;
        DROP TABLE entity_custom_value_kept;
        """,

        // Version 3: a custom column belongs to one system, and each system keeps its own column order. A column every
        // system shared becomes one column for each system with a value in it, values kept; one with no values at all goes
        // to the first system, so no column is lost. The copies get new ids. As above, dropping the old table deletes the
        // values by cascade: they are kept aside and put back.
        """
        ALTER TABLE system ADD COLUMN column_order TEXT NOT NULL DEFAULT '';
        CREATE TEMP TABLE value_kept AS
          SELECT v.entity_id, v.column_id, e.system_id, v.value FROM entity_custom_value v JOIN entity e ON e.id = v.entity_id;
        CREATE TEMP TABLE column_use AS SELECT DISTINCT column_id, system_id FROM value_kept;
        INSERT INTO column_use (column_id, system_id)
          SELECT c.id, s.id FROM custom_column c, (SELECT id FROM system ORDER BY sort_order, id LIMIT 1) s
          WHERE c.id NOT IN (SELECT column_id FROM value_kept);
        CREATE TEMP TABLE column_copy AS
          SELECT u.column_id, u.system_id,
            (SELECT MAX(id) FROM custom_column) + ROW_NUMBER() OVER (ORDER BY c.sort_order, c.id, u.system_id) AS new_id
          FROM column_use u JOIN custom_column c ON c.id = u.column_id;
        CREATE TABLE custom_column_v3 (
          id INTEGER PRIMARY KEY,
          system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
          name TEXT NOT NULL, unit TEXT NOT NULL DEFAULT '',
          type TEXT NOT NULL CHECK (type IN ('Text','Number')), sort_order INTEGER NOT NULL
        );
        INSERT INTO custom_column_v3 (id, system_id, name, unit, type, sort_order)
          SELECT n.new_id, n.system_id, c.name, c.unit, c.type, c.sort_order FROM column_copy n JOIN custom_column c ON c.id = n.column_id;
        DROP TABLE custom_column;
        ALTER TABLE custom_column_v3 RENAME TO custom_column;
        DELETE FROM entity_custom_value;
        INSERT INTO entity_custom_value (entity_id, column_id, value)
          SELECT k.entity_id, n.new_id, k.value FROM value_kept k JOIN column_copy n ON n.column_id = k.column_id AND n.system_id = k.system_id;
        DROP TABLE column_copy;
        DROP TABLE column_use;
        DROP TABLE value_kept;
        """,

        // Version 4: each imported type keeps the SISO-REF-010 version that added it to the workbook. For those already
        // there, the version the file holds is the earliest one known.
        """
        ALTER TABLE siso_entry ADD COLUMN added_with TEXT NOT NULL DEFAULT '';
        UPDATE siso_entry SET added_with = COALESCE((SELECT value FROM setting WHERE key = 'siso_version'), '') WHERE source = 'Imported';
        """,

        // Version 5: likewise the version that deprecated each deprecated type.
        """
        ALTER TABLE siso_entry ADD COLUMN deprecated_with TEXT NOT NULL DEFAULT '';
        UPDATE siso_entry SET deprecated_with = COALESCE((SELECT value FROM setting WHERE key = 'siso_version'), '')
          WHERE source = 'Imported' AND is_deprecated;
        """,
    ];

    // Version 1 also made fallback_rule, fallback_rule_target, mapping_override and entity.is_fallback_target, from when
    // the app had fallback rules and SISO Mapping overrides. They stay so existing files open unchanged; nothing uses them.

    public static int CurrentVersion => s_migrations.Length;

    public static int ReadVersion(SqliteConnection connection) =>
        Convert.ToInt32(SqliteCommands.Scalar(connection, "PRAGMA user_version"), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Brings the file from <paramref name="fromVersion"/> to <see cref="CurrentVersion"/> in one transaction.</summary>
    public static void Migrate(SqliteConnection connection, int fromVersion)
    {
        if (fromVersion >= CurrentVersion)
        {
            return;
        }

        using SqliteTransaction transaction = connection.BeginTransaction();
        for (int version = fromVersion + 1; version <= CurrentVersion; version++)
        {
            SqliteCommands.Execute(connection, s_migrations[version - 1], transaction);
        }

        // PRAGMA takes no parameters; the value is a compile-time integer, not user input.
        SqliteCommands.Execute(connection, $"PRAGMA user_version = {CurrentVersion}", transaction);
        transaction.Commit();
    }
}
