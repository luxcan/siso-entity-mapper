namespace SisoEntityMapper.Core.Mapping;

/// <summary>
/// Resolves what each system shows for each SISO type. First match wins:
/// override, direct mapping (first in sheet order; more than one is a collision), most specific fallback rule, not mapped.
/// </summary>
public static class MappingResolver
{
    /// <summary>One row per SISO type used directly by at least one system (sorted by code), then one row per fallback rule.</summary>
    public static IReadOnlyList<MappingRow> BuildRows(Workbook workbook, UsageIndex usage)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(usage);

        var rows = new List<MappingRow>();
        foreach (SisoEntityType code in usage.UsedCodes.Order())
        {
            workbook.SisoList.TryGet(code, out SisoEntry entry);
            List<MappingCell> cells = workbook.Systems.Select(s => Resolve(workbook, code, s)).ToList();
            rows.Add(new MappingRow(code, entry, null, cells));
        }

        foreach (FallbackRule rule in workbook.FallbackRules)
        {
            List<MappingCell> cells = workbook.Systems.Select(s => RuleCell(rule, s)).ToList();
            rows.Add(new MappingRow(null, null, rule, cells));
        }

        return rows;
    }

    public static MappingCell Resolve(Workbook workbook, SisoEntityType code, SimulationSystem system)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(system);

        List<NativeEntity> direct = system.Entities
            .Where(e => !e.IsFallbackTarget && e.SisoType == code)
            .ToList();

        if (workbook.TryGetOverride(code, system.Id, out MappingOverride chosen)
            && system.FindEntity(chosen.EntityId) is NativeEntity chosenEntity)
        {
            return new MappingCell(MappingKind.Override, chosenEntity, null, direct.Count);
        }

        if (direct.Count > 0)
        {
            return new MappingCell(MappingKind.Direct, direct[0], null, direct.Count);
        }

        FallbackRule? rule = workbook.FallbackRules
            .Where(r => r.Pattern.Matches(code) && r.EntityBySystem.ContainsKey(system.Id))
            .MaxBy(r => r.Pattern.Specificity);

        return rule is not null && system.FindEntity(rule.EntityBySystem[system.Id]) is NativeEntity fallback
            ? new MappingCell(MappingKind.Fallback, fallback, rule.Pattern, 0)
            : MappingCell.NotMapped;
    }

    private static MappingCell RuleCell(FallbackRule rule, SimulationSystem system) =>
        rule.EntityBySystem.TryGetValue(system.Id, out long entityId) && system.FindEntity(entityId) is NativeEntity entity
            ? new MappingCell(MappingKind.Direct, entity, null, 1)
            : MappingCell.NotMapped;
}
