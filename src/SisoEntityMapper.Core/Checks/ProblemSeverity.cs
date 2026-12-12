namespace SisoEntityMapper.Core.Checks;

public enum ProblemSeverity
{
    /// <summary>A SISO type that is not in the SISO Entity List (red).</summary>
    Error,

    /// <summary>A value that is not a number, or a custom-entry issue (amber).</summary>
    Warning,
}
