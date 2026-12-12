namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>One validated entity from an import file (its CSV line or Excel row). Custom values are keyed by custom column id; blanks are left out.</summary>
public sealed record EntityImportRow(
    int LineNumber,
    string Name,
    string EntityType,
    string SisoText,
    IReadOnlyDictionary<long, string> CustomValues);
