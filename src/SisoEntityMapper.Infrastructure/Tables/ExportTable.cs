namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>What an export writes: a header row, then one row per item, each row as long as the header.</summary>
public sealed record ExportTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<ExportCell>> Rows);
