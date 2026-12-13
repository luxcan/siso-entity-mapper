using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// A system sheet's export: the chosen columns, in sheet order (Entity Name, Entity Type, the custom columns with units,
/// SISO Entity Type, SISO Name, SISO Status, Check), for all or some of its entities. A file with Entity Name, Entity
/// Type and SISO Entity Type reads back through <see cref="EntityImporter"/>.
/// </summary>
public static class EntityExporter
{
    /// <summary>Every column a system can export, in sheet order.</summary>
    public static IReadOnlyList<EntityExportColumn> Columns(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        return
        [
            new(EntityExportColumnKind.EntityName, EntityColumns.EntityName),
            new(EntityExportColumnKind.EntityType, EntityColumns.EntityType),
            .. workbook.CustomColumns.Select(c => new EntityExportColumn(EntityExportColumnKind.Custom, c.HeaderText, c.Id)),
            new(EntityExportColumnKind.SisoEntityType, EntityColumns.SisoEntityType),
            new(EntityExportColumnKind.SisoName, EntityColumns.SisoName),
            new(EntityExportColumnKind.SisoStatus, EntityColumns.SisoStatus),
            new(EntityExportColumnKind.Check, EntityColumns.Check),
        ];
    }

    /// <summary>The columns an import needs: Entity Name, Entity Type, the custom columns, SISO Entity Type.</summary>
    public static IReadOnlyList<EntityExportColumn> ImportColumns(Workbook workbook) => Columns(workbook).Where(c => c.IsImported).ToList();

    /// <summary>Whether a file with these columns can be imported back (it has Entity Name, Entity Type and SISO Entity Type).</summary>
    public static bool CanImport(IEnumerable<EntityExportColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var kinds = columns.Select(c => c.Kind).ToHashSet();
        return kinds.Contains(EntityExportColumnKind.EntityName) && kinds.Contains(EntityExportColumnKind.EntityType)
            && kinds.Contains(EntityExportColumnKind.SisoEntityType);
    }

    /// <summary>
    /// The system's entities (or only <paramref name="entities"/>, e.g. the rows a filter shows) with the chosen columns,
    /// kept in sheet order whatever order they were chosen in.
    /// </summary>
    public static ExportTable Export(Workbook workbook, long systemId, IEnumerable<EntityExportColumn> columns, IEnumerable<NativeEntity>? entities = null)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(columns);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("The System No Longer Exists.", nameof(systemId));
        IReadOnlyList<EntityExportColumn> all = Columns(workbook);
        List<EntityExportColumn> chosen = all.Where(c => columns.Contains(c)).ToList();
        HashSet<NativeEntity>? only = entities?.ToHashSet();
        IReadOnlyList<CheckResult> checks = EntityCheck.EvaluateAll(system, workbook.SisoList);

        var rows = new List<IReadOnlyList<ExportCell>>();
        for (int i = 0; i < system.Entities.Count; i++)
        {
            NativeEntity entity = system.Entities[i];
            if (only is null || only.Contains(entity))
            {
                rows.Add(chosen.Select(c => Cell(workbook, entity, checks[i], c)).ToList());
            }
        }

        return new ExportTable(chosen.Select(c => c.Header).ToList(), rows, CodeColumns(chosen));
    }

    /// <summary>"Export Template": the header of the import columns only.</summary>
    public static ExportTable Template(Workbook workbook)
    {
        IReadOnlyList<EntityExportColumn> columns = ImportColumns(workbook);
        return new ExportTable(columns.Select(c => c.Header).ToList(), [], CodeColumns(columns));
    }

    /// <summary>The positions of Entity Type and SISO Entity Type, which Excel files keep as text.</summary>
    private static HashSet<int> CodeColumns(IReadOnlyList<EntityExportColumn> columns) =>
        Enumerable.Range(0, columns.Count)
            .Where(i => columns[i].Kind is EntityExportColumnKind.EntityType or EntityExportColumnKind.SisoEntityType)
            .ToHashSet();

    private static ExportCell Cell(Workbook workbook, NativeEntity entity, CheckResult check, EntityExportColumn column)
    {
        SisoEntry? entry = entity.SisoType is SisoEntityType code && workbook.SisoList.TryGet(code, out SisoEntry found) ? found : null;
        return column.Kind switch
        {
            EntityExportColumnKind.EntityName => new(entity.Name),
            EntityExportColumnKind.EntityType => new(entity.EntityType.Value),
            EntityExportColumnKind.Custom => CustomCell(workbook, entity, column.CustomColumnId!.Value),
            EntityExportColumnKind.SisoEntityType => new(entity.SisoText),
            EntityExportColumnKind.SisoName => new(entry is null ? string.Empty : SisoHierarchy.PathOf(workbook.SisoList, entry)),
            EntityExportColumnKind.SisoStatus => new(entry is null ? string.Empty : SisoStatusLabels.Of(workbook.SisoFieldNames.StatusOf(entry.Code, entry.IsDeprecated))),
            _ => new(check.Text),
        };
    }

    private static ExportCell CustomCell(Workbook workbook, NativeEntity entity, long columnId)
    {
        string value = entity.CustomValues.GetValueOrDefault(columnId, string.Empty);
        bool number = workbook.CustomColumns.FirstOrDefault(c => c.Id == columnId)?.Type == CustomColumnType.Number && value.Length > 0;
        return new ExportCell(value, number);
    }
}
