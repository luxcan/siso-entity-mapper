namespace SisoEntityMapper.Core.Search;

/// <summary>
/// Which parts of a cell's text a sheet search matched, to highlight them: the same rules the sheets search by, so
/// what lights up is what made the row show. Ranges are in order and do not overlap.
/// </summary>
public static class SearchHighlights
{
    /// <summary>
    /// Text searched as typed, like an entity's name or type: every place it contains the search, in any case, e.g.
    /// "_A" in "Truck_A".
    /// </summary>
    public static IReadOnlyList<(int Start, int Length)> InText(string? text, string? query) => Find(text, query, alsoNormalized: false);

    /// <summary>
    /// A SISO name: every place it contains the search as typed or its normalized form
    /// (<see cref="SisoSuggestionService.Normalize"/>), the two ways SISO names are searched.
    /// </summary>
    public static IReadOnlyList<(int Start, int Length)> InSisoName(string? name, string? query) => Find(name, query, alsoNormalized: true);

    /// <summary>A SISO version, like "v38": the whole of it when it is the search, in any case (<see cref="IsWhole"/>).</summary>
    public static IReadOnlyList<(int Start, int Length)> InWhole(string? text, string? query) =>
        IsWhole(text, query) ? [(0, text!.Length)] : [];

    /// <summary>
    /// Whether the search is the whole text, in any case. Versions are searched so because nearly every type has one:
    /// matching a part would make "37" find all that say "v37", not the codes and names with 37.
    /// </summary>
    public static bool IsWhole(string? text, string? query) =>
        !string.IsNullOrEmpty(text) && text.Equals(query?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The ranges, found in a longer text, that fall in its part from <paramref name="start"/> for
    /// <paramref name="length"/> characters, counted from that part's start: a cell that shows part of what was searched
    /// (the own name or the parents of a SISO name) lights up its share of a match.
    /// </summary>
    public static IReadOnlyList<(int Start, int Length)> Within(IReadOnlyList<(int Start, int Length)> ranges, int start, int length)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        var inside = new List<(int Start, int Length)>();
        foreach ((int rangeStart, int rangeLength) in ranges)
        {
            int from = Math.Max(rangeStart, start), to = Math.Min(rangeStart + rangeLength, start + length);
            if (to > from)
            {
                inside.Add((from - start, to - from));
            }
        }

        return inside;
    }

    /// <summary>
    /// A SISO code, as written in the cell ("01:002:045:…" or "1:2:45:…"): the fields at its start that the normalized
    /// search matched, with their leading zeros, as codes are searched (by prefix). "1:2:4" lights up "01:002:04" of
    /// "01:002:045:…". Nothing when the code does not start with the search.
    /// </summary>
    public static IReadOnlyList<(int Start, int Length)> InCode(string? code, string? query)
    {
        string normalized = SisoSuggestionService.Normalize(query);
        if (string.IsNullOrEmpty(code) || normalized.Length == 0)
        {
            return [];
        }

        string[] parts = normalized.Split(':');
        int position = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            int end = code.IndexOfAny([':', '.'], position);
            string field = end < 0 ? code[position..] : code[position..end];
            string value = field.TrimStart('0') is { Length: > 0 } trimmed ? trimmed : field.Length > 0 ? "0" : string.Empty;
            int zeros = field.Length - value.Length;
            bool last = i == parts.Length - 1;
            if (last)
            {
                if (parts[i].Length == 0)
                {
                    return position == 0 ? [] : [(0, position)]; // the search ended with a separator: whole fields only
                }

                return value.StartsWith(parts[i], StringComparison.Ordinal) ? [(0, position + zeros + parts[i].Length)] : [];
            }

            if (value != parts[i] || end < 0)
            {
                return [];
            }

            position = end + 1; // the field and its separator
        }

        return [];
    }

    private static List<(int Start, int Length)> Find(string? text, string? query, bool alsoNormalized)
    {
        string typed = query?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(text) || typed.Length == 0)
        {
            return [];
        }

        var ranges = new List<(int Start, int Length)>();
        AddEvery(ranges, text, typed);
        string normalized = alsoNormalized ? SisoSuggestionService.Normalize(typed) : string.Empty;
        if (normalized.Length > 0 && !normalized.Equals(typed, StringComparison.OrdinalIgnoreCase))
        {
            AddEvery(ranges, text, normalized);
        }

        return Merge(ranges);
    }

    private static void AddEvery(List<(int Start, int Length)> ranges, string text, string part)
    {
        for (int at = text.IndexOf(part, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(part, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            ranges.Add((at, part.Length));
        }
    }

    private static List<(int Start, int Length)> Merge(List<(int Start, int Length)> ranges)
    {
        var merged = new List<(int Start, int Length)>();
        foreach ((int start, int length) in ranges.OrderBy(r => r.Start))
        {
            if (merged.Count > 0 && start <= merged[^1].Start + merged[^1].Length)
            {
                (int lastStart, int lastLength) = merged[^1];
                merged[^1] = (lastStart, Math.Max(lastLength, start + length - lastStart));
            }
            else
            {
                merged.Add((start, length));
            }
        }

        return merged;
    }
}
