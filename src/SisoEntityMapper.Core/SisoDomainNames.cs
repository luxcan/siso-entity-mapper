namespace SisoEntityMapper.Core;

/// <summary>
/// A SISO-REF-010 domain table and the Kinds it applies to, e.g. Platform Domain for Kinds 1, 3–5 and 7–9; with the
/// values SISO marks deprecated (none when not given).
/// </summary>
public sealed record SisoDomainNames(IReadOnlySet<int> Kinds, IReadOnlyDictionary<int, string> Names, IReadOnlySet<int>? Deprecated = null)
{
    public IReadOnlySet<int> DeprecatedValues => Deprecated ?? new HashSet<int>();
}
