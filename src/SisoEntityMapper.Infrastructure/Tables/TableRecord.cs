namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>One record of a CSV or Excel file and where it starts (CSV line or Excel row, 1-based), for error messages.</summary>
/// <param name="LineNumber">The CSV line or Excel row the record starts on.</param>
/// <param name="Fields">The record's cells, in column order.</param>
/// <param name="Merged">An Excel row whose first cell is merged across the row (a grouped export's grey group row).</param>
internal sealed record TableRecord(int LineNumber, IReadOnlyList<string> Fields, bool Merged = false);
