namespace SisoEntityMapper.Core;

/// <summary>
/// A simulation system's own entity type number: 7 colon-separated numeric parts, widths free, stored as entered
/// (e.g. "20:110:007:003:000:000:000"). Empty means "not known yet". This is never a SISO code.
/// </summary>
public readonly struct NativeEntityType : IEquatable<NativeEntityType>
{
    private readonly string? _value;

    private NativeEntityType(string value)
    {
        _value = value;
    }

    public static NativeEntityType Empty => default;

    public string Value => _value ?? string.Empty;

    public bool IsEmpty => Value.Length == 0;

    public static bool TryParse(string? text, out NativeEntityType value)
    {
        value = Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        string[]? parts = CodeText.Split(text, allowDot: false);
        if (parts is null || parts.Length != CodeText.FieldCount || !parts.All(p => CodeText.TryParseField(p, out _)))
        {
            return false;
        }

        value = new NativeEntityType(text.Trim());
        return true;
    }

    /// <summary>Why <paramref name="text"/> cannot be an entity type, with an example; null when it can (blank: not known yet).</summary>
    public static string? Problem(string? text)
    {
        if (TryParse(text, out _))
        {
            return null;
        }

        int parts = CodeText.Split(text, allowDot: false)!.Length;
        return parts == CodeText.FieldCount
            ? "Each of an entity type's 7 parts must be a whole number, e.g. 20:110:007:003:000:000:000."
            : $"An entity type needs 7 numbers separated by ':', e.g. 20:110:007:003:000:000:000, but this has {CountText.Plural(parts, "part", "parts")}.";
    }

    /// <summary>
    /// An entity type typed so far, its missing trailing parts taken as 0 ("20:110" is 20:110:0:0:0:0:0), as typed into a
    /// system sheet. Blank is "not known yet". False, with the reason, when it cannot be one.
    /// </summary>
    public static bool TryComplete(string? text, out NativeEntityType value, out string? problem)
    {
        value = Empty;
        problem = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        string[] parts = CodeText.Split(text, allowDot: false)!;
        problem = TypedPartsProblem(parts);
        if (problem is not null)
        {
            return false;
        }

        value = new NativeEntityType(text.Trim() + CodeText.Completion(parts));
        return true;
    }

    /// <summary>What <see cref="TryComplete"/> adds to <paramref name="text"/> to make 7 parts, e.g. ":0:0:0:0:0" for "20:110"; nothing for text that cannot become one.</summary>
    public static string CompletionOf(string? text)
    {
        string[]? parts = CodeText.Split(text, allowDot: false);
        return parts is null || TypedPartsProblem(parts) is not null ? string.Empty : CodeText.Completion(parts);
    }

    private static string? TypedPartsProblem(string[] parts)
    {
        if (parts.Length > CodeText.FieldCount)
        {
            return "An entity type has at most 7 parts, separated by ':', e.g. 20:110:007:003:000:000:000.";
        }

        for (int i = 0; i < parts.Length; i++)
        {
            // A part left empty between separators ("1::3") is a typo, not a 0; only the end may be open ("1:2:").
            if (parts[i].Length == 0)
            {
                if (i < parts.Length - 1)
                {
                    return $"Part {i + 1} is empty. Type a number, or 0.";
                }
            }
            else if (!CodeText.TryParseField(parts[i], out _))
            {
                return $"Part {i + 1} must be a number, e.g. 20:110:007:003:000:000:000.";
            }
        }

        return null;
    }

    /// <exception cref="FormatException">The text is not 7 colon-separated numeric parts.</exception>
    public static NativeEntityType Parse(string? text) =>
        TryParse(text, out NativeEntityType value)
            ? value
            : throw new FormatException("An entity type needs 7 numeric parts separated by ':'.");

    /// <summary>
    /// Whether both are the same entity type by their numbers, however each was typed ("20:110:7:3:0:0:0" is
    /// "20:110:007:003:000:000:000"). Two blank types are the same; blank and a number are not.
    /// </summary>
    public bool IsSameTypeAs(NativeEntityType other)
    {
        if (IsEmpty || other.IsEmpty)
        {
            return IsEmpty && other.IsEmpty;
        }

        string[]? mine = CodeText.Split(Value, allowDot: false);
        string[]? theirs = CodeText.Split(other.Value, allowDot: false);
        if (mine is null || theirs is null || mine.Length != theirs.Length)
        {
            return false;
        }

        for (int i = 0; i < mine.Length; i++)
        {
            if (!CodeText.TryParseField(mine[i], out int a) || !CodeText.TryParseField(theirs[i], out int b) || a != b)
            {
                return false;
            }
        }

        return true;
    }

    public bool Equals(NativeEntityType other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is NativeEntityType other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode(StringComparison.Ordinal);

    public static bool operator ==(NativeEntityType left, NativeEntityType right) => left.Equals(right);

    public static bool operator !=(NativeEntityType left, NativeEntityType right) => !left.Equals(right);

    public override string ToString() => Value;
}
