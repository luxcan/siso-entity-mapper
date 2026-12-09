namespace SisoEntityMapper.Core.Checks;

/// <summary>The Check column value for one system row; <see cref="Text"/> is the Title Case display text.</summary>
public sealed record CheckResult(CheckKind Kind, string Text, int? CollisionRow = null)
{
    /// <summary>Tagged / untagged / fallback target, as used by the SISO Tag filter.</summary>
    public TagState TagState => Kind switch
    {
        CheckKind.FallbackTarget => TagState.FallbackTarget,
        CheckKind.NoSisoType or CheckKind.NotInList => TagState.Untagged,
        _ => TagState.Tagged,
    };
}
