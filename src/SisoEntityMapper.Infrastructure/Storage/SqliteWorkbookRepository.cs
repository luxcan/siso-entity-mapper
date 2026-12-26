using System.Globalization;
using Microsoft.Data.Sqlite;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>
/// Maps a <see cref="Workbook"/> to and from the workbook file.
/// Saving is split by size: the user's content (systems, entities, columns, custom SISO entries,
/// settings) is small and rewritten in one transaction per user action; the ~27k imported SISO entries are
/// written only when a SISO-REF-010 import replaces them.
/// </summary>
internal static class SqliteWorkbookRepository
{
    private const string SisoVersionKey = "siso_version";
    private const string CustomExtraMinKey = "custom_extra_min";
    private const string CreatedUtcKey = "created_utc";
    private const string SisoFieldNamesKey = "siso_field_names";

    /// <summary>A sheet's group state is the setting "group_state:" + its key, the turned groups as a JSON list.</summary>
    private const string GroupStatePrefix = "group_state:";

    public static void WriteNewFileSettings(SqliteConnection connection, DateTime createdUtc)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();
        PutSetting(connection, transaction, CreatedUtcKey, createdUtc.ToString("O", CultureInfo.InvariantCulture));
        PutSetting(connection, transaction, CustomExtraMinKey, Workbook.DefaultCustomExtraMin.ToString(CultureInfo.InvariantCulture));
        PutSetting(connection, transaction, SisoVersionKey, string.Empty);
        transaction.Commit();
    }

    /// <exception cref="InvalidDataException">The stored data breaks a workbook rule or cannot be parsed.</exception>
    public static Workbook Load(SqliteConnection connection)
    {
        using SqliteTransaction transaction = connection.BeginTransaction(deferred: true);
        try
        {
            var workbook = new Workbook();
            Dictionary<string, string> settings = ReadSettings(connection, transaction);
            LoadSisoEntries(connection, transaction, workbook, settings.GetValueOrDefault(SisoVersionKey, string.Empty));
            if (settings.TryGetValue(SisoFieldNamesKey, out string? fieldNames))
            {
                workbook.SetSisoFieldNames(SisoFieldNamesJson.ReadOrEmpty(fieldNames));
            }

            if (settings.TryGetValue(CustomExtraMinKey, out string? extraMin))
            {
                workbook.SetCustomExtraMin(byte.Parse(extraMin, NumberStyles.None, CultureInfo.InvariantCulture));
            }

            LoadSystemsAndColumns(connection, transaction, workbook);
            LoadEntities(connection, transaction, workbook);
            foreach ((string key, string value) in settings.Where(s => s.Key.StartsWith(GroupStatePrefix, StringComparison.Ordinal)))
            {
                // Only how groups were left open or closed: a state that can't be read is dropped, not the workbook.
                try
                {
                    workbook.SetGroupState(key[GroupStatePrefix.Length..], System.Text.Json.JsonSerializer.Deserialize<List<string>>(value) ?? []);
                }
                catch (System.Text.Json.JsonException)
                {
                }
            }

            transaction.Commit();
            return workbook;
        }
        catch (Exception ex) when (ex is DomainRuleException or FormatException or OverflowException or ArgumentException)
        {
            throw new InvalidDataException("This workbook is damaged and can't be opened.", ex);
        }
    }

    /// <summary>Rewrites everything except the imported SISO entries, in one transaction.</summary>
    public static void SaveContent(SqliteConnection connection, Workbook workbook)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();
        // fallback_rule, fallback_rule_target and mapping_override held fallback rules and SISO Mapping overrides, which
        // the app no longer has (each entity maps to one SISO type or none): they are emptied on save, never read.
        foreach (string table in new[] { "mapping_override", "fallback_rule_target", "fallback_rule", "entity_custom_value", "entity", "custom_column", "system" })
        {
            // Table names are constants from the list above, not user input.
            SqliteCommands.Execute(connection, $"DELETE FROM {table}", transaction);
        }

        SqliteCommands.Execute(connection, "DELETE FROM siso_entry WHERE source = 'Custom'", transaction);
        InsertSisoEntries(connection, transaction, workbook.SisoList.Entries.Where(e => e.IsCustom));
        PutSetting(connection, transaction, CustomExtraMinKey, workbook.CustomExtraMin.ToString(CultureInfo.InvariantCulture));
        PutSetting(connection, transaction, SisoVersionKey, workbook.SisoVersion);
        SaveSystemsAndColumns(connection, transaction, workbook);
        SaveGroupStates(connection, transaction, workbook);
        transaction.Commit();
    }

    /// <summary>Saves only which groups each sheet has open or closed (a click on a divider), in one transaction.</summary>
    public static void SaveGroupStates(SqliteConnection connection, Workbook workbook)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();
        SaveGroupStates(connection, transaction, workbook);
        transaction.Commit();
    }

    private static void SaveGroupStates(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        using (SqliteCommand clear = Command(connection, transaction, "DELETE FROM setting WHERE key LIKE $prefix"))
        {
            clear.Parameters.AddWithValue("$prefix", GroupStatePrefix + "%");
            clear.ExecuteNonQuery();
        }

        foreach ((string key, IReadOnlyCollection<string> names) in workbook.LiveGroupStates())
        {
            PutSetting(connection, transaction, GroupStatePrefix + key, System.Text.Json.JsonSerializer.Serialize(names));
        }
    }

    /// <summary>Replaces the imported SISO entries, the SISO version and its field names, in one transaction. Custom entries and mappings are untouched.</summary>
    public static void SaveImported(SqliteConnection connection, Workbook workbook, Action? beforeCommit = null)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();
        SqliteCommands.Execute(connection, "DELETE FROM siso_entry WHERE source = 'Imported'", transaction);
        InsertSisoEntries(connection, transaction, workbook.SisoList.Entries.Where(e => !e.IsCustom));
        PutSetting(connection, transaction, SisoVersionKey, workbook.SisoVersion);
        PutSetting(connection, transaction, SisoFieldNamesKey, SisoFieldNamesJson.Write(workbook.SisoFieldNames));
        beforeCommit?.Invoke();
        transaction.Commit();
    }

    // ---- Load ----

    private static Dictionary<string, string> ReadSettings(SqliteConnection connection, SqliteTransaction transaction)
    {
        var settings = new Dictionary<string, string>(StringComparer.Ordinal);
        using SqliteCommand command = Command(connection, transaction, "SELECT key, value FROM setting");
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            settings[reader.GetString(0)] = reader.GetString(1);
        }

        return settings;
    }

    private static void LoadSisoEntries(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook, string version)
    {
        var imported = new List<SisoEntry>();
        var custom = new List<(SisoEntityType Code, string Name)>();
        using SqliteCommand command = Command(connection, transaction, "SELECT code, name, source, is_deprecated, added_with, deprecated_with FROM siso_entry");
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            SisoEntityType code = SisoEntityType.Parse(reader.GetString(0));
            string name = reader.GetString(1);
            if (reader.GetString(2) == nameof(SisoSource.Custom))
            {
                custom.Add((code, name));
            }
            else
            {
                imported.Add(new SisoEntry(code, name, SisoSource.Imported) { IsDeprecated = reader.GetBoolean(3), AddedWith = reader.GetString(4), DeprecatedWith = reader.GetString(5) });
            }
        }

        workbook.ReplaceImported(imported, version);
        foreach ((SisoEntityType code, string name) in custom)
        {
            workbook.AddCustomEntry(code, name);
        }
    }

    private static void LoadSystemsAndColumns(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        var orders = new List<(long SystemId, string Order)>();
        using (SqliteCommand command = Command(connection, transaction, "SELECT id, name, column_order FROM system ORDER BY sort_order"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                workbook.RestoreSystem(reader.GetInt64(0), reader.GetString(1));
                orders.Add((reader.GetInt64(0), reader.GetString(2)));
            }
        }

        using (SqliteCommand command = Command(connection, transaction, "SELECT system_id, id, name, unit, type FROM custom_column ORDER BY sort_order"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                workbook.RestoreCustomColumn(
                    reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetString(3), Enum.Parse<CustomColumnType>(reader.GetString(4)));
            }
        }

        foreach ((long systemId, string order) in orders)
        {
            workbook.SetColumnOrder(systemId, ColumnOrderText.Read(order));
        }
    }

    private static void LoadEntities(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        using (SqliteCommand command = Command(
            connection,
            transaction,
            "SELECT system_id, id, name, entity_type, siso_text FROM entity ORDER BY system_id, row_order"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                long systemId = reader.GetInt64(0);
                // Name and type together: a system may hold the same name more than once, each with its own type.
                NativeEntity entity = workbook.RestoreEntity(systemId, reader.GetInt64(1), reader.GetString(2), reader.GetString(3));
                workbook.SetEntitySiso(systemId, entity.Id, reader.GetString(4));
            }
        }

        using (SqliteCommand command = Command(
            connection,
            transaction,
            "SELECT e.system_id, v.entity_id, v.column_id, v.value FROM entity_custom_value v JOIN entity e ON e.id = v.entity_id"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                workbook.RestoreCustomValue(reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetString(3));
            }
        }
    }

    // ---- Save ----

    private static void InsertSisoEntries(SqliteConnection connection, SqliteTransaction transaction, IEnumerable<SisoEntry> entries)
    {
        using SqliteCommand command = Command(
            connection,
            transaction,
            """
            INSERT INTO siso_entry (code, kind, domain, country, category, subcategory, specific, extra, name, source, is_deprecated, added_with, deprecated_with)
            VALUES ($code, $kind, $domain, $country, $category, $subcategory, $specific, $extra, $name, $source, $deprecated, $addedWith, $deprecatedWith)
            """);
        SqliteParameter[] p = AddParameters(command, "$code", "$kind", "$domain", "$country", "$category", "$subcategory", "$specific", "$extra", "$name", "$source", "$deprecated", "$addedWith", "$deprecatedWith");
        foreach (SisoEntry entry in entries)
        {
            SisoEntityType c = entry.Code;
            Run(command, p, c.ToString(), c.Kind, c.Domain, c.Country, c.Category, c.Subcategory, c.Specific, c.Extra, entry.Name, entry.Source.ToString(), entry.IsDeprecated, entry.AddedWith ?? string.Empty, entry.DeprecatedWith ?? string.Empty);
        }
    }

    private static void SaveSystemsAndColumns(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        using SqliteCommand system = Command(connection, transaction, "INSERT INTO system (id, name, sort_order, column_order) VALUES ($id, $name, $order, $columns)");
        SqliteParameter[] sp = AddParameters(system, "$id", "$name", "$order", "$columns");
        using SqliteCommand column = Command(connection, transaction, "INSERT INTO custom_column (id, system_id, name, unit, type, sort_order) VALUES ($id, $system, $name, $unit, $type, $order)");
        SqliteParameter[] cp = AddParameters(column, "$id", "$system", "$name", "$unit", "$type", "$order");
        using SqliteCommand entity = Command(
            connection,
            transaction,
            """
            INSERT INTO entity (id, system_id, row_order, name, entity_type, siso_text)
            VALUES ($id, $system, $order, $name, $type, $siso)
            """);
        SqliteParameter[] ep = AddParameters(entity, "$id", "$system", "$order", "$name", "$type", "$siso");
        using SqliteCommand value = Command(connection, transaction, "INSERT INTO entity_custom_value (entity_id, column_id, value) VALUES ($entity, $column, $value)");
        SqliteParameter[] vp = AddParameters(value, "$entity", "$column", "$value");

        for (int i = 0; i < workbook.Systems.Count; i++)
        {
            SimulationSystem s = workbook.Systems[i];
            Run(system, sp, s.Id, s.Name, i, ColumnOrderText.Write(s.Columns));
            for (int c = 0; c < s.CustomColumns.Count; c++)
            {
                CustomColumnDefinition d = s.CustomColumns[c];
                Run(column, cp, d.Id, s.Id, d.Name, d.Unit, d.Type.ToString(), c);
            }

            for (int row = 0; row < s.Entities.Count; row++)
            {
                NativeEntity e = s.Entities[row];
                Run(entity, ep, e.Id, s.Id, row, e.Name, e.EntityType.Value, e.SisoText);
                foreach (KeyValuePair<long, string> pair in e.CustomValues)
                {
                    Run(value, vp, e.Id, pair.Key, pair.Value);
                }
            }
        }
    }

    // ---- Helpers ----

    private static void PutSetting(SqliteConnection connection, SqliteTransaction transaction, string key, string value) =>
        SqliteCommands.Execute(
            connection,
            "INSERT INTO setting (key, value) VALUES ($key, $value) ON CONFLICT(key) DO UPDATE SET value = excluded.value",
            transaction,
            ("$key", key),
            ("$value", value));

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        return command;
    }

    // No explicit type: each value binds with the type inferred from it (long, string, bool, byte...).
    private static SqliteParameter[] AddParameters(SqliteCommand command, params string[] names) =>
        names.Select(n => command.Parameters.Add(new SqliteParameter { ParameterName = n })).ToArray();

    private static void Run(SqliteCommand command, SqliteParameter[] parameters, params object[] values)
    {
        for (int i = 0; i < parameters.Length; i++)
        {
            parameters[i].Value = values[i];
        }

        command.ExecuteNonQuery();
    }
}
