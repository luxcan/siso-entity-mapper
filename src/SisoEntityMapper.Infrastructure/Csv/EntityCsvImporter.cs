using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Csv;

/// <summary>
/// Imports one system's entities from CSV. Columns are found by header name (case and surrounding spaces ignored),
/// in any order. Required: Entity Name, Entity Type, SISO Entity Type. Optional: Fallback Target and custom columns
/// (by name, with or without the unit, e.g. "RCS" or "RCS (dBsm)"). SISO Name and Check are calculated and ignored.
/// All or nothing: <see cref="Read"/> reports every problem, and <see cref="Apply"/> runs only on a clean result.
/// </summary>
public static class EntityCsvImporter
{
    private static readonly string[] s_required = [EntityCsvColumns.EntityName, EntityCsvColumns.EntityType, EntityCsvColumns.SisoEntityType];

    /// <summary>Reads and validates the file against the workbook's custom columns and the system's existing entities.</summary>
    public static EntityCsvImportResult Read(Stream csv, Workbook workbook, long systemId)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(workbook);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("The System No Longer Exists.", nameof(systemId));

        List<CsvRecord> records;
        try
        {
            using var reader = new StreamReader(csv, EntityCsvColumns.FileEncoding, detectEncodingFromByteOrderMarks: true);
            records = Rfc4180Csv.Read(reader);
        }
        catch (FormatException ex)
        {
            return Failed(ex.Message);
        }

        if (records.Count == 0)
        {
            return Failed("The File Is Empty; The First Line Must Be The Column Headers.");
        }

        var errors = new List<string>();
        Column?[] columns = MapHeaders(records[0].Fields, workbook.CustomColumns, errors);
        if (errors.Count > 0)
        {
            return new EntityCsvImportResult([], errors);
        }

        var rows = new List<EntityCsvRow>();
        var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (CsvRecord record in records.Skip(1))
        {
            EntityCsvRow? row = ReadRow(record, columns, system, names, errors);
            if (row is not null)
            {
                rows.Add(row);
            }
        }

        return errors.Count == 0 ? new EntityCsvImportResult(rows, []) : new EntityCsvImportResult([], errors);
    }

    /// <summary>Adds the rows to the system, in file order, below its existing entities.</summary>
    /// <exception cref="InvalidOperationException">The result has errors.</exception>
    public static void Apply(Workbook workbook, long systemId, EntityCsvImportResult result)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsValid)
        {
            throw new InvalidOperationException("A CSV Import With Errors Cannot Be Applied.");
        }

        foreach (EntityCsvRow row in result.Rows)
        {
            NativeEntity entity = workbook.AddEntity(systemId, row.Name);
            workbook.SetEntityType(systemId, entity.Id, row.EntityType);
            workbook.SetEntitySiso(systemId, entity.Id, row.SisoText);
            workbook.SetFallbackTarget(systemId, entity.Id, row.IsFallbackTarget);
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
            if (EntityCsvColumns.Calculated.Any(c => Same(c, header)))
            {
                continue;
            }

            List<CustomColumnDefinition> customMatches = customColumns.Where(c => Same(c.Name, header) || Same(c.HeaderText, header)).ToList();
            if (customMatches.Count > 1)
            {
                errors.Add($"Header \"{header}\" Matches More Than One Custom Column; Rename One Of Them.");
                continue;
            }

            Column? column = MatchFixed(header) ?? (customMatches.Count == 1 ? new Column(null, customMatches[0]) : null);
            if (column is null)
            {
                unknown.Add(header.Length == 0 ? "(Blank)" : header);
                continue;
            }

            if (!seen.TryAdd(column, header))
            {
                errors.Add($"Headers \"{seen[column]}\" And \"{header}\" Are The Same Column.");
                continue;
            }

            columns[i] = column;
        }

        if (unknown.Count > 0)
        {
            string valid = string.Join(", ", s_required.Append(EntityCsvColumns.FallbackTarget).Concat(customColumns.Select(c => c.Name)));
            errors.Add($"Unknown Headers: {string.Join(", ", unknown.Select(u => $"\"{u}\""))}. Valid Headers Are: {valid}.");
        }

        foreach (string required in s_required.Where(r => !seen.ContainsKey(new Column(r, null))))
        {
            errors.Add($"The Required Header \"{required}\" Is Missing.");
        }

        return columns;
    }

    private static Column? MatchFixed(string header) =>
        s_required.Append(EntityCsvColumns.FallbackTarget).Where(f => Same(f, header)).Select(f => new Column(f, null)).FirstOrDefault();

    private static EntityCsvRow? ReadRow(CsvRecord record, Column?[] columns, SimulationSystem system, Dictionary<string, int> names, List<string> errors)
    {
        int line = record.LineNumber;
        if (record.Fields.Count > columns.Length)
        {
            errors.Add($"Line {line}: Has {record.Fields.Count} Values But There Are Only {columns.Length} Headers.");
            return null;
        }

        string name = string.Empty, entityType = string.Empty, siso = string.Empty;
        bool fallback = false;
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
                        errors.Add($"Line {line}: {custom.HeaderText} Needs A Number, Not \"{value}\".");
                    }
                    else if (value.Length > 0)
                    {
                        customValues[custom.Id] = value;
                    }

                    break;
                case { Fixed: EntityCsvColumns.EntityName }:
                    name = value;
                    break;
                case { Fixed: EntityCsvColumns.EntityType }:
                    entityType = value;
                    break;
                case { Fixed: EntityCsvColumns.SisoEntityType }:
                    siso = value;
                    break;
                case { Fixed: EntityCsvColumns.FallbackTarget }:
                    fallback = ReadFallback(value, line, errors);
                    break;
            }
        }

        if (name.Length == 0)
        {
            errors.Add($"Line {line}: Entity Name Is Required.");
        }
        else if (names.TryGetValue(name, out int firstLine))
        {
            errors.Add($"Line {line}: Entity Name \"{name}\" Is Already On Line {firstLine}.");
        }
        else if (system.Entities.Any(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add($"Line {line}: {system.Name} Already Has An Entity Named \"{name}\".");
        }
        else
        {
            names[name] = line;
        }

        if (!NativeEntityType.TryParse(entityType, out _))
        {
            errors.Add($"Line {line}: Entity Type \"{entityType}\" Needs 7 Numeric Parts Separated By ':'.");
        }

        return errors.Count == errorCount ? new EntityCsvRow(line, name, entityType, siso, fallback, customValues) : null;
    }

    private static bool ReadFallback(string value, int line, List<string> errors)
    {
        if (value.Length == 0)
        {
            return false;
        }

        if (bool.TryParse(value, out bool parsed))
        {
            return parsed;
        }

        errors.Add($"Line {line}: Fallback Target Must Be true Or false, Not \"{value}\".");
        return false;
    }

    private static string Normalize(string header) => string.Join(' ', header.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static bool Same(string expected, string header) => string.Equals(Normalize(expected), header, StringComparison.OrdinalIgnoreCase);

    private static EntityCsvImportResult Failed(string error) => new([], [error]);

    /// <summary>A file column: one of the fixed headers, or a custom column.</summary>
    private sealed record Column(string? Fixed, CustomColumnDefinition? Custom);
}
