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

    /// <summary>
    /// The grey fill that makes typed <paramref name="parts"/> 7 fields, each missing one 0: ":0:0" after "1:1:0:80:2",
    /// "0:0:0:0:0" after "1:2:" (the open end is the next field).
    /// </summary>
    public static string Completion(string[] parts)
    {
        string openEnd = parts[^1].Length == 0 ? "0" : string.Empty;
        return openEnd + string.Concat(Enumerable.Repeat(":0", FieldCount - parts.Length));
    }

    /// <summary>Parses an unsigned decimal field; leading zeros are allowed, signs and spaces are not.</summary>
    public static bool TryParseField(string part, out int value) =>
        int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
