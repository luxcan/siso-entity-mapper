namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>
/// The good rows of an entity import file, and every problem found in the others (or in the file itself: then no rows).
/// <see cref="SkippedHeaders"/> are the file's columns the import does not know, which it leaves out.
/// </summary>
public sealed record EntityImportResult(IReadOnlyList<EntityImportRow> Rows, IReadOnlyList<string> Errors, IReadOnlyList<string> SkippedHeaders)
{
    public EntityImportResult(IReadOnlyList<EntityImportRow> rows, IReadOnlyList<string> errors)
        : this(rows, errors, [])
    {
    }

    /// <summary>How many rows are left out for their problems; a row can have several.</summary>
    public int SkippedRows { get; init; }

    /// <summary>Nothing in the file is wrong.</summary>
    public bool IsValid => Errors.Count == 0;
}
