namespace SisoEntityMapper.Core.Sheets;

/// <summary>
/// Where an entity sits when a system sheet (or its Excel export) is grouped by its mapped SISO entity type: under its
/// Kind, then Domain, then Category. Labels name each level with its code, e.g. "Platform · Kind 1", "Land · Domain 1:1",
/// "Tank · Category 1:1:*:1". Category is grouped by its number across countries (the * in the code) and named after the
/// first entry the list has for it (the lowest country). An entity with no SISO type, or one the list does not have, is
/// in the last group, <see cref="NotListedLabel"/>, with no Domain or Category level (their labels are empty).
/// </summary>
public sealed record SisoGroup(string KindLabel, string DomainLabel, string CategoryLabel, long Order)
{
    /// <summary>The last group's label.</summary>
    public const string NotListedLabel = "No SISO type in the list";

    /// <summary>The group of entities with no SISO type in the list; sorts after every other group.</summary>
    public static SisoGroup NotListed { get; } = new(NotListedLabel, string.Empty, string.Empty, long.MaxValue);

    /// <summary>Whether this is the last group (entities with no SISO type in the list).</summary>
    public bool IsNotListed => Order == long.MaxValue;

    /// <summary>
    /// Whether a row read back from a file is one of an export's group rows: one filled cell, reading like a group label
    /// ("Platform · Kind 1", "Domain 1:1", "Tank · Category 1:1:*:1", or <see cref="NotListedLabel"/>). The import skips them.
    /// </summary>
    public static bool IsGroupRow(IReadOnlyList<string> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        List<string> filled = fields.Select(f => f.Trim()).Where(f => f.Length > 0).ToList();
        return filled.Count == 1 && IsGroupLabel(filled[0]);
    }

    private static bool IsGroupLabel(string text) =>
        text == NotListedLabel
        || System.Text.RegularExpressions.Regex.IsMatch(
            text,
            @"^(.+ · )?(Kind \d{1,3}|Domain \d{1,3}:\d{1,3}|Category \d{1,3}:\d{1,3}:\*:\d{1,3})$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
}

/// <summary>Works out each SISO entity type's <see cref="SisoGroup"/> from the SISO Entity List and its field names.</summary>
public sealed class SisoGroups
{
    private readonly SisoEntityList _list;
    private readonly SisoFieldNames _names;
    private readonly Dictionary<(int Kind, int Domain, int Category), (int Country, string Name)> _categoryNames = [];

    public SisoGroups(SisoEntityList list, SisoFieldNames names)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(names);
        _list = list;
        _names = names;

        // A category's name is its entry at Kind:Domain:Country:Category:0:0:0; across countries, the lowest country's.
        foreach (SisoEntry entry in list.Entries)
        {
            SisoEntityType c = entry.Code;
            // Category 0 counts too: its entry (Kind:Domain:Country:0:0:0:0) is SISO's "Other".
            if (c.Subcategory != 0 || c.Specific != 0 || c.Extra != 0)
            {
                continue;
            }

            (int, int, int) key = (c.Kind, c.Domain, c.Category);
            if (!_categoryNames.TryGetValue(key, out (int Country, string Name) first) || c.Country < first.Country)
            {
                _categoryNames[key] = (c.Country, SisoEntry.OwnNameOf(entry.Name));
            }
        }
    }

    /// <summary>The group of an entity mapped to <paramref name="code"/>: <see cref="SisoGroup.NotListed"/> when it has none in the list.</summary>
    public SisoGroup Of(SisoEntityType? code)
    {
        if (code is not SisoEntityType c || !_list.TryGet(c, out _))
        {
            return SisoGroup.NotListed;
        }

        string kind = Label(_names.KindName(c.Kind), $"Kind {c.Kind}");
        string domain = Label(_names.DomainName(c.Kind, c.Domain), $"Domain {c.Kind}:{c.Domain}");
        string? categoryName = _categoryNames.TryGetValue((c.Kind, c.Domain, c.Category), out (int Country, string Name) named) ? named.Name : null;
        string category = Label(categoryName, $"Category {c.Kind}:{c.Domain}:*:{c.Category}");

        // Kind, Domain and Category each fit in a byte: one number orders the groups as their codes do.
        long order = ((long)c.Kind << 16) | ((long)c.Domain << 8) | c.Category;
        return new SisoGroup(kind, domain, category, order);
    }

    private static string Label(string? name, string code) => string.IsNullOrWhiteSpace(name) ? code : $"{name} · {code}";
}
