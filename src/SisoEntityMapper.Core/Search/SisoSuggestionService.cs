using System.Globalization;
using SisoEntityMapper.Core.Mapping;

namespace SisoEntityMapper.Core.Search;

/// <summary>
/// Autocomplete for the SISO Entity Type cell. Always searches the whole SISO Entity List (imported + custom).
/// Ranking, lowest score first, then by code:
/// +8 nobody uses the code, +16 more when it is also deprecated (so unused deprecated codes come last);
/// +1 the current system already uses it;
/// code match on whole fields +0, on a partial field +2, name match only +4; +1 when a name match is not at a word start.
/// </summary>
public sealed class SisoSuggestionService
{
    /// <summary>The best matches offered; the popup shows about seven at a time and scrolls to the rest.</summary>
    public const int DefaultMaxItems = 25;

    private readonly SisoEntityList _list;
    private IndexedEntry[] _index = [];
    private int _indexedRevision = -1;

    public SisoSuggestionService(SisoEntityList list)
    {
        ArgumentNullException.ThrowIfNull(list);
        _list = list;
    }

    public SuggestionResult Search(string? query, SimulationSystem currentSystem, UsageIndex usage, int maxItems = DefaultMaxItems)
    {
        ArgumentNullException.ThrowIfNull(currentSystem);
        ArgumentNullException.ThrowIfNull(usage);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxItems, 1);
        EnsureIndex();

        string normalized = Normalize(query);
        string typed = query?.Trim() ?? string.Empty;
        bool queryEndsField = normalized.EndsWith(':');

        var scored = new List<(IndexedEntry Item, int Score)>();
        foreach (IndexedEntry item in _index)
        {
            if (!Matches(normalized, item.Code, item.Name, query))
            {
                continue;
            }

            bool codeHit = item.Code.StartsWith(normalized, StringComparison.Ordinal);

            IReadOnlyList<SimulationSystem> users = usage.SystemsUsing(item.Entry.Code);
            bool usedHere = users.Any(s => s.Id == currentSystem.Id);
            bool wholeField = queryEndsField
                || item.Code.Length == normalized.Length
                || item.Code.StartsWith(normalized + ":", StringComparison.Ordinal);

            int score = (users.Count == 0 ? (item.Entry.IsDeprecated ? 24 : 8) : 0)
                + (usedHere ? 1 : 0)
                + (codeHit ? (wholeField ? 0 : 2) : 4)
                + (codeHit
                    || ContainsAtWordStart(item.Name, normalized, StringComparison.Ordinal)
                    || ContainsAtWordStart(item.Name, typed, StringComparison.OrdinalIgnoreCase) ? 0 : 1);
            scored.Add((item, score));
        }

        List<Suggestion> items = scored
            .OrderBy(s => s.Score)
            .ThenBy(s => s.Item.Entry.Code)
            .Take(maxItems)
            .Select(s => ToSuggestion(s.Item.Entry, currentSystem, usage))
            .ToList();

        return new SuggestionResult(items, scored.Count);
    }

    /// <summary>True when the query is a valid SISO code that is not in the list yet ("Add … As Custom Entity").</summary>
    public bool CanAddAsCustom(string? query) =>
        SisoEntityType.TryParse(query, out SisoEntityType code) && !_list.Contains(code);

    /// <summary>
    /// Whether an entry matches a <see cref="Normalize"/>d query: its code starts with it ("1:2:22" finds 1:2:222:…), or its
    /// lower-case name contains it or the query as typed (<paramref name="typedQuery"/>: normalizing turns the dots in
    /// "Mk.2" into colons). An empty query matches everything.
    /// </summary>
    public static bool Matches(string normalizedQuery, string code, string lowerCaseName, string? typedQuery = null)
    {
        ArgumentNullException.ThrowIfNull(normalizedQuery);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(lowerCaseName);
        if (code.StartsWith(normalizedQuery, StringComparison.Ordinal))
        {
            return true;
        }

        string typed = typedQuery?.Trim() ?? string.Empty;
        return (normalizedQuery.Length > 0 && lowerCaseName.Contains(normalizedQuery, StringComparison.Ordinal))
            || (typed.Length > 0 && lowerCaseName.Contains(typed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether <paramref name="value"/> occurs in <paramref name="text"/> where a word starts, as the regex <c>\b</c> + value
    /// finds it: "fight" in "air fighter" but not in "dogfight". A word is letters, digits, marks and '_'; a value that
    /// starts with another character, like "(jsf", must follow a word character instead ("f-35 (jsf)"). Empty never matches.
    /// </summary>
    public static bool ContainsAtWordStart(string text, string value, StringComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0)
        {
            return false;
        }

        bool valueStartsWord = IsWordChar(value[0]);
        for (int at = text.IndexOf(value, comparison); at >= 0; at = text.IndexOf(value, at + 1, comparison))
        {
            bool afterWordChar = at > 0 && IsWordChar(text[at - 1]);
            if (afterWordChar != valueStartsWord)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A character of a word, as the regex <c>\w</c> counts it.</summary>
    // As the regex \b sees it: \w plus the zero-width joiner and non-joiner.
    private static bool IsWordChar(char c) => c is '_' or '‌' or '‍' || CharUnicodeInfo.GetUnicodeCategory(c) switch
    {
        UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.NonSpacingMark
            or UnicodeCategory.DecimalDigitNumber or UnicodeCategory.ConnectorPunctuation => true,
        _ => false,
    };

    /// <summary>Lower case, '.' to ':', trimmed, leading zeros removed from every field ("01:002:" → "1:2:").</summary>
    public static string Normalize(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return string.Empty;
        }

        string[] parts = query.Trim().ToLowerInvariant().Replace('.', ':').Split(':');
        return string.Join(':', parts.Select(StripLeadingZeros));
    }

    private static string StripLeadingZeros(string part)
    {
        if (part.Length < 2 || !part.All(char.IsAsciiDigit))
        {
            return part;
        }

        string stripped = part.TrimStart('0');
        return stripped.Length == 0 ? "0" : stripped;
    }

    private static Suggestion ToSuggestion(SisoEntry entry, SimulationSystem currentSystem, UsageIndex usage)
    {
        IReadOnlyList<SimulationSystem> users = usage.SystemsUsing(entry.Code);
        UsageTag tag = users.Any(s => s.Id == currentSystem.Id)
            ? UsageTag.UsedHere
            : users.Count > 0 ? UsageTag.UsedElsewhere : UsageTag.None;
        return new Suggestion(entry, tag, users.Select(s => s.Name).ToList());
    }

    private void EnsureIndex()
    {
        if (_indexedRevision == _list.Revision)
        {
            return;
        }

        _index = _list.Entries
            .Select(e => new IndexedEntry(e, e.Code.ToString(), e.Name.ToLowerInvariant()))
            .ToArray();
        _indexedRevision = _list.Revision;
    }

    private sealed record IndexedEntry(SisoEntry Entry, string Code, string Name);
}
