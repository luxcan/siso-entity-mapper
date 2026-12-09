using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Csv;

/// <summary>
/// "Export CSV" for one system sheet, in sheet column order:
/// Entity Name, Entity Type, custom columns (with units), SISO Entity Type, SISO Name, Fallback Target.
/// The file reads back through <see cref="EntityCsvImporter"/> unchanged (SISO Name is ignored on import).
/// Write the text with <see cref="EntityCsvColumns.FileEncoding"/>.
/// </summary>
public static class EntityCsvExporter
{
    public static string Export(Workbook workbook, long systemId)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("The System No Longer Exists.", nameof(systemId));

        using var writer = new StringWriter();
        Rfc4180Csv.WriteRecord(writer, Headers(workbook));
        foreach (NativeEntity entity in system.Entities)
        {
            string sisoName = entity.SisoType is SisoEntityType code && workbook.SisoList.TryGet(code, out SisoEntry entry) ? entry.Name : string.Empty;
            Rfc4180Csv.WriteRecord(
                writer,
                [
                    entity.Name,
                    entity.EntityType.Value,
                    .. workbook.CustomColumns.Select(c => entity.CustomValues.GetValueOrDefault(c.Id, string.Empty)),
                    entity.SisoText,
                    sisoName,
                    entity.IsFallbackTarget ? "true" : "false",
                ]);
        }

        return writer.ToString();
    }

    /// <summary>"Export CSV Template": the header row only, with the workbook's current custom columns.</summary>
    public static string ExportTemplate(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        using var writer = new StringWriter();
        Rfc4180Csv.WriteRecord(writer, Headers(workbook));
        return writer.ToString();
    }

    private static IEnumerable<string> Headers(Workbook workbook) =>
    [
        EntityCsvColumns.EntityName,
        EntityCsvColumns.EntityType,
        .. workbook.CustomColumns.Select(c => c.HeaderText),
        EntityCsvColumns.SisoEntityType,
        EntityCsvColumns.SisoName,
        EntityCsvColumns.FallbackTarget,
    ];
}
