namespace SisoEntityMapper.Core.Mapping;

/// <summary>What one system shows for one SISO type (or fallback rule) on the SISO Mapping sheet.</summary>
public sealed record MappingCell(MappingKind Kind, NativeEntity? Entity, SisoPattern? ViaRule, int CandidateCount)
{
    public static MappingCell NotMapped { get; } = new(MappingKind.NotMapped, null, null, 0);

    /// <summary>More than one entity of the system has this SISO type and no override chose one.</summary>
    public bool IsUnresolvedCollision => Kind == MappingKind.Direct && CandidateCount > 1;

    /// <summary>Entity Name cell text, identical on every sheet.</summary>
    public string DisplayText => Kind switch
    {
        MappingKind.Override when CandidateCount > 1 => $"{Entity!.Name}  (Chosen Of {CandidateCount})",
        MappingKind.Direct when CandidateCount > 1 => $"{Entity!.Name}  (Collision: {CandidateCount} Candidates)",
        MappingKind.Fallback when ViaRule is not null => $"{Entity!.Name}  (rule {ViaRule.ToShortString()})",
        MappingKind.NotMapped => "Not Mapped",
        _ => Entity!.Name,
    };

    /// <summary>The system's own entity type of the shown entity; empty when not mapped.</summary>
    public string EntityTypeText => Entity?.EntityType.Value ?? string.Empty;
}
