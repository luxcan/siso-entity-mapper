namespace SisoEntityMapper.Infrastructure.Csv;

/// <summary>One CSV record and the file line it starts on (1-based), for error messages.</summary>
internal sealed record CsvRecord(int LineNumber, IReadOnlyList<string> Fields);
