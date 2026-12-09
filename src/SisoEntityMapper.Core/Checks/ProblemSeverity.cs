namespace SisoEntityMapper.Core.Checks;

public enum ProblemSeverity
{
    /// <summary>Missing or unknown SISO type (red).</summary>
    Error,

    /// <summary>Collision or custom-entry issue (amber).</summary>
    Warning,
}
