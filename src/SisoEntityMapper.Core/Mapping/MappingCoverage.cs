namespace SisoEntityMapper.Core.Mapping;

/// <summary>
/// One row of the SISO Mapping sheet: a SISO entity type that at least one entity maps to, and per system (in tab
/// order) every entity of that system that maps to it, in sheet order. Several entities may share a type.
/// </summary>
public sealed record MappingCoverage(SisoEntityType Code, SisoEntry? Entry, IReadOnlyList<IReadOnlyList<NativeEntity>> EntitiesBySystem)
{
    /// <summary>In how many systems the type is mapped.</summary>
    public int SystemsMapped => EntitiesBySystem.Count(e => e.Count > 0);

    /// <summary>Mapped in every system.</summary>
    public bool IsInEverySystem => SystemsMapped == EntitiesBySystem.Count;

    /// <summary>A row per SISO type used by at least one entity, by code.</summary>
    public static IReadOnlyList<MappingCoverage> Build(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        IReadOnlyList<SimulationSystem> systems = workbook.Systems;
        return systems
            .SelectMany(s => s.Entities)
            .Select(e => e.SisoType)
            .OfType<SisoEntityType>()
            .Distinct()
            .Order()
            .Select(code => new MappingCoverage(
                code,
                workbook.SisoList.TryGet(code, out SisoEntry entry) ? entry : null,
                systems.Select(s => (IReadOnlyList<NativeEntity>)s.Entities.Where(e => e.SisoType == code).ToList()).ToList()))
            .ToList();
    }
}
