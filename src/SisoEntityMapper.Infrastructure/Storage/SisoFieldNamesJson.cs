using System.Text.Json;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>The SISO field names as one workbook setting (JSON), so a workbook keeps the names of the file it imported.</summary>
internal static class SisoFieldNamesJson
{
    public static string Write(SisoFieldNames names) => JsonSerializer.Serialize(new Stored(
        new Dictionary<int, string>(names.Kinds),
        names.Domains.Select(d => new StoredDomain([.. d.Kinds.Order()], new Dictionary<int, string>(d.Names), [.. d.DeprecatedValues.Order()])).ToList(),
        new Dictionary<int, string>(names.Countries),
        [.. names.DeprecatedKinds.Order()],
        [.. names.DeprecatedCountries.Order()]));

    /// <summary>
    /// The stored names; none when the setting cannot be read. They only label the details pane and are read again on the
    /// next SISO-REF-010 import (the app fills them from its bundled file meanwhile), so a damaged setting must never make
    /// the workbook unopenable.
    /// </summary>
    public static SisoFieldNames ReadOrEmpty(string json)
    {
        Stored? stored;
        try
        {
            stored = JsonSerializer.Deserialize<Stored>(json);
        }
        catch (JsonException)
        {
            return SisoFieldNames.Empty;
        }

        if (stored is null)
        {
            return SisoFieldNames.Empty;
        }

        return new SisoFieldNames(
            stored.Kinds ?? [],
            (stored.Domains ?? []).Select(d => new SisoDomainNames(new HashSet<int>(d.Kinds ?? []), d.Names ?? [], new HashSet<int>(d.Deprecated ?? []))).ToList(),
            stored.Countries ?? [],
            new HashSet<int>(stored.DeprecatedKinds ?? []),
            new HashSet<int>(stored.DeprecatedCountries ?? []));
    }

    // Deprecated lists were added later: a setting saved before them reads as "none deprecated".
    private sealed record Stored(
        Dictionary<int, string>? Kinds, List<StoredDomain>? Domains, Dictionary<int, string>? Countries, List<int>? DeprecatedKinds, List<int>? DeprecatedCountries);

    private sealed record StoredDomain(List<int>? Kinds, Dictionary<int, string>? Names, List<int>? Deprecated);
}
