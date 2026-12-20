namespace SisoEntityMapper.Core;

/// <summary>
/// Aggregate root: N systems, the SISO Entity List and custom columns. Each entity maps to one SISO entity type or none;
/// several entities may share a type.
/// Every mutation goes through this class so its invariants hold:
/// unique names, references only to entities of the right system, and cascades when things are removed.
/// </summary>
public sealed class Workbook
{
    public const byte DefaultCustomExtraMin = 200;

    private readonly List<SimulationSystem> _systems = [];
    private readonly List<CustomColumnDefinition> _customColumns = [];
    private long _nextId = 1;

    public string SisoVersion { get; private set; } = string.Empty;

    /// <summary>The SISO-REF-010 names of Kind, Domain and Country values; empty until a SISO-REF-010 file is read.</summary>
    public SisoFieldNames SisoFieldNames { get; private set; } = SisoFieldNames.Empty;

    /// <summary>Lowest Extra value for custom codes (project convention, default 200).</summary>
    public byte CustomExtraMin { get; private set; } = DefaultCustomExtraMin;

    public IReadOnlyList<SimulationSystem> Systems => _systems;

    public SisoEntityList SisoList { get; } = new();

    public IReadOnlyList<CustomColumnDefinition> CustomColumns => _customColumns;



    // ---- Systems ----

    public SimulationSystem AddSystem(string name) => AddSystem(name, id: null);

    public void RenameSystem(long systemId, string name)
    {
        string trimmed = RequireName(name, "System");
        EnsureUniqueSystemName(trimmed, systemId);
        RequireSystem(systemId).Name = trimmed;
    }

    public void MoveSystem(long systemId, int newIndex)
    {
        SimulationSystem system = RequireSystem(systemId);
        if (newIndex < 0 || newIndex >= _systems.Count)
        {
            throw new DomainRuleException("The tab can't move there.");
        }

        _systems.Remove(system);
        _systems.Insert(newIndex, system);
    }

    /// <summary>Removes the system with its entities.</summary>
    public void RemoveSystem(long systemId) => _systems.Remove(RequireSystem(systemId));

    public SimulationSystem? FindSystem(long systemId) => _systems.Find(s => s.Id == systemId);

    // ---- Entities ----

    public NativeEntity AddEntity(long systemId, string name) => AddEntity(systemId, name, id: null);

    public void RenameEntity(long systemId, long entityId, string name)
    {
        SimulationSystem system = RequireSystem(systemId);
        string trimmed = RequireName(name, "Entity");
        EnsureUniqueEntityName(system, trimmed, entityId);
        RequireEntity(system, entityId).Name = trimmed;
    }

    /// <summary>Why <paramref name="name"/> cannot name an entity of the system (<paramref name="entityId"/>: the one being renamed), or null.</summary>
    public string? EntityNameProblem(long systemId, long? entityId, string? name) =>
        NameProblem(name, "Entity") ?? DuplicateEntityNameProblem(RequireSystem(systemId), name!.Trim(), entityId);

    /// <summary>Sets an entity's type as typed, missing trailing parts taken as 0 ("20:110" is 20:110:0:0:0:0:0).</summary>
    /// <exception cref="DomainRuleException">The text cannot be an entity type; the message says why.</exception>
    public void SetEntityType(long systemId, long entityId, string? text)
    {
        NativeEntity entity = RequireEntity(RequireSystem(systemId), entityId);
        entity.EntityType = NativeEntityType.TryComplete(text, out NativeEntityType value, out string? problem)
            ? value
            : throw new DomainRuleException(problem!);
    }

    /// <summary>Stores the SISO entity type as typed; unknown or invalid codes are kept and flagged by the Check rules.</summary>
    public void SetEntitySiso(long systemId, long entityId, string? text) =>
        RequireEntity(RequireSystem(systemId), entityId).SetSisoText(text);

    public void RemoveEntity(long systemId, long entityId)
    {
        SimulationSystem system = RequireSystem(systemId);
        system.RemoveEntity(RequireEntity(system, entityId));
    }

    // ---- Custom columns ----

    public CustomColumnDefinition AddCustomColumn(string name, string? unit, CustomColumnType type) =>
        AddCustomColumn(name, unit, type, id: null);

    public void RenameCustomColumn(long columnId, string name) =>
        RequireColumn(columnId).Name = RequireName(name, "Column");

    public void SetCustomColumnUnit(long columnId, string? unit) =>
        RequireColumn(columnId).Unit = unit?.Trim() ?? string.Empty;

    /// <summary>Changes the type; existing values are kept even when they no longer fit (see <see cref="CountInvalidValues"/>).</summary>
    public void SetCustomColumnType(long columnId, CustomColumnType type) => RequireColumn(columnId).Type = type;

    /// <summary>How many stored values of the column would be invalid under <paramref name="type"/>.</summary>
    public int CountInvalidValues(long columnId, CustomColumnType type)
    {
        RequireColumn(columnId);
        return type == CustomColumnType.Text
            ? 0
            : AllEntities().Count(e => e.CustomValues.TryGetValue(columnId, out string? v) && !CustomColumnDefinition.IsValidValue(type, v));
    }

    /// <summary>How many values the column holds across all systems (shown in the Remove Column confirmation).</summary>
    public int CountValues(long columnId)
    {
        RequireColumn(columnId);
        return AllEntities().Count(e => e.CustomValues.ContainsKey(columnId));
    }

    /// <summary>Removes the column and its values in every system.</summary>
    public void RemoveCustomColumn(long columnId)
    {
        CustomColumnDefinition column = RequireColumn(columnId);
        foreach (NativeEntity entity in AllEntities())
        {
            entity.RemoveCustomValue(columnId);
        }

        _customColumns.Remove(column);
    }

    /// <summary>Why <paramref name="value"/> cannot go in the custom column (a Number column needs a number), or null.</summary>
    public string? CustomValueProblem(long columnId, string? value)
    {
        CustomColumnDefinition column = RequireColumn(columnId);
        return CustomColumnDefinition.IsValidValue(column.Type, value?.Trim() ?? string.Empty) ? null : $"{column.Name} must be a number.";
    }

    /// <exception cref="DomainRuleException">A Number column received a value that is not a number.</exception>
    public void SetCustomValue(long systemId, long entityId, long columnId, string? value)
    {
        NativeEntity entity = RequireEntity(RequireSystem(systemId), entityId);
        if (CustomValueProblem(columnId, value) is { } problem)
        {
            throw new DomainRuleException(problem);
        }

        entity.SetCustomValue(columnId, value?.Trim() ?? string.Empty);
    }

    // ---- SISO Entity List ----

    /// <summary>Replaces every imported entry and keeps custom entries; mappings in systems are untouched.</summary>
    public void ReplaceImported(IEnumerable<SisoEntry> entries, string version)
    {
        SisoList.ReplaceImported(entries);
        SisoVersion = version?.Trim() ?? string.Empty;
    }

    public void SetSisoFieldNames(SisoFieldNames names)
    {
        ArgumentNullException.ThrowIfNull(names);
        SisoFieldNames = names;
    }

    /// <summary>The entities, in tab order, whose SISO Entity Type is <paramref name="code"/> (several may share it).</summary>
    public IReadOnlyList<(SimulationSystem System, NativeEntity Entity)> EntitiesMappedTo(SisoEntityType code) =>
        _systems.SelectMany(s => s.Entities.Where(e => e.SisoType == code).Select(e => (s, e))).ToList();

    public SisoEntry AddCustomEntry(SisoEntityType code, string name) => SisoList.AddCustom(code, name);

    public void RenameCustomEntry(SisoEntityType code, string name) => SisoList.RenameCustom(code, name);

    /// <exception cref="DomainRuleException">A system uses the code (it is locked), or the new code already exists.</exception>
    public void ChangeCustomEntryCode(SisoEntityType oldCode, SisoEntityType newCode)
    {
        if (IsUsedDirectly(oldCode))
        {
            throw new DomainRuleException($"{oldCode} is used by a system, so its code can't be changed.");
        }

        SisoList.ChangeCustomCode(oldCode, newCode);
    }

    /// <summary>Removes a custom entry; systems that use it keep the code, which then shows as not in the list.</summary>
    public void RemoveCustomEntry(SisoEntityType code) => SisoList.RemoveCustom(code);

    public void SetCustomExtraMin(byte value) => CustomExtraMin = value;

    // ---- Restore (storage only: the same rules, but with the stored ids) ----

    internal SimulationSystem RestoreSystem(long id, string name) => AddSystem(name, id);

    internal NativeEntity RestoreEntity(long systemId, long id, string name) => AddEntity(systemId, name, id);

    internal CustomColumnDefinition RestoreCustomColumn(long id, string name, string unit, CustomColumnType type) =>
        AddCustomColumn(name, unit, type, id);

    /// <summary>Restores a stored value without the Number check: values kept after a type change may not be numbers.</summary>
    internal void RestoreCustomValue(long systemId, long entityId, long columnId, string value)
    {
        RequireColumn(columnId);
        RequireEntity(RequireSystem(systemId), entityId).SetCustomValue(columnId, value);
    }

    // ---- Helpers ----

    private SimulationSystem AddSystem(string name, long? id)
    {
        string trimmed = RequireName(name, "System");
        EnsureUniqueSystemName(trimmed, exceptId: null);
        var system = new SimulationSystem(ClaimId(id), trimmed);
        _systems.Add(system);
        return system;
    }

    private NativeEntity AddEntity(long systemId, string name, long? id)
    {
        SimulationSystem system = RequireSystem(systemId);
        string trimmed = RequireName(name, "Entity");
        EnsureUniqueEntityName(system, trimmed, exceptId: null);
        var entity = new NativeEntity(ClaimId(id), trimmed);
        system.AddEntity(entity);
        return entity;
    }

    private CustomColumnDefinition AddCustomColumn(string name, string? unit, CustomColumnType type, long? id)
    {
        var column = new CustomColumnDefinition(ClaimId(id), RequireName(name, "Column"), unit?.Trim() ?? string.Empty, type);
        _customColumns.Add(column);
        return column;
    }

    /// <summary>A new id, or a stored one; later new ids always come after every stored id.</summary>
    private long ClaimId(long? storedId)
    {
        if (storedId is not long id)
        {
            return _nextId++;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(id, 1, nameof(storedId));
        _nextId = Math.Max(_nextId, id + 1);
        return id;
    }

    private IEnumerable<NativeEntity> AllEntities() => _systems.SelectMany(s => s.Entities);

    private bool IsUsedDirectly(SisoEntityType code) =>
        AllEntities().Any(e => e.SisoType == code);

    private static string? NameProblem(string? name, string what) =>
        string.IsNullOrWhiteSpace(name) ? $"{what} name is required." : null;

    private static string RequireName(string? name, string what) =>
        NameProblem(name, what) is { } problem ? throw new DomainRuleException(problem) : name!.Trim();

    private void EnsureUniqueSystemName(string name, long? exceptId)
    {
        if (_systems.Exists(s => s.Id != exceptId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainRuleException($"A system called \"{name}\" already exists. Please choose another name.");
        }
    }

    private static string? DuplicateEntityNameProblem(SimulationSystem system, string name, long? exceptId) =>
        system.HasEntityNamed(name, exceptId) ? $"{system.Name} already has an entity called \"{name}\"." : null;

    private static void EnsureUniqueEntityName(SimulationSystem system, string name, long? exceptId)
    {
        if (DuplicateEntityNameProblem(system, name, exceptId) is { } problem)
        {
            throw new DomainRuleException(problem);
        }
    }

    private SimulationSystem RequireSystem(long systemId) =>
        FindSystem(systemId) ?? throw new DomainRuleException("This system no longer exists.");

    private static NativeEntity RequireEntity(SimulationSystem system, long entityId) =>
        system.FindEntity(entityId) ?? throw new DomainRuleException($"This entity is no longer in {system.Name}.");

    private CustomColumnDefinition RequireColumn(long columnId) =>
        _customColumns.Find(c => c.Id == columnId) ?? throw new DomainRuleException("This column no longer exists.");
}
