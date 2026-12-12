using System.Globalization;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>How a <see cref="SisoStatus"/> reads in the Status column and the details pane, and the hover text that says why.</summary>
public static class SisoStatusTexts
{
    /// <summary>"Current", "Deprecated", "Country Deprecated" … (the same words as an exported CSV file).</summary>
    public static string Of(SisoStatus status) => SisoStatusLabels.Of(status);

    /// <summary>Why, e.g. "Country 263 (Baker Island (United States)) is deprecated in SISO-REF-010."; empty for a current type.</summary>
    public static string TipOf(SisoStatus status, SisoEntityType code, SisoFieldNames names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return status switch
        {
            SisoStatus.Deprecated => Strings.StatusDeprecatedTip,
            SisoStatus.KindDeprecated => Format(Strings.StatusKindDeprecatedTip, code.Kind, names.KindName(code.Kind)),
            SisoStatus.DomainDeprecated => Format(Strings.StatusDomainDeprecatedTip, code.Domain, names.DomainName(code.Kind, code.Domain)),
            SisoStatus.CountryDeprecated => Format(Strings.StatusCountryDeprecatedTip, code.Country, names.CountryName(code.Country)),
            _ => string.Empty,
        };
    }

    private static string Format(string format, int value, string? name) =>
        string.Format(CultureInfo.CurrentCulture, format, value, name ?? Strings.DetailsNoName);
}
