using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// A system sheet's export: the chosen columns, in the order the sheet shows them (custom columns with units; Kind, Domain and
/// Category, which the sheet has as dividers, come before SISO Entity Type), for every entity of the system. A file with
/// Entity Name, Entity Type and SISO Entity Type reads back through <see cref="EntityImporter"/>.
/// </summary>
public static class EntityExporter
{
    /// <summary>Every column a system can export, in sheet order.</summary>
    public static IReadOnlyList<EntityExportColumn> Columns(SimulationSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return system.Columns.SelectMany(c => ExportColumns(system, c)).ToList();
    }

    private static IEnumerable<EntityExportColumn> ExportColumns(SimulationSystem system, SystemColumn column) => column.Kind switch
    {
        SystemColumnKind.EntityName => [new(EntityExportColumnKind.EntityName, EntityColumns.EntityName)],
        SystemColumnKind.EntityType => [new(EntityExportColumnKind.EntityType, EntityColumns.EntityType)],
        SystemColumnKind.Custom => [new(EntityExportColumnKind.Custom, system.FindCustomColumn(column.CustomColumnId!.Value)!.HeaderText, column.CustomColumnId)],
        SystemColumnKind.SisoEntityType =>
        [
            new(EntityExportColumnKind.Kind, EntityColumns.Kind),
            new(EntityExportColumnKind.Domain, EntityColumns.Domain),
            new(EntityExportColumnKind.Category, EntityColumns.Category),
            new(EntityExportColumnKind.SisoEntityType, EntityColumns.SisoEntityType),
        ],
        SystemColumnKind.SisoName => [new(EntityExportColumnKind.SisoName, EntityColumns.SisoName)],
        SystemColumnKind.SisoStatus => [new(EntityExportColumnKind.SisoStatus, EntityColumns.SisoStatus)],
        _ => [new(EntityExportColumnKind.Check, EntityColumns.Check)],
    };

    /// <summary>The columns an import reads: Entity Name, Entity Type, the custom columns, SISO Entity Type.</summary>
    public static IReadOnlyList<EntityExportColumn> ImportColumns(SimulationSystem system) => Columns(system).Where(c => c.IsImported).ToList();

    /// <summary>
    /// Every entity of the system with the chosen columns, kept in sheet order whatever order they were chosen in.
    /// Kind, Domain and Category name the groups of the mapped SISO type, as the grouped sheet's group rows do (empty when
    /// it is not in the list). <paramref name="grouped"/>: in the grouped sheet's order instead (Kind › Domain › Category,
    /// names A–Z within a Category, no SISO type in the list last), each row with its group
    /// (<see cref="ExportTable.RowGroups"/>), which an Excel file shows as grey group rows.
    /// </summary>
    public static ExportTable Export(Workbook workbook, long systemId, IEnumerable<EntityExportColumn> columns, bool grouped = false)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(columns);
        SimulationSystem system = workbook.FindSystem(systemId) ?? throw new ArgumentException("This system no longer exists.", nameof(systemId));
        IReadOnlyList<EntityExportColumn> all = Columns(system);
        List<EntityExportColumn> chosen = all.Where(c => columns.Contains(c)).ToList();
        IReadOnlyList<CheckResult> checks = EntityCheck.EvaluateAll(system, workbook.SisoList);
        var sisoGroups = new SisoGroups(workbook.SisoList, workbook.SisoFieldNames);
        List<SisoGroup> groupOf = system.Entities.Select(e => sisoGroups.Of(e.SisoType)).ToList();

        List<int> picked = Enumerable.Range(0, system.Entities.Count).ToList();
        if (grouped)
        {
            picked = picked
                .OrderBy(i => groupOf[i].Order)
                .ThenBy(i => system.Entities[i].Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(i => i)
                .ToList();
        }

        var rows = picked
            .Select(i => (IReadOnlyList<ExportCell>)chosen.Select(c => Cell(workbook, system, system.Entities[i], checks[i], groupOf[i], c)).ToList())
            .ToList();
        return new ExportTable(chosen.Select(c => c.Header).ToList(), rows, CodeColumns(chosen), grouped ? picked.Select(i => groupOf[i]).ToList() : null);
    }

    /// <summary>"Export Template": the header of the import columns only.</summary>
    public static ExportTable Template(SimulationSystem system)
    {
        IReadOnlyList<EntityExportColumn> columns = ImportColumns(system);
        return new ExportTable(columns.Select(c => c.Header).ToList(), [], CodeColumns(columns));
    }

    /// <summary>The positions of Entity Type and SISO Entity Type, which Excel files keep as text.</summary>
    private static HashSet<int> CodeColumns(IReadOnlyList<EntityExportColumn> columns) =>
        Enumerable.Range(0, columns.Count)
            .Where(i => columns[i].Kind is EntityExportColumnKind.EntityType or EntityExportColumnKind.SisoEntityType)
            .ToHashSet();

    private static ExportCell Cell(Workbook workbook, SimulationSystem system, NativeEntity entity, CheckResult check, SisoGroup group, EntityExportColumn column)
    {
        SisoEntry? entry = entity.SisoType is SisoEntityType code && workbook.SisoList.TryGet(code, out SisoEntry found) ? found : null;
        return column.Kind switch
        {
            EntityExportColumnKind.EntityName => new(entity.Name),
            EntityExportColumnKind.EntityType => new(entity.EntityType.Value),
            EntityExportColumnKind.Custom => CustomCell(system, entity, column.CustomColumnId!.Value),
            EntityExportColumnKind.Kind => new(group.IsNotListed ? string.Empty : group.KindLabel),
            EntityExportColumnKind.Domain => new(group.DomainLabel),
            EntityExportColumnKind.Category => new(group.CategoryLabel),
            EntityExportColumnKind.SisoEntityType => new(entity.SisoText),
            EntityExportColumnKind.SisoName => new(entry is null ? string.Empty : SisoHierarchy.PathOf(workbook.SisoList, entry)),
            EntityExportColumnKind.SisoStatus => new(entry is null ? string.Empty : SisoStatusLabels.Of(workbook.SisoFieldNames.StatusOf(entry.Code, entry.IsDeprecated))),
            _ => new(check.Text),
        };
    }

    private static ExportCell CustomCell(SimulationSystem system, NativeEntity entity, long columnId)
    {
        string value = entity.CustomValues.GetValueOrDefault(columnId, string.Empty);
        bool number = system.FindCustomColumn(columnId)?.Type == CustomColumnType.Number && value.Length > 0;
        return new ExportCell(value, number);
    }
}
