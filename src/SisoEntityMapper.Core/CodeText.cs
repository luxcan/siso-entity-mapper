using System.Globalization;

namespace SisoEntityMapper.Core;

/// <summary>Shared parsing helpers for 7-part, colon-separated codes.</summary>
internal static class CodeText
{
    public const int FieldCount = 7;

    /// <summary>Trims the text and splits it on ':' (and on '.' when <paramref name="allowDot"/> is set).</summary>
    public static string[]? Split(string? text, bool allowDot)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string normalized = text.Trim();
        if (allowDot)
        {
            normalized = normalized.Replace('.', ':');
        }

        return normalized.Split(':');
    }

    /// <summary>Parses an unsigned decimal field; leading zeros are allowed, signs and spaces are not.</summary>
    public static bool TryParseField(string part, out int value) =>
        int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
