namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// The rows of an entity import file, or every problem found. Rows are only usable when there are no errors.
/// <see cref="SkippedHeaders"/> are the file's columns the import does not know, which it leaves out.
/// </summary>
public sealed record EntityImportResult(IReadOnlyList<EntityImportRow> Rows, IReadOnlyList<string> Errors, IReadOnlyList<string> SkippedHeaders)
{
    public EntityImportResult(IReadOnlyList<EntityImportRow> rows, IReadOnlyList<string> errors)
        : this(rows, errors, [])
    {
    }

    public bool IsValid => Errors.Count == 0;
}
