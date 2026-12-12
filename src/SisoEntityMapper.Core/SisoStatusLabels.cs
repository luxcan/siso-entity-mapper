namespace SisoEntityMapper.Core;

/// <summary>How a <see cref="SisoStatus"/> reads, in the app's Status columns and in exported CSV files alike.</summary>
public static class SisoStatusLabels
{
    public static string Of(SisoStatus status) => status switch
    {
        SisoStatus.Deprecated => "Deprecated",
        SisoStatus.KindDeprecated => "Kind Deprecated",
        SisoStatus.DomainDeprecated => "Domain Deprecated",
        SisoStatus.CountryDeprecated => "Country Deprecated",
        _ => "Current",
    };
}
