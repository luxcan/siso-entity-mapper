namespace SisoEntityMapper.Core.Mapping;

/// <summary>Status bar counts for the visible SISO-type rows (fallback rule rows are not counted).</summary>
public sealed record MappingSummary(int MappedTypes, int FallbackCells, int NotMappedCells, int OverriddenCells)
{
    public static MappingSummary For(IEnumerable<MappingRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        List<MappingRow> typeRows = rows.Where(r => !r.IsRule).ToList();
        List<MappingCell> cells = typeRows.SelectMany(r => r.Cells).ToList();
        return new MappingSummary(
            typeRows.Count,
            cells.Count(c => c.Kind == MappingKind.Fallback),
            cells.Count(c => c.Kind == MappingKind.NotMapped),
            cells.Count(c => c.Kind == MappingKind.Override));
    }

    public string Text =>
        $"{MappedTypes} Mapped SISO Types · {FallbackCells} Fallback Cells · {NotMappedCells} Not Mapped · {OverriddenCells} Overridden";
}
