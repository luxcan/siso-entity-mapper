namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>One record of a CSV or Excel file and where it starts (CSV line or Excel row, 1-based), for error messages.</summary>
internal sealed record TableRecord(int LineNumber, IReadOnlyList<string> Fields);
