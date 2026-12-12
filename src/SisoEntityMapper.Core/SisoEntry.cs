namespace SisoEntityMapper.Core;

/// <summary>One row of the SISO Entity List: from the SISO-REF-010 import, or added by the user.</summary>
public sealed record SisoEntry(SisoEntityType Code, string Name, SisoSource Source)
{
    /// <summary>Between the levels of an imported name, e.g. "Motorcycle › Generic Sport/Street (Mid-Size)".</summary>
    public const string NameSeparator = " › ";

    public bool IsCustom => Source == SisoSource.Custom;

    /// <summary>The last level of a name: "Motorcycle › Generic Sport/Street (Mid-Size)" → "Generic Sport/Street (Mid-Size)".</summary>
    public static string OwnNameOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int at = name.LastIndexOf(NameSeparator, StringComparison.Ordinal);
        return at < 0 ? name : name[(at + NameSeparator.Length)..];
    }

    /// <summary>SISO marks the code as deprecated (superseded). It stays valid so existing mappings still resolve.</summary>
    public bool IsDeprecated { get; init; }
}
