namespace SisoEntityMapper.Core.Mapping;

/// <summary>
/// Which systems map each SISO code directly (an entity whose SISO type equals the code).
/// Fallback targets and fallback-rule coverage do not count. Build once per change, never per row.
/// </summary>
public sealed class UsageIndex
{
    private static readonly IReadOnlyList<SimulationSystem> s_none = [];
    private readonly Dictionary<SisoEntityType, List<SimulationSystem>> _systemsByCode;

    private UsageIndex(Dictionary<SisoEntityType, List<SimulationSystem>> systemsByCode)
    {
        _systemsByCode = systemsByCode;
    }

    /// <summary>Codes used by at least one system.</summary>
    public IEnumerable<SisoEntityType> UsedCodes => _systemsByCode.Keys;

    public static UsageIndex Build(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var systemsByCode = new Dictionary<SisoEntityType, List<SimulationSystem>>();
        foreach (SimulationSystem system in workbook.Systems)
        {
            foreach (NativeEntity entity in system.Entities)
            {
                if (entity.IsFallbackTarget || entity.SisoType is not SisoEntityType code)
                {
                    continue;
                }

                if (!systemsByCode.TryGetValue(code, out List<SimulationSystem>? systems))
                {
                    systems = [];
                    systemsByCode.Add(code, systems);
                }

                if (!systems.Contains(system))
                {
                    systems.Add(system);
                }
            }
        }

        return new UsageIndex(systemsByCode);
    }

    /// <summary>Systems that map the code directly, in sheet order.</summary>
    public IReadOnlyList<SimulationSystem> SystemsUsing(SisoEntityType code) =>
        _systemsByCode.TryGetValue(code, out List<SimulationSystem>? systems) ? systems : s_none;

    public bool IsUsed(SisoEntityType code) => _systemsByCode.ContainsKey(code);

    public bool IsUsedBy(SisoEntityType code, long systemId) =>
        _systemsByCode.TryGetValue(code, out List<SimulationSystem>? systems) && systems.Exists(s => s.Id == systemId);
}
