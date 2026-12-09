namespace SisoEntityMapper.Core.Search;

public enum UsageTag
{
    None,

    /// <summary>The current system already uses the code; picking it would collide.</summary>
    UsedHere,

    /// <summary>Other systems use the code.</summary>
    UsedElsewhere,
}
