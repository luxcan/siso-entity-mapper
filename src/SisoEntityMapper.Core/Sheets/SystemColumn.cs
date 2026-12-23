namespace SisoEntityMapper.Core.Sheets;

/// <summary>What a system sheet's column shows, in the order a new system has them.</summary>
public enum SystemColumnKind
{
    EntityName,
    EntityType,

    /// <summary>One of the system's custom columns.</summary>
    Custom,
    SisoEntityType,
    SisoName,
    SisoStatus,
    Check,
}

/// <summary>A column of a system sheet; <see cref="CustomColumnId"/> is set for custom columns.</summary>
public readonly record struct SystemColumn(SystemColumnKind Kind, long? CustomColumnId = null)
{
    /// <summary>The user types in it; the others are worked out.</summary>
    public bool IsEditable => Kind is SystemColumnKind.EntityName or SystemColumnKind.EntityType or SystemColumnKind.Custom or SystemColumnKind.SisoEntityType;
}
