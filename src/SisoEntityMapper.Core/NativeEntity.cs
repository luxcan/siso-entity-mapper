namespace SisoEntityMapper.Core;

/// <summary>One native entity of a simulation system (a row on its sheet).</summary>
public sealed class NativeEntity
{
    private readonly Dictionary<long, string> _customValues = [];

    internal NativeEntity(long id, string name)
    {
        Id = id;
        Name = name;
    }

    public long Id { get; }

    public string Name { get; internal set; }

    /// <summary>The system's own 7-part number, never a SISO code.</summary>
    public NativeEntityType EntityType { get; internal set; }

    /// <summary>The SISO entity type exactly as typed; may be empty, unknown or not parseable.</summary>
    public string SisoText { get; private set; } = string.Empty;

    /// <summary>The parsed <see cref="SisoText"/>, or null when it is empty or not a valid code.</summary>
    public SisoEntityType? SisoType { get; private set; }

    /// <summary>A receive-only generic entity (e.g. Generic_Land) that needs no SISO type.</summary>
    public bool IsFallbackTarget { get; internal set; }

    /// <summary>Custom column id → value as entered (numbers in invariant culture).</summary>
    public IReadOnlyDictionary<long, string> CustomValues => _customValues;

    internal void SetSisoText(string? text)
    {
        SisoText = text?.Trim() ?? string.Empty;
        SisoType = SisoEntityType.TryParse(SisoText, out SisoEntityType parsed) ? parsed : null;
    }

    internal void SetCustomValue(long columnId, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            _customValues.Remove(columnId);
        }
        else
        {
            _customValues[columnId] = value;
        }
    }

    internal void RemoveCustomValue(long columnId) => _customValues.Remove(columnId);
}
