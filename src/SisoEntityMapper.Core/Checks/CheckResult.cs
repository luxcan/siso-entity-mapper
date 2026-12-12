namespace SisoEntityMapper.Core.Checks;

/// <summary>The Check column value for one system row; <see cref="Text"/> is the Title Case display text.</summary>
public sealed record CheckResult(CheckKind Kind, string Text)
{
    /// <summary>Tagged or not, as used by the SISO Tag filter.</summary>
    public TagState TagState => Kind is CheckKind.NotMapped or CheckKind.NotInList ? TagState.Untagged : TagState.Tagged;
}
