namespace SisoEntityMapper.Infrastructure.Csv;

/// <summary>One validated entity from a CSV file. Custom values are keyed by custom column id; blanks are left out.</summary>
public sealed record EntityCsvRow(
    int LineNumber,
    string Name,
    string EntityType,
    string SisoText,
    bool IsFallbackTarget,
    IReadOnlyDictionary<long, string> CustomValues);
