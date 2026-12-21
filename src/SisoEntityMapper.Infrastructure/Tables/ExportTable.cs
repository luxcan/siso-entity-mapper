using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// What an export writes: a header row, then one row per item, each row as long as the header.
/// <see cref="TextColumns"/> (by index) hold codes such as entity types: Excel files format them as text, so a code
/// typed into them later stays as typed instead of becoming a time or losing its leading zeros.
/// <see cref="RowGroups"/>, when set, has each row's Kind › Domain › Category group (one per row, rows already in group
/// order): an Excel file then puts a grey group row before each group, which Excel's outline collapses and expands.
/// </summary>
public sealed record ExportTable(
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<ExportCell>> Rows,
    IReadOnlySet<int>? TextColumns = null,
    IReadOnlyList<SisoGroup>? RowGroups = null);
