namespace SisoEntityMapper.Core.Checks;

/// <summary>For the SISO Tag filter. Fallback targets are never counted as untagged.</summary>
public enum TagState
{
    Tagged,
    Untagged,
    FallbackTarget,
}
