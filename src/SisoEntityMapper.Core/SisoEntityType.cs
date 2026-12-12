using System.Globalization;

namespace SisoEntityMapper.Core;

/// <summary>
/// A SISO-REF-010 entity type: kind:domain:country:category:subcategory:specific:extra.
/// Country is 16-bit; every other field is 8-bit.
/// </summary>
public readonly record struct SisoEntityType(
    byte Kind,
    byte Domain,
    ushort Country,
    byte Category,
    byte Subcategory,
    byte Specific,
    byte Extra) : IComparable<SisoEntityType>
{
    public const int CountryFieldIndex = 2;

    private static readonly string[] s_fieldNames =
        ["Kind", "Domain", "Country", "Category", "Subcategory", "Specific", "Extra"];

    /// <summary>Upper bound of the field at <paramref name="index"/>.</summary>
    public static int MaxValueOf(int index) => index == CountryFieldIndex ? ushort.MaxValue : byte.MaxValue;

    /// <summary>Name of the field at <paramref name="index"/>, e.g. "Country".</summary>
    public static string FieldNameOf(int index) => s_fieldNames[index];

    /// <summary>Accepts ':' or '.' separators, surrounding whitespace and leading zeros.</summary>
    public static bool TryParse(string? text, out SisoEntityType value) => TryParseCore(text, out value, out _);

    /// <exception cref="FormatException">The text is not a valid SISO entity type; the message says why.</exception>
    public static SisoEntityType Parse(string text)
    {
        if (!TryParseCore(text, out SisoEntityType value, out string? error))
        {
            throw new FormatException(error);
        }

        return value;
    }

    /// <summary>
    /// A code typed so far, its missing trailing fields taken as 0 ("1:1:0:80:2" is 1:1:0:80:2:0:0), as when adding a
    /// custom entity. False, with the reason, when it cannot be one (more than 7 fields, or a field that is not 0–max).
    /// </summary>
    public static bool TryComplete(string? text, out SisoEntityType code, out string? problem)
    {
        code = default;
        string[]? parts = CodeText.Split(text, allowDot: true);
        if (parts is null || parts.Length > CodeText.FieldCount)
        {
            problem = "A SISO entity type has at most 7 fields, separated by ':' or '.'.";
            return false;
        }

        string[] fields = Enumerable.Range(0, CodeText.FieldCount).Select(i => i < parts.Length && parts[i].Length > 0 ? parts[i] : "0").ToArray();
        for (int i = 0; i < parts.Length; i++)
        {
            // A field left empty between separators ("1::3") is a typo, not a 0; only the end may be open ("1:2:").
            if (parts[i].Length == 0 && i < parts.Length - 1)
            {
                problem = $"{FieldNameOf(i)} is empty. Type a number, or 0.";
                return false;
            }

            if (FieldProblem(i, fields[i]) is { } fieldProblem)
            {
                problem = fieldProblem;
                return false;
            }
        }

        code = Parse(string.Join(':', fields));
        problem = null;
        return true;
    }

    /// <summary>What <see cref="TryComplete"/> adds to <paramref name="text"/> to make 7 fields, e.g. ":0:0" for "1:1:0:80:2".</summary>
    public static string CompletionOf(string? text)
    {
        string[]? parts = CodeText.Split(text, allowDot: true);
        if (parts is null || parts.Length > CodeText.FieldCount)
        {
            return string.Empty;
        }

        // Only a code that will be valid once completed gets a completion: "1:300" shows none.
        for (int i = 0; i < parts.Length; i++)
        {
            bool typingNext = i == parts.Length - 1 && parts[i].Length == 0;
            if (!typingNext && FieldProblem(i, parts[i]) is not null)
            {
                return string.Empty;
            }
        }

        return CodeText.Completion(parts);
    }

    /// <summary>Why <paramref name="text"/> cannot be the field at <paramref name="index"/>, e.g. "Kind must be 0–255."; null when it can.</summary>
    public static string? FieldProblem(int index, string? text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, CodeText.FieldCount);
        if (text is null || !CodeText.TryParseField(text, out int value))
        {
            return $"{FieldNameOf(index)} must be a number from 0 to {MaxValueOf(index)}.";
        }

        return value > MaxValueOf(index) ? $"{FieldNameOf(index)} must be 0–{MaxValueOf(index)}." : null;
    }

    /// <summary>This code with the field at <paramref name="index"/> set to <paramref name="value"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index or the value is out of range.</exception>
    public SisoEntityType WithField(int index, int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxValueOf(index));
        return index switch
        {
            0 => this with { Kind = (byte)value },
            1 => this with { Domain = (byte)value },
            2 => this with { Country = (ushort)value },
            3 => this with { Category = (byte)value },
            4 => this with { Subcategory = (byte)value },
            5 => this with { Specific = (byte)value },
            6 => this with { Extra = (byte)value },
            _ => throw new ArgumentOutOfRangeException(nameof(index), index, "Index must be 0–6."),
        };
    }

    /// <summary>Field value by position (0 = Kind … 6 = Extra).</summary>
    public int FieldAt(int index) => index switch
    {
        0 => Kind,
        1 => Domain,
        2 => Country,
        3 => Category,
        4 => Subcategory,
        5 => Specific,
        6 => Extra,
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "Index must be 0–6."),
    };

    public int CompareTo(SisoEntityType other)
    {
        for (int i = 0; i < CodeText.FieldCount; i++)
        {
            int result = FieldAt(i).CompareTo(other.FieldAt(i));
            if (result != 0)
            {
                return result;
            }
        }

        return 0;
    }

    public static bool operator <(SisoEntityType left, SisoEntityType right) => left.CompareTo(right) < 0;

    public static bool operator >(SisoEntityType left, SisoEntityType right) => left.CompareTo(right) > 0;

    public static bool operator <=(SisoEntityType left, SisoEntityType right) => left.CompareTo(right) <= 0;

    public static bool operator >=(SisoEntityType left, SisoEntityType right) => left.CompareTo(right) >= 0;

    /// <summary>Canonical form, e.g. "1:2:222:1:3:0:0".</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Kind}:{Domain}:{Country}:{Category}:{Subcategory}:{Specific}:{Extra}");

    private static bool TryParseCore(string? text, out SisoEntityType value, out string? error)
    {
        value = default;
        string[]? parts = CodeText.Split(text, allowDot: true);
        if (parts is null || parts.Length != CodeText.FieldCount)
        {
            error = "A SISO entity type needs 7 numeric fields separated by ':' or '.'.";
            return false;
        }

        int[] fields = new int[CodeText.FieldCount];
        for (int i = 0; i < CodeText.FieldCount; i++)
        {
            error = FieldProblem(i, parts[i]);
            if (error is not null)
            {
                return false;
            }

            _ = CodeText.TryParseField(parts[i], out fields[i]); // checked by FieldProblem
        }

        value = new SisoEntityType(
            (byte)fields[0], (byte)fields[1], (ushort)fields[2], (byte)fields[3],
            (byte)fields[4], (byte)fields[5], (byte)fields[6]);
        error = null;
        return true;
    }
}
