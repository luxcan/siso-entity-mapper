namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>A column a system export can include; <see cref="CustomColumnId"/> is set for custom columns.</summary>
public sealed record EntityExportColumn(EntityExportColumnKind Kind, string Header, long? CustomColumnId = null)
{
    /// <summary>The import reads it back (Kind, Domain, Category, SISO Name, SISO Status and Check are worked out, so it skips them).</summary>
    public bool IsImported => Kind is EntityExportColumnKind.EntityName or EntityExportColumnKind.EntityType
        or EntityExportColumnKind.Custom or EntityExportColumnKind.SisoEntityType;
}
