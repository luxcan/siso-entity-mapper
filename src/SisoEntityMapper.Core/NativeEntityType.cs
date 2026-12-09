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

    /// <exception cref="FormatException">The text is not 7 colon-separated numeric parts.</exception>
    public static NativeEntityType Parse(string? text) =>
        TryParse(text, out NativeEntityType value)
            ? value
            : throw new FormatException("An entity type needs 7 numeric parts separated by ':'.");

    public bool Equals(NativeEntityType other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is NativeEntityType other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode(StringComparison.Ordinal);

    public static bool operator ==(NativeEntityType left, NativeEntityType right) => left.Equals(right);

    public static bool operator !=(NativeEntityType left, NativeEntityType right) => !left.Equals(right);

    public override string ToString() => Value;
}
