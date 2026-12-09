namespace SisoEntityMapper.Core;

/// <summary>A wildcard SISO pattern mapped to one entity per system; used when a system has no direct mapping.</summary>
public sealed class FallbackRule
{
    private readonly Dictionary<long, long> _entityBySystem = [];

    internal FallbackRule(long id, SisoPattern pattern, string description)
    {
        Id = id;
        Pattern = pattern;
        Description = description;
    }

    public long Id { get; }

    public SisoPattern Pattern { get; internal set; }

    public string Description { get; internal set; }

    /// <summary>System id → entity id of that system.</summary>
    public IReadOnlyDictionary<long, long> EntityBySystem => _entityBySystem;

    internal void SetTarget(long systemId, long? entityId)
    {
        if (entityId is long id)
        {
            _entityBySystem[systemId] = id;
        }
        else
        {
            _entityBySystem.Remove(systemId);
        }
    }

    internal void RemoveSystem(long systemId) => _entityBySystem.Remove(systemId);

    internal void RemoveEntity(long entityId)
    {
        foreach (long systemId in _entityBySystem.Where(p => p.Value == entityId).Select(p => p.Key).ToList())
        {
            _entityBySystem.Remove(systemId);
        }
    }
}
