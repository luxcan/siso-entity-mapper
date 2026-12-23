using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Core;

/// <summary>A simulation system that joins federations; one sheet in the workbook.</summary>
public sealed class SimulationSystem
{
    private readonly List<NativeEntity> _entities = [];
    private readonly List<CustomColumnDefinition> _customColumns = [];
    private readonly List<SystemColumn> _columns =
    [
        new(SystemColumnKind.EntityName),
        new(SystemColumnKind.EntityType),
        new(SystemColumnKind.SisoEntityType),
        new(SystemColumnKind.SisoName),
        new(SystemColumnKind.SisoStatus),
        new(SystemColumnKind.Check),
    ];

    internal SimulationSystem(long id, string name)
    {
        Id = id;
        Name = name;
    }

    public long Id { get; }

    public string Name { get; internal set; }

    /// <summary>Entities in sheet order (row 1 is index 0).</summary>
    public IReadOnlyList<NativeEntity> Entities => _entities;

    /// <summary>The system's own custom columns, in the order they were added; no other system has them.</summary>
    public IReadOnlyList<CustomColumnDefinition> CustomColumns => _customColumns;

    /// <summary>Every column of the sheet, fixed and custom, in the order it shows them (the user drags them into place).</summary>
    public IReadOnlyList<SystemColumn> Columns => _columns;

    /// <summary>The position of a fixed column on the sheet.</summary>
    public int IndexOf(SystemColumnKind kind) => _columns.FindIndex(c => c.Kind == kind);

    public CustomColumnDefinition? FindCustomColumn(long columnId) => _customColumns.Find(c => c.Id == columnId);

    public NativeEntity? FindEntity(long entityId) => _entities.Find(e => e.Id == entityId);

    /// <summary>
    /// Whether another entity (not <paramref name="exceptId"/>) has this name, ignoring case, and the same entity type
    /// (<see cref="NativeEntityType.IsSameTypeAs"/>; two blank types are the same). The same name with a different type is allowed.
    /// </summary>
    internal bool HasEntity(string name, NativeEntityType entityType, long? exceptId = null) =>
        _entities.Exists(e => e.Id != exceptId
            && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)
            && e.EntityType.IsSameTypeAs(entityType));

    internal void AddEntity(NativeEntity entity) => _entities.Add(entity);

    internal void RemoveEntity(NativeEntity entity) => _entities.Remove(entity);

    /// <summary>Adds a custom column after the last one on the sheet; the first goes before SISO Entity Type.</summary>
    internal void AddCustomColumn(CustomColumnDefinition column)
    {
        int last = _columns.FindLastIndex(c => c.Kind == SystemColumnKind.Custom);
        _columns.Insert(last >= 0 ? last + 1 : IndexOf(SystemColumnKind.SisoEntityType), new SystemColumn(SystemColumnKind.Custom, column.Id));
        _customColumns.Add(column);
    }

    /// <summary>Removes the custom column with its values.</summary>
    internal void RemoveCustomColumn(CustomColumnDefinition column)
    {
        foreach (NativeEntity entity in _entities)
        {
            entity.RemoveCustomValue(column.Id);
        }

        _columns.RemoveAll(c => c.CustomColumnId == column.Id);
        _customColumns.Remove(column);
    }

    /// <summary>
    /// Puts the columns in <paramref name="order"/>. Columns the system does not have are ignored, and one the order leaves
    /// out goes after the column it follows now, so every column always shows once.
    /// </summary>
    internal void SetColumnOrder(IEnumerable<SystemColumn> order)
    {
        List<SystemColumn> ordered = order.Distinct().Where(_columns.Contains).ToList();
        for (int i = 0; i < _columns.Count; i++)
        {
            if (!ordered.Contains(_columns[i]))
            {
                ordered.Insert(i == 0 ? 0 : ordered.IndexOf(_columns[i - 1]) + 1, _columns[i]);
            }
        }

        _columns.Clear();
        _columns.AddRange(ordered);
    }
}
