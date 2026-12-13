using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// Imports one system's entities from CSV or Excel. Columns are found by header name (case and surrounding spaces
/// ignored), in any order. Required: Entity Name, Entity Type, SISO Entity Type. Optional: custom columns (by name, with
/// or without the unit, e.g. "RCS" or "RCS (dBsm)"). SISO Name, SISO Status and Check are worked out and skipped, and so
/// is Fallback Target from older files.
/// All or nothing: <see cref="Read"/> reports every problem, and <see cref="Apply"/> runs only on a clean result.
/// </summary>
public static class EntityImporter
{
    private static readonly string[] s_required = [EntityColumns.EntityName, EntityColumns.EntityType, EntityColumns.SisoEntityType];

    /// <summary>Reads and validates the file against the workbook's custom columns and the system's existing entities.</summary>
    public static EntityImportResult Read(Stream input, TableFileFormat format, Workbook workbook, long systemId)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(workbook);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("The System No Longer Exists.", nameof(systemId));
        string where = format == TableFileFormat.Xlsx ? "Excel Row" : "Line"; // the file's own numbering, header included: not a sheet row

        List<TableRecord> records;
        try
        {
            records = TableFiles.Read(input, format);
        }
        catch (FormatException ex)
        {
            return Failed(ex.Message);
        }

        if (records.Count == 0)
        {
            return Failed($"The File Is Empty; The First {(format == TableFileFormat.Xlsx ? "Row" : "Line")} Must Be The Column Headers.");
        }

        var errors = new List<string>();
        Column?[] columns = MapHeaders(records[0].Fields, workbook.CustomColumns, errors);
        if (errors.Count > 0)
        {
            return new EntityImportResult([], errors);
        }

        var rows = new List<EntityImportRow>();
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (TableRecord record in records.Skip(1))
        {
            EntityImportRow? row = ReadRow(record, where, columns, system, names, errors);
            if (row is not null)
            {
                rows.Add(row);
            }
        }

        return errors.Count == 0 ? new EntityImportResult(rows, []) : new EntityImportResult([], errors);
    }

    /// <summary>Adds the rows to the system, in file order, below its existing entities.</summary>
    /// <exception cref="InvalidOperationException">The result has errors.</exception>
    public static void Apply(Workbook workbook, long systemId, EntityImportResult result)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsValid)
        {
            throw new InvalidOperationException("An Import With Errors Cannot Be Applied.");
        }

        foreach (EntityImportRow row in result.Rows)
        {
            NativeEntity entity = workbook.AddEntity(systemId, row.Name);
            workbook.SetEntityType(systemId, entity.Id, row.EntityType);
            workbook.SetEntitySiso(systemId, entity.Id, row.SisoText);
            foreach (KeyValuePair<long, string> value in row.CustomValues)
            {
                workbook.SetCustomValue(systemId, entity.Id, value.Key, value.Value);
            }
        }
    }

    private static Column?[] MapHeaders(IReadOnlyList<string> headers, IReadOnlyList<CustomColumnDefinition> customColumns, List<string> errors)
    {
        var columns = new Column?[headers.Count];
        var unknown = new List<string>();
        var seen = new Dictionary<Column, string>();
        for (int i = 0; i < headers.Count; i++)
        {
            string header = Normalize(headers[i]);
            List<CustomColumnDefinition> customMatches = customColumns.Where(c => Same(c.Name, header) || Same(c.HeaderText, header)).ToList();
            if (customMatches.Count > 1)
            {
                errors.Add($"Header \"{header}\" Matches More Than One Custom Column; Rename One Of Them.");
                continue;
            }

            // A custom column wins over a skipped header of the same name ("Check", "SISO Status"…), so its values are kept.
            Column? column = MatchFixed(header) ?? (customMatches.Count == 1 ? new Column(null, customMatches[0]) : null);
            if (column is null && EntityColumns.Ignored.Any(c => Same(c, header)))
            {
                continue;
            }

            if (column is null)
            {
                unknown.Add(header.Length == 0 ? "(Blank)" : header);
                continue;
            }

            if (!seen.TryAdd(column, header))
            {
                if (EntityColumns.Ignored.Any(c => Same(c, header)))
                {
                    continue; // the export's own calculated column, after a custom column of the same name
                }

                errors.Add($"Headers \"{seen[column]}\" And \"{header}\" Are The Same Column.");
                continue;
            }

            columns[i] = column;
        }

        if (unknown.Count > 0)
        {
            string valid = string.Join(", ", s_required.Concat(customColumns.Select(c => c.Name)));
            errors.Add($"Unknown Headers: {string.Join(", ", unknown.Select(u => $"\"{u}\""))}. Valid Headers Are: {valid}.");
        }

        foreach (string required in s_required.Where(r => !seen.ContainsKey(new Column(r, null))))
        {
            errors.Add($"The Required Header \"{required}\" Is Missing.");
        }

        return columns;
    }

    private static Column? MatchFixed(string header) =>
        s_required.Where(f => Same(f, header)).Select(f => new Column(f, null)).FirstOrDefault();

    private static EntityImportRow? ReadRow(
        TableRecord record, string where, Column?[] columns, SimulationSystem system, Dictionary<string, int> names, List<string> errors)
    {
        string line = $"{where} {record.LineNumber}";
        if (record.Fields.Count > columns.Length)
        {
            errors.Add($"{line}: Has {record.Fields.Count} Values But There Are Only {columns.Length} Headers.");
            return null;
        }

        string name = string.Empty, entityType = string.Empty, siso = string.Empty;
        var customValues = new Dictionary<long, string>();
        int errorCount = errors.Count;
        for (int i = 0; i < record.Fields.Count; i++)
        {
            string value = record.Fields[i].Trim();
            switch (columns[i])
            {
                case null:
                    break;
                case { Custom: { } custom }:
                    if (!CustomColumnDefinition.IsValidValue(custom.Type, value))
                    {
                        errors.Add($"{line}: {custom.HeaderText} Needs A Number, Not \"{value}\".");
                    }
                    else if (value.Length > 0)
                    {
                        customValues[custom.Id] = value;
                    }

                    break;
                case { Fixed: EntityColumns.EntityName }:
                    name = value;
                    break;
                case { Fixed: EntityColumns.EntityType }:
                    entityType = value;
                    break;
                case { Fixed: EntityColumns.SisoEntityType }:
                    siso = value;
                    break;
            }
        }

        if (name.Length == 0)
        {
            errors.Add($"{line}: Entity Name Is Required.");
        }
        else if (names.TryGetValue(name, out int firstLine))
        {
            errors.Add($"{line}: Entity Name \"{name}\" Is Already On {where} {firstLine}.");
        }
        else if (system.Entities.Any(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add($"{line}: {system.Name} Already Has An Entity Named \"{name}\".");
        }
        else
        {
            names[name] = record.LineNumber;
        }

        if (!NativeEntityType.TryParse(entityType, out _))
        {
            errors.Add($"{line}: Entity Type \"{entityType}\": {NativeEntityType.Problem(entityType)}");
        }

        return errors.Count == errorCount ? new EntityImportRow(record.LineNumber, name, entityType, siso, customValues) : null;
    }

    private static string Normalize(string header) => string.Join(' ', header.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static bool Same(string expected, string header) => string.Equals(Normalize(expected), header, StringComparison.OrdinalIgnoreCase);

    private static EntityImportResult Failed(string error) => new([], [error]);

    /// <summary>A file column: one of the fixed headers, or a custom column.</summary>
    private sealed record Column(string? Fixed, CustomColumnDefinition? Custom);
}
