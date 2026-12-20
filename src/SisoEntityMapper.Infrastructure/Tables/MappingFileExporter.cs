using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// "Export Mapping": the file a simulation loads, one row per entity of the system with the one SISO entity type it maps
/// to, or none. Several entities may share a type. Entity Name, Entity Type and SISO Entity Type always; SISO Name if asked.
/// It cannot be exported while an entity's SISO entity type is not in the SISO Entity List (or not a valid code).
/// </summary>
public static class MappingFileExporter
{
    public static MappingFileExport Export(Workbook workbook, long systemId, bool includeSisoName, bool includeUnmapped)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("This system no longer exists.", nameof(systemId));

        List<string> problems = system.Entities
            .Where(e => e.SisoText.Length > 0 && (e.SisoType is not SisoEntityType code || !workbook.SisoList.Contains(code)))
            .Select(e => $"{e.Name}: {e.SisoText} is not in the SISO Entity List.")
            .ToList();
        List<string> headers = [EntityColumns.EntityName, EntityColumns.EntityType, EntityColumns.SisoEntityType];
        if (includeSisoName)
        {
            headers.Add(EntityColumns.SisoName);
        }

        var rows = new List<IReadOnlyList<ExportCell>>();
        foreach (NativeEntity entity in system.Entities.Where(e => includeUnmapped || e.SisoType is not null))
        {
            var row = new List<ExportCell> { new(entity.Name), new(entity.EntityType.Value), new(entity.SisoType?.ToString() ?? string.Empty) };
            if (includeSisoName)
            {
                row.Add(new ExportCell(entity.SisoType is SisoEntityType code && workbook.SisoList.TryGet(code, out SisoEntry entry)
                    ? SisoHierarchy.PathOf(workbook.SisoList, entry)
                    : string.Empty));
            }

            rows.Add(row);
        }

        // Entity Type and SISO Entity Type (columns 1 and 2) stay text in Excel files.
        return new MappingFileExport(new ExportTable(headers, rows, new HashSet<int> { 1, 2 }), problems);
    }
}
