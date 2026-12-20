using System.Globalization;

namespace SisoEntityMapper.Core;

/// <summary>
/// The one place that decides singular or plural, so counted text reads right at 1 ("1 entity", "1 value wasn't pasted").
/// Every message with a count goes through it, never through its own <c>count == 1 ? … : …</c>.
/// </summary>
public static class CountText
{
    /// <summary>The count and the word that fits it: <c>Plural(1, "entity", "entities")</c> is "1 entity", 1234 gives "1,234 entities".</summary>
    /// <param name="count">How many.</param>
    /// <param name="one">The word or phrase for exactly one.</param>
    /// <param name="many">The word or phrase for any other count, zero included.</param>
    public static string Plural(int count, string one, string many) =>
        count.ToString("N0", CultureInfo.CurrentCulture) + " " + Choose(count, one, many);

    /// <summary>
    /// <paramref name="one"/> when <paramref name="count"/> is 1, else <paramref name="many"/>: for whole sentences whose verb
    /// changes with the count, such as "{0} value wasn't pasted:" and "{0} values weren't pasted:".
    /// </summary>
    public static string Choose(int count, string one, string many)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(many);
        return count == 1 ? one : many;
    }
}
