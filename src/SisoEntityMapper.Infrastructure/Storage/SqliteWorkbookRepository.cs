using System.Globalization;
using Microsoft.Data.Sqlite;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>
/// Maps a <see cref="Workbook"/> to and from the workbook file.
/// Saving is split by size: the user's content (systems, entities, columns, rules, overrides, custom SISO entries,
/// settings) is small and rewritten in one transaction per user action; the ~27k imported SISO entries are
/// written only when a SISO-REF-010 import replaces them.
/// </summary>
internal static class SqliteWorkbookRepository
{
    private const string SisoVersionKey = "siso_version";
    private const string CustomExtraMinKey = "custom_extra_min";
    private const string CreatedUtcKey = "created_utc";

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
            if (settings.TryGetValue(CustomExtraMinKey, out string? extraMin))
            {
                workbook.SetCustomExtraMin(byte.Parse(extraMin, NumberStyles.None, CultureInfo.InvariantCulture));
            }

            LoadSystemsAndColumns(connection, transaction, workbook);
            LoadEntities(connection, transaction, workbook);
            LoadRulesAndOverrides(connection, transaction, workbook);
            transaction.Commit();
            return workbook;
        }
        catch (Exception ex) when (ex is DomainRuleException or FormatException or OverflowException or ArgumentException)
        {
            throw new InvalidDataException($"The Workbook Content Is Damaged: {ex.Message}", ex);
        }
    }

    /// <summary>Rewrites everything except the imported SISO entries, in one transaction.</summary>
    public static void SaveContent(SqliteConnection connection, Workbook workbook)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();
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
        SaveRulesAndOverrides(connection, transaction, workbook);
        transaction.Commit();
    }

    /// <summary>Replaces the imported SISO entries and the SISO version, in one transaction. Custom entries and mappings are untouched.</summary>
    public static void SaveImported(SqliteConnection connection, Workbook workbook, Action? beforeCommit = null)
    {
        using SqliteTransaction transaction = connection.BeginTransaction();
        SqliteCommands.Execute(connection, "DELETE FROM siso_entry WHERE source = 'Imported'", transaction);
        InsertSisoEntries(connection, transaction, workbook.SisoList.Entries.Where(e => !e.IsCustom));
        PutSetting(connection, transaction, SisoVersionKey, workbook.SisoVersion);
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
        using SqliteCommand command = Command(connection, transaction, "SELECT code, name, source, is_deprecated FROM siso_entry");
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
                imported.Add(new SisoEntry(code, name, SisoSource.Imported) { IsDeprecated = reader.GetBoolean(3) });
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
        using (SqliteCommand command = Command(connection, transaction, "SELECT id, name FROM system ORDER BY sort_order"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                workbook.RestoreSystem(reader.GetInt64(0), reader.GetString(1));
            }
        }

        using (SqliteCommand command = Command(connection, transaction, "SELECT id, name, unit, type FROM custom_column ORDER BY sort_order"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                workbook.RestoreCustomColumn(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), Enum.Parse<CustomColumnType>(reader.GetString(3)));
            }
        }
    }

    private static void LoadEntities(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        using (SqliteCommand command = Command(
            connection,
            transaction,
            "SELECT system_id, id, name, entity_type, siso_text, is_fallback_target FROM entity ORDER BY system_id, row_order"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                long systemId = reader.GetInt64(0);
                NativeEntity entity = workbook.RestoreEntity(systemId, reader.GetInt64(1), reader.GetString(2));
                workbook.SetEntityType(systemId, entity.Id, reader.GetString(3));
                workbook.SetEntitySiso(systemId, entity.Id, reader.GetString(4));
                workbook.SetFallbackTarget(systemId, entity.Id, reader.GetBoolean(5));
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

    private static void LoadRulesAndOverrides(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        using (SqliteCommand command = Command(connection, transaction, "SELECT id, pattern, description FROM fallback_rule ORDER BY sort_order"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                string text = reader.GetString(1);
                SisoPattern pattern = SisoPattern.TryParse(text, out SisoPattern? parsed)
                    ? parsed!
                    : throw new FormatException($"Fallback Pattern \"{text}\" Is Not Valid.");
                workbook.RestoreFallbackRule(reader.GetInt64(0), pattern, reader.GetString(2));
            }
        }

        using (SqliteCommand command = Command(connection, transaction, "SELECT rule_id, system_id, entity_id FROM fallback_rule_target"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                workbook.SetFallbackTarget(reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
            }
        }

        using (SqliteCommand command = Command(connection, transaction, "SELECT siso_code, system_id, entity_id FROM mapping_override"))
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                workbook.SetOverride(SisoEntityType.Parse(reader.GetString(0)), reader.GetInt64(1), reader.GetInt64(2));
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
            INSERT INTO siso_entry (code, kind, domain, country, category, subcategory, specific, extra, name, source, is_deprecated)
            VALUES ($code, $kind, $domain, $country, $category, $subcategory, $specific, $extra, $name, $source, $deprecated)
            """);
        SqliteParameter[] p = AddParameters(command, "$code", "$kind", "$domain", "$country", "$category", "$subcategory", "$specific", "$extra", "$name", "$source", "$deprecated");
        foreach (SisoEntry entry in entries)
        {
            SisoEntityType c = entry.Code;
            Run(command, p, c.ToString(), c.Kind, c.Domain, c.Country, c.Category, c.Subcategory, c.Specific, c.Extra, entry.Name, entry.Source.ToString(), entry.IsDeprecated);
        }
    }

    private static void SaveSystemsAndColumns(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        using SqliteCommand system = Command(connection, transaction, "INSERT INTO system (id, name, sort_order) VALUES ($id, $name, $order)");
        SqliteParameter[] sp = AddParameters(system, "$id", "$name", "$order");
        using SqliteCommand column = Command(connection, transaction, "INSERT INTO custom_column (id, name, unit, type, sort_order) VALUES ($id, $name, $unit, $type, $order)");
        SqliteParameter[] cp = AddParameters(column, "$id", "$name", "$unit", "$type", "$order");
        using SqliteCommand entity = Command(
            connection,
            transaction,
            """
            INSERT INTO entity (id, system_id, row_order, name, entity_type, siso_text, is_fallback_target)
            VALUES ($id, $system, $order, $name, $type, $siso, $fallback)
            """);
        SqliteParameter[] ep = AddParameters(entity, "$id", "$system", "$order", "$name", "$type", "$siso", "$fallback");
        using SqliteCommand value = Command(connection, transaction, "INSERT INTO entity_custom_value (entity_id, column_id, value) VALUES ($entity, $column, $value)");
        SqliteParameter[] vp = AddParameters(value, "$entity", "$column", "$value");

        for (int i = 0; i < workbook.CustomColumns.Count; i++)
        {
            CustomColumnDefinition c = workbook.CustomColumns[i];
            Run(column, cp, c.Id, c.Name, c.Unit, c.Type.ToString(), i);
        }

        for (int i = 0; i < workbook.Systems.Count; i++)
        {
            SimulationSystem s = workbook.Systems[i];
            Run(system, sp, s.Id, s.Name, i);
            for (int row = 0; row < s.Entities.Count; row++)
            {
                NativeEntity e = s.Entities[row];
                Run(entity, ep, e.Id, s.Id, row, e.Name, e.EntityType.Value, e.SisoText, e.IsFallbackTarget);
                foreach (KeyValuePair<long, string> pair in e.CustomValues)
                {
                    Run(value, vp, e.Id, pair.Key, pair.Value);
                }
            }
        }
    }

    private static void SaveRulesAndOverrides(SqliteConnection connection, SqliteTransaction transaction, Workbook workbook)
    {
        using SqliteCommand rule = Command(connection, transaction, "INSERT INTO fallback_rule (id, pattern, description, sort_order) VALUES ($id, $pattern, $description, $order)");
        SqliteParameter[] rp = AddParameters(rule, "$id", "$pattern", "$description", "$order");
        using SqliteCommand target = Command(connection, transaction, "INSERT INTO fallback_rule_target (rule_id, system_id, entity_id) VALUES ($rule, $system, $entity)");
        SqliteParameter[] tp = AddParameters(target, "$rule", "$system", "$entity");
        using SqliteCommand mappingOverride = Command(connection, transaction, "INSERT INTO mapping_override (siso_code, system_id, entity_id) VALUES ($code, $system, $entity)");
        SqliteParameter[] op = AddParameters(mappingOverride, "$code", "$system", "$entity");

        for (int i = 0; i < workbook.FallbackRules.Count; i++)
        {
            FallbackRule r = workbook.FallbackRules[i];
            Run(rule, rp, r.Id, r.Pattern.ToString(), r.Description, i);
            foreach (KeyValuePair<long, long> pair in r.EntityBySystem)
            {
                Run(target, tp, r.Id, pair.Key, pair.Value);
            }
        }

        foreach (MappingOverride o in workbook.Overrides)
        {
            Run(mappingOverride, op, o.Code.ToString(), o.SystemId, o.EntityId);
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
