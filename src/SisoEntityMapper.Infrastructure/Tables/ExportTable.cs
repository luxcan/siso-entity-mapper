namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// What an export writes: a header row, then one row per item, each row as long as the header.
/// <see cref="TextColumns"/> (by index) hold codes such as entity types: Excel files format them as text, so a code
/// typed into them later stays as typed instead of becoming a time or losing its leading zeros.
/// </summary>
public sealed record ExportTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<ExportCell>> Rows, IReadOnlySet<int>? TextColumns = null);
