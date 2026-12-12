namespace SisoEntityMapper.Core;

/// <summary>
/// The names SISO-REF-010 gives the first three fields of an entity type: Kind (1 Platform, 2 Munition …), Domain, whose
/// table depends on the Kind (Land, Air … for platforms; Anti-Air, Anti-Armor … for munitions), and Country
/// (225 United States of America (USA) …), with the values SISO marks deprecated. Category and below are named by the
/// SISO Entity List itself.
/// </summary>
public sealed class SisoFieldNames
{
    public SisoFieldNames(
        IReadOnlyDictionary<int, string> kinds,
        IReadOnlyList<SisoDomainNames> domains,
        IReadOnlyDictionary<int, string> countries,
        IReadOnlySet<int>? deprecatedKinds = null,
        IReadOnlySet<int>? deprecatedCountries = null)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(domains);
        ArgumentNullException.ThrowIfNull(countries);
        Kinds = kinds;
        Domains = domains;
        Countries = countries;
        DeprecatedKinds = deprecatedKinds ?? new HashSet<int>();
        DeprecatedCountries = deprecatedCountries ?? new HashSet<int>();
    }

    public IReadOnlySet<int> DeprecatedKinds { get; }

    public IReadOnlySet<int> DeprecatedCountries { get; }

    public static SisoFieldNames Empty { get; } = new(new Dictionary<int, string>(), [], new Dictionary<int, string>());

    public IReadOnlyDictionary<int, string> Kinds { get; }

    /// <summary>One table per group of Kinds it applies to.</summary>
    public IReadOnlyList<SisoDomainNames> Domains { get; }

    public IReadOnlyDictionary<int, string> Countries { get; }

    public bool IsEmpty => Kinds.Count == 0 && Domains.Count == 0 && Countries.Count == 0;

    public string? KindName(int kind) => Kinds.GetValueOrDefault(kind);

    /// <summary>The domain's name in the table for <paramref name="kind"/>; null when no table covers that kind or value.</summary>
    public string? DomainName(int kind, int domain) =>
        Domains.FirstOrDefault(d => d.Kinds.Contains(kind))?.Names.GetValueOrDefault(domain);

    public string? CountryName(int country) => Countries.GetValueOrDefault(country);

    public bool IsDomainDeprecated(int kind, int domain) =>
        Domains.FirstOrDefault(d => d.Kinds.Contains(kind))?.DeprecatedValues.Contains(domain) == true;

    /// <summary>
    /// The type's status: <see cref="SisoStatus.Deprecated"/> when SISO deprecates the type itself
    /// (<paramref name="isTypeDeprecated"/>), else whether its Kind, Domain or Country value is deprecated, else current.
    /// </summary>
    public SisoStatus StatusOf(SisoEntityType code, bool isTypeDeprecated) =>
        isTypeDeprecated ? SisoStatus.Deprecated
        : DeprecatedKinds.Contains(code.Kind) ? SisoStatus.KindDeprecated
        : IsDomainDeprecated(code.Kind, code.Domain) ? SisoStatus.DomainDeprecated
        : DeprecatedCountries.Contains(code.Country) ? SisoStatus.CountryDeprecated
        : SisoStatus.Current;
}
