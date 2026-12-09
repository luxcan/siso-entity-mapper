namespace SisoEntityMapper.Core.Mapping;

/// <summary>
/// One row of the SISO Mapping sheet: either a SISO type used by at least one system, or a fallback rule.
/// <see cref="Cells"/> has one entry per system, in sheet order.
/// </summary>
public sealed record MappingRow(SisoEntityType? Code, SisoEntry? Entry, FallbackRule? Rule, IReadOnlyList<MappingCell> Cells)
{
    public bool IsRule => Rule is not null;

    public bool IsCustom => Entry?.IsCustom == true;
}
