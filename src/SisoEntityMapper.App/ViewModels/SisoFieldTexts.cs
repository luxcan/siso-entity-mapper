using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>How a SISO code's field values read wherever the app names them (details pane, autocomplete).</summary>
public static class SisoFieldTexts
{
    /// <summary>
    /// The country's SISO-REF-010 name, e.g. "Australia (AUS)"; Country 0 reads "No country". Null while the Country
    /// table is not read yet, or for a value it does not list.
    /// </summary>
    public static string? CountryOf(SisoFieldNames names, int country)
    {
        ArgumentNullException.ThrowIfNull(names);
        return country == 0 && names.CountryName(0) is not null ? Strings.DetailsNoCountry : names.CountryName(country);
    }
}
