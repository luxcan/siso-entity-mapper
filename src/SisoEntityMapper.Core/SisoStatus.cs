namespace SisoEntityMapper.Core;

/// <summary>
/// Whether SISO-REF-010 still stands behind an entity type: the type itself may be deprecated, or one of the values of
/// its Kind, Domain or Country (e.g. a country SISO has retired) while the type is not.
/// </summary>
public enum SisoStatus
{
    Current,
    Deprecated,
    KindDeprecated,
    DomainDeprecated,
    CountryDeprecated,
}
