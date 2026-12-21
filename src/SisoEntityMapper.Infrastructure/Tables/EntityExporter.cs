using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Sheets;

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

    /// <summary>The columns an import reads: Entity Name, Entity Type, the custom columns, SISO Entity Type.</summary>
    public static IReadOnlyList<EntityExportColumn> ImportColumns(Workbook workbook) => Columns(workbook).Where(c => c.IsImported).ToList();

    /// <summary>Whether a file with these columns can be imported back (it has Entity Name and Entity Type).</summary>
    public static bool CanImport(IEnumerable<EntityExportColumn> columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var kinds = columns.Select(c => c.Kind).ToHashSet();
        return kinds.Contains(EntityExportColumnKind.EntityName) && kinds.Contains(EntityExportColumnKind.EntityType);
    }

    /// <summary>
    /// The system's entities (or only <paramref name="entities"/>, e.g. the rows a filter shows) with the chosen columns,
    /// kept in sheet order whatever order they were chosen in. <paramref name="grouped"/>: in the grouped sheet's order
    /// instead (Kind › Domain › Category of the mapped SISO type, names A–Z within a Category, no SISO type in the list
    /// last), each row with its group (<see cref="ExportTable.RowGroups"/>), which an Excel file shows as grey group rows.
    /// </summary>
    public static ExportTable Export(
        Workbook workbook, long systemId, IEnumerable<EntityExportColumn> columns, IEnumerable<NativeEntity>? entities = null, bool grouped = false)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(columns);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("This system no longer exists.", nameof(systemId));
        IReadOnlyList<EntityExportColumn> all = Columns(workbook);
        List<EntityExportColumn> chosen = all.Where(c => columns.Contains(c)).ToList();
        HashSet<NativeEntity>? only = entities?.ToHashSet();
        IReadOnlyList<CheckResult> checks = EntityCheck.EvaluateAll(system, workbook.SisoList);

        var picked = Enumerable.Range(0, system.Entities.Count).Where(i => only is null || only.Contains(system.Entities[i])).ToList();
        List<SisoGroup>? groups = null;
        if (grouped)
        {
            var sisoGroups = new SisoGroups(workbook.SisoList, workbook.SisoFieldNames);
            var groupOf = picked.ToDictionary(i => i, i => sisoGroups.Of(system.Entities[i].SisoType));
            picked = picked
                .OrderBy(i => groupOf[i].Order)
                .ThenBy(i => system.Entities[i].Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(i => i)
                .ToList();
            groups = picked.Select(i => groupOf[i]).ToList();
        }

        var rows = picked.Select(i => (IReadOnlyList<ExportCell>)chosen.Select(c => Cell(workbook, system.Entities[i], checks[i], c)).ToList()).ToList();
        return new ExportTable(chosen.Select(c => c.Header).ToList(), rows, CodeColumns(chosen), groups);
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
