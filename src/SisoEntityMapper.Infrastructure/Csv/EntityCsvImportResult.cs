namespace SisoEntityMapper.Infrastructure.Csv;

/// <summary>The rows of an entity CSV file, or every problem found. Rows are only usable when there are no errors.</summary>
public sealed record EntityCsvImportResult(IReadOnlyList<EntityCsvRow> Rows, IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
