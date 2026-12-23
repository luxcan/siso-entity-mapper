using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// Imports one system's entities from CSV or Excel. Columns are found by header name (case and surrounding spaces
/// ignored), in any order. Required: Entity Name, Entity Type. Optional: SISO Entity Type, and custom columns (by name,
/// with or without the unit, e.g. "RCS" or "RCS (dBsm)"). Kind, Domain, Category, SISO Name, SISO Status and Check are worked out and skipped, and
/// so is Fallback Target from older files. A column whose name looks like a known one ("SISO Entity Types") is an error, so
/// a typo never drops its values; any other column is left out and named once in <see cref="EntityImportResult.SkippedHeaders"/>.
/// A grouped Excel export's grey group rows are skipped: a row merged across, holding only a group label
/// (<see cref="Core.Sheets.SisoGroup.IsGroupRow"/>). A row with only a name that looks like a label is still an entity.
/// Row by row: a row with any problem is left out whole and reported, the others import. A problem with the file or its
/// headers stops the import: no row can be read reliably.
/// </summary>
public static class EntityImporter
{
    private static readonly string[] s_required = [EntityColumns.EntityName, EntityColumns.EntityType];
    private static readonly string[] s_fixed = [.. s_required, EntityColumns.SisoEntityType];

    /// <summary>Reads and validates the file against the workbook's custom columns and the system's existing entities.</summary>
    public static EntityImportResult Read(Stream input, TableFileFormat format, Workbook workbook, long systemId)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(workbook);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("The system no longer exists.", nameof(systemId));
        bool excel = format == TableFileFormat.Xlsx;
        string where = excel ? "Excel row" : "Line"; // the file's own numbering, header included: not a sheet row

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
            return Failed($"The file is empty. Its first {(excel ? "row" : "line")} must hold the column headers, e.g. Entity Name, Entity Type.");
        }

        var errors = new List<string>();
        var skipped = new List<string>();
        Column?[] columns = MapHeaders(records[0].Fields, workbook.CustomColumns, errors, skipped);
        if (errors.Count > 0)
        {
            return new EntityImportResult([], errors, skipped);
        }

        int skippedRows = 0;
        var rows = new List<EntityImportRow>();
        var names = new Dictionary<string, List<(NativeEntityType Type, int Line)>>(StringComparer.OrdinalIgnoreCase);
        foreach (TableRecord record in records.Skip(1))
        {
            // A grouped Excel export's grey group rows ("Platform · Kind 1" …) are not entities. Merged across, as the export
            // writes them: in a CSV or an unmerged row, a lone name such as "Kind 1" is an entity like any other.
            if (record.Merged && Core.Sheets.SisoGroup.IsGroupRow(record.Fields))
            {
                continue;
            }

            EntityImportRow? row = ReadRow(record, where, excel, columns, system, names, errors);
            if (row is not null)
            {
                rows.Add(row);
            }
            else
            {
                skippedRows++;
            }
        }

        return new EntityImportResult(rows, errors, skipped) { SkippedRows = skippedRows };
    }

    /// <summary>Adds the good rows to the system, in file order, below its existing entities.</summary>
    /// <exception cref="InvalidOperationException">The result has errors and no good row.</exception>
    public static void Apply(Workbook workbook, long systemId, EntityImportResult result)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(result);
        if (!result.IsValid && result.Rows.Count == 0)
        {
            throw new InvalidOperationException("An import with no good row cannot be applied.");
        }

        foreach (EntityImportRow row in result.Rows)
        {
            // Name and type in one step: the system may already have this name with another type.
            NativeEntity entity = workbook.AddEntity(systemId, row.Name, row.EntityType);
            workbook.SetEntitySiso(systemId, entity.Id, row.SisoText);
            foreach (KeyValuePair<long, string> value in row.CustomValues)
            {
                workbook.SetCustomValue(systemId, entity.Id, value.Key, value.Value);
            }
        }
    }

    private static Column?[] MapHeaders(
        IReadOnlyList<string> headers, IReadOnlyList<CustomColumnDefinition> customColumns, List<string> errors, List<string> skipped)
    {
        var columns = new Column?[headers.Count];
        var seen = new Dictionary<Column, string>();
        for (int i = 0; i < headers.Count; i++)
        {
            string header = Normalize(headers[i]);
            List<CustomColumnDefinition> customMatches = customColumns.Where(c => Same(c.Name, header) || Same(c.HeaderText, header)).ToList();
            if (customMatches.Count > 1)
            {
                errors.Add($"The column \"{header}\" matches more than one custom column. Rename the custom columns so their names differ.");
                continue;
            }

            // A custom column wins over a skipped header of the same name ("Check", "SISO Status"…), so its values are kept.
            Column? column = MatchFixed(header) ?? (customMatches.Count == 1 ? new Column(null, customMatches[0]) : null);
            if (column is null)
            {
                if (header.Length == 0 || EntityColumns.Ignored.Any(c => Same(c, header)))
                {
                    continue;
                }

                // A misspelt column would otherwise be left out quietly, and its values lost.
                if (LookAlike(header, customColumns) is { } known)
                {
                    errors.Add($"The column \"{header}\" is not a known column, but it looks like \"{known}\". Rename it to \"{known}\" to import its values, or remove it.");
                }
                else if (!skipped.Contains(header, StringComparer.OrdinalIgnoreCase))
                {
                    skipped.Add(header);
                }

                continue;
            }

            if (!seen.TryAdd(column, header))
            {
                if (EntityColumns.Ignored.Any(c => Same(c, header)))
                {
                    continue; // the export's own calculated column, after a custom column of the same name
                }

                errors.Add($"The columns \"{seen[column]}\" and \"{header}\" both go into the {Describe(column)} column. Remove one of them.");
                continue;
            }

            columns[i] = column;
        }

        List<string> missing = s_required.Where(r => !seen.ContainsKey(new Column(r, null))).ToList();
        if (missing.Count > 0)
        {
            string names = string.Join(" and ", missing.Select(m => $"\"{m}\""));
            errors.Add($"The file has no {names} column. Every import needs Entity Name and Entity Type; SISO Entity Type and custom columns are optional.");
        }

        return columns;
    }

    private static Column? MatchFixed(string header) =>
        s_fixed.Where(f => Same(f, header)).Select(f => new Column(f, null)).FirstOrDefault();

    private static string Describe(Column column) => column.Fixed ?? column.Custom!.HeaderText;

    /// <summary>
    /// The known column <paramref name="header"/> is probably meant to be: the same letters and digits ("SISO-Entity-Type",
    /// "RCS [dBsm]"), or, for names of 6 or more, one typo away ("SISO Entity Types", "Entity Nme"). Two would also catch
    /// real columns of their own, such as "Entity Note" next to "Entity Name"; so would a different number, such as
    /// "Weapon 2" next to "Weapon 1", so the digits must match. Null when none is close.
    /// </summary>
    private static string? LookAlike(string header, IReadOnlyList<CustomColumnDefinition> customColumns)
    {
        string typed = LettersAndDigits(header);
        IEnumerable<string> known = s_fixed.Concat(customColumns.SelectMany(c => new[] { c.HeaderText, c.Name }));
        return known.FirstOrDefault(name =>
        {
            string target = LettersAndDigits(name);
            return typed == target || (target.Length >= 6 && EditDistance(typed, target) <= 1 && DigitsOf(typed) == DigitsOf(target));
        });
    }

    private static string DigitsOf(string text) => new([.. text.Where(char.IsDigit)]);

    private static string LettersAndDigits(string text) => new([.. text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>The fewest single-character inserts, deletes or changes that turn <paramref name="a"/> into <paramref name="b"/>.</summary>
    private static int EditDistance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int change = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + change);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    private static EntityImportRow? ReadRow(
        TableRecord record, string where, bool excel, Column?[] columns, SimulationSystem system,
        Dictionary<string, List<(NativeEntityType Type, int Line)>> names, List<string> errors)
    {
        string line = $"{where} {record.LineNumber}";

        // Excel cells right of the last header belong to no column, like a column with a blank header. In a CSV file the
        // values are matched to headers by position, so an extra value (often an unquoted comma) shifts them: report it.
        if (!excel && record.Fields.Count > columns.Length)
        {
            errors.Add($"{line} has {CountText.Plural(record.Fields.Count, "value", "values")}, but the header line has only {columns.Length}. Put any value that contains a comma in quotes.");
            return null;
        }

        string name = string.Empty, entityType = string.Empty, siso = string.Empty;
        var customValues = new Dictionary<long, string>();
        int errorCount = errors.Count;
        for (int i = 0; i < Math.Min(record.Fields.Count, columns.Length); i++)
        {
            string value = record.Fields[i].Trim();
            switch (columns[i])
            {
                case null:
                    break;
                case { Custom: { } custom }:
                    if (!CustomColumnDefinition.IsValidValue(custom.Type, value))
                    {
                        errors.Add($"{line}: {custom.HeaderText} must be a number, but it is \"{value}\".");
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

        bool validType = NativeEntityType.TryParse(entityType, out NativeEntityType type);
        string typeText = type.IsEmpty ? "no entity type" : $"the entity type {type}";

        // An entity is told apart by its name and its entity type together: the same name with another type is fine.
        // Without a valid type (reported below) the name cannot be checked against the others.
        if (name.Length == 0)
        {
            errors.Add($"{line}: Entity Name is empty. Every entity needs a name.");
        }
        else if (validType)
        {
            if (!names.TryGetValue(name, out List<(NativeEntityType Type, int Line)>? seen))
            {
                seen = [];
                names[name] = seen;
            }

            int first = seen.FindIndex(s => s.Type.IsSameTypeAs(type));
            if (first >= 0)
            {
                errors.Add($"{line}: \"{name}\" with {typeText} is already on {(excel ? where : "line")} {seen[first].Line}. The same name needs a different entity type.");
            }
            else if (system.Entities.Any(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase) && e.EntityType.IsSameTypeAs(type)))
            {
                errors.Add($"{line}: {system.Name} already has an entity called \"{name}\" with {typeText}. The same name needs a different entity type.");
            }
            else if (errors.Count == errorCount)
            {
                // Only a row that imports takes the name: after a bad one, a good row with the same name still goes in.
                seen.Add((type, record.LineNumber));
            }
        }

        if (!validType)
        {
            errors.Add($"{line}: Entity Type \"{entityType}\" is not valid. {NativeEntityType.Problem(entityType)}");
        }

        return errors.Count == errorCount ? new EntityImportRow(record.LineNumber, name, entityType, siso, customValues) : null;
    }

    private static string Normalize(string header) => string.Join(' ', header.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static bool Same(string expected, string header) => string.Equals(Normalize(expected), header, StringComparison.OrdinalIgnoreCase);

    private static EntityImportResult Failed(string error) => new([], [error]);

    /// <summary>A file column: one of the fixed headers, or a custom column.</summary>
    private sealed record Column(string? Fixed, CustomColumnDefinition? Custom);
}
