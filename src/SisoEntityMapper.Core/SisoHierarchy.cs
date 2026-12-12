namespace SisoEntityMapper.Core;

/// <summary>
/// The SISO Entity List as a tree, by code: an entry's parent is the nearest entry above it, found by clearing its
/// deepest set field from Extra up to Subcategory, e.g. 1:1:0:80:2:0:0 → 1:1:0:80:0:0:0 "Motorcycle". Kind, Domain,
/// Country and Category are never cleared: 0 there is a value of its own ("Other"), so categories are the roots, grouped
/// by Kind, Domain and Country (which the SISO-REF-010 tables name).
/// </summary>
public static class SisoHierarchy
{
    private const int CountryField = 2;
    private const int SubcategoryField = 4;
    private const int ExtraField = 6;

    /// <summary>The codes above <paramref name="code"/>, nearest first, whether or not they are in the list.</summary>
    public static IEnumerable<SisoEntityType> AncestorCodes(SisoEntityType code)
    {
        for (int field = ExtraField; field >= SubcategoryField; field--)
        {
            if (code.FieldAt(field) != 0)
            {
                code = code.WithField(field, 0);
                yield return code;
            }
        }
    }

    /// <summary>The nearest entry above <paramref name="code"/> in the list, or null.</summary>
    public static SisoEntry? Parent(SisoEntityList list, SisoEntityType code)
    {
        ArgumentNullException.ThrowIfNull(list);
        foreach (SisoEntityType ancestor in AncestorCodes(code))
        {
            if (list.TryGet(ancestor, out SisoEntry entry))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>
    /// The entry's whole name: an imported entry's as SISO-REF-010 gives it; a custom entry's own name under its parent's
    /// whole name (worked out now, so it follows renames above it), e.g. "Motorcycle › Generic Sport/Street (Mid-Size) › Trainer".
    /// </summary>
    public static string PathOf(SisoEntityList list, SisoEntry entry)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsCustom && Parent(list, entry.Code) is { } parent
            ? PathOf(list, parent) + SisoEntry.NameSeparator + entry.Name
            : entry.Name;
    }

    /// <summary>The entries in the list above <paramref name="code"/>, top first.</summary>
    public static IReadOnlyList<SisoEntry> Ancestors(SisoEntityList list, SisoEntityType code)
    {
        ArgumentNullException.ThrowIfNull(list);
        var found = new List<SisoEntry>();
        foreach (SisoEntityType ancestor in AncestorCodes(code))
        {
            if (list.TryGet(ancestor, out SisoEntry entry))
            {
                found.Add(entry);
            }
        }

        found.Reverse();
        return found;
    }

    /// <summary>
    /// The entries with no parent in the same Kind, Domain and Country as <paramref name="code"/> (its own group's roots,
    /// e.g. every category of Platform › Land › Other), in code order.
    /// </summary>
    public static IReadOnlyList<SisoEntry> Roots(SisoEntityList list, SisoEntityType code)
    {
        ArgumentNullException.ThrowIfNull(list);
        return list.Entries
            .Where(e => Enumerable.Range(0, CountryField + 1).All(f => e.Code.FieldAt(f) == code.FieldAt(f)) && Parent(list, e.Code) is null)
            .ToList();
    }

    /// <summary>The entries whose parent is <paramref name="code"/>, in code order.</summary>
    public static IReadOnlyList<SisoEntry> Children(SisoEntityList list, SisoEntityType code)
    {
        ArgumentNullException.ThrowIfNull(list);

        // Anything below the code shares its fields down to its deepest set one; only those need the parent check.
        int deepest = Enumerable.Range(0, ExtraField + 1).Last(f => f == 0 || code.FieldAt(f) != 0);
        return list.Entries
            .Where(e => e.Code != code
                && Enumerable.Range(0, deepest + 1).All(f => e.Code.FieldAt(f) == code.FieldAt(f))
                && Parent(list, e.Code)?.Code == code)
            .ToList();
    }
}
