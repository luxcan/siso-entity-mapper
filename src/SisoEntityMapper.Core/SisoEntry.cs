namespace SisoEntityMapper.Core;

/// <summary>One row of the SISO Entity List: from the SISO-REF-010 import, or added by the user.</summary>
public sealed record SisoEntry(SisoEntityType Code, string Name, SisoSource Source)
{
    public bool IsCustom => Source == SisoSource.Custom;

    /// <summary>SISO marks the code as deprecated (superseded). It stays valid so existing mappings still resolve.</summary>
    public bool IsDeprecated { get; init; }
}
