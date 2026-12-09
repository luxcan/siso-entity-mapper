using System.Globalization;

namespace SisoEntityMapper.Core;

/// <summary>
/// A SISO entity type pattern with trailing wildcards only, e.g. "1:2:222:1:*:*:*" or the short form "1:2:*".
/// Specificity (the number of fixed fields) orders patterns; with trailing-only wildcards two matching patterns never tie.
/// </summary>
public sealed class SisoPattern : IEquatable<SisoPattern>
{
    private readonly int?[] _fields;

    private SisoPattern(int?[] fields)
    {
        _fields = fields;
        Specificity = fields.Count(f => f is not null);
    }

    /// <summary>Seven entries; null means '*'.</summary>
    public IReadOnlyList<int?> Fields => _fields;

    /// <summary>Number of fixed (non-wildcard) fields.</summary>
    public int Specificity { get; }

    public static bool TryParse(string? text, out SisoPattern? pattern)
    {
        pattern = null;
        string[]? parts = CodeText.Split(text, allowDot: true);
        if (parts is null || parts.Length > CodeText.FieldCount)
        {
            return false;
        }

        int?[] fields = new int?[CodeText.FieldCount];
        bool wildcardSeen = false;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == "*")
            {
                wildcardSeen = true;
                continue;
            }

            if (wildcardSeen || !CodeText.TryParseField(parts[i], out int value) || value > SisoEntityType.MaxValueOf(i))
            {
                return false;
            }

            fields[i] = value;
        }

        bool shortForm = parts.Length < CodeText.FieldCount;
        if (shortForm && !wildcardSeen)
        {
            // "1:2:222" without '*' is ambiguous: require an explicit wildcard for the short form.
            return false;
        }

        pattern = new SisoPattern(fields);
        return true;
    }

    public bool Matches(SisoEntityType type)
    {
        for (int i = 0; i < CodeText.FieldCount; i++)
        {
            if (_fields[i] is int fixedValue && fixedValue != type.FieldAt(i))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Canonical long form, e.g. "1:2:222:1:*:*:*".</summary>
    public override string ToString() =>
        string.Join(':', _fields.Select(f => f?.ToString(CultureInfo.InvariantCulture) ?? "*"));

    /// <summary>Short form with one trailing '*', e.g. "1:2:222:1:*"; a pattern without wildcards is unchanged.</summary>
    public string ToShortString()
    {
        if (Specificity == CodeText.FieldCount)
        {
            return ToString();
        }

        IEnumerable<string> fixedParts = _fields.Take(Specificity).Select(f => f!.Value.ToString(CultureInfo.InvariantCulture));
        return string.Join(':', fixedParts.Append("*"));
    }

    public bool Equals(SisoPattern? other) => other is not null && _fields.SequenceEqual(other._fields);

    public override bool Equals(object? obj) => Equals(obj as SisoPattern);

    public override int GetHashCode() => ToString().GetHashCode(StringComparison.Ordinal);
}
