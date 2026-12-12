using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// A stored SISO name split for display: the entity's own name, and the levels above it, e.g.
/// "Motorcycle › Generic Sport/Street (Mid-Size)" → Parent "Motorcycle", Own "Generic Sport/Street (Mid-Size)".
/// </summary>
public readonly record struct SisoNameParts(string Parent, string Own)
{
    public static SisoNameParts Of(string? fullName)
    {
        string name = fullName ?? string.Empty;
        int at = name.LastIndexOf(SisoEntry.NameSeparator, StringComparison.Ordinal);
        return at < 0
            ? new SisoNameParts(string.Empty, name)
            : new SisoNameParts(name[..at], name[(at + SisoEntry.NameSeparator.Length)..]);
    }
}
