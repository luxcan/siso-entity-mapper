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
