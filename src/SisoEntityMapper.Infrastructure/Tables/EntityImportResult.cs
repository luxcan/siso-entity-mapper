namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>The rows of an entity import file, or every problem found. Rows are only usable when there are no errors.</summary>
public sealed record EntityImportResult(IReadOnlyList<EntityImportRow> Rows, IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}
