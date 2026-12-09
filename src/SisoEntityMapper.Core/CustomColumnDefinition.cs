using System.Globalization;

namespace SisoEntityMapper.Core;

/// <summary>A user-defined attribute column (e.g. RCS, IR) shown on every system sheet. The unit is a display label only.</summary>
public sealed class CustomColumnDefinition
{
    internal CustomColumnDefinition(long id, string name, string unit, CustomColumnType type)
    {
        Id = id;
        Name = name;
        Unit = unit;
        Type = type;
    }

    public long Id { get; }

    public string Name { get; internal set; }

    public string Unit { get; internal set; }

    public CustomColumnType Type { get; internal set; }

    /// <summary>Header text, e.g. "RCS (dBsm)" or "ABC".</summary>
    public string HeaderText => Unit.Length == 0 ? Name : $"{Name} ({Unit})";

    /// <summary>
    /// Whether <paramref name="value"/> may be stored in a column of <paramref name="type"/>:
    /// Text takes anything; Number takes blank or an invariant-culture number ("12.5", "-10", "1e3").
    /// </summary>
    public static bool IsValidValue(CustomColumnType type, string? value) =>
        type == CustomColumnType.Text
        || string.IsNullOrWhiteSpace(value)
        || double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out _);
}
