namespace SisoEntityMapper.App.ViewModels;

/// <summary>One entry of a system's entity drop-down on the SISO Mapping sheet; a null id means "(Default)" or "(None)".</summary>
public sealed record EntityChoice(long? EntityId, string Name)
{
    public override string ToString() => Name;
}
