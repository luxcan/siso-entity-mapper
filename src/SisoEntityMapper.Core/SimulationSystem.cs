namespace SisoEntityMapper.Core;

/// <summary>A simulation system that joins federations; one sheet in the workbook.</summary>
public sealed class SimulationSystem
{
    private readonly List<NativeEntity> _entities = [];

    internal SimulationSystem(long id, string name)
    {
        Id = id;
        Name = name;
    }

    public long Id { get; }

    public string Name { get; internal set; }

    /// <summary>Entities in sheet order (row 2 is index 0).</summary>
    public IReadOnlyList<NativeEntity> Entities => _entities;

    public NativeEntity? FindEntity(long entityId) => _entities.Find(e => e.Id == entityId);

    internal bool HasEntityNamed(string name, long? exceptId = null) =>
        _entities.Exists(e => e.Id != exceptId && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));

    internal void AddEntity(NativeEntity entity) => _entities.Add(entity);

    internal void RemoveEntity(NativeEntity entity) => _entities.Remove(entity);
}
