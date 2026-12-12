namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>A system's mapping file, and why it cannot be written yet (while there are problems, only for previewing).</summary>
public sealed record MappingFileExport(ExportTable Table, IReadOnlyList<string> Problems)
{
    public bool CanExport => Problems.Count == 0;
}
