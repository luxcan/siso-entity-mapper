using System.Globalization;

namespace SisoEntityMapper.Core;

/// <summary>
/// Aggregate root: N systems, each with its own entities and custom columns, and the SISO Entity List. Each entity maps to one SISO entity type or none;
/// several entities may share a type.
/// Every mutation goes through this class so its invariants hold:
/// unique names, references only to entities of the right system, and cascades when things are removed.
/// </summary>
public sealed class Workbook
{
    public const byte DefaultCustomExtraMin = 200;

    private readonly List<SimulationSystem> _systems = [];
    private long _nextId = 1;

    public string SisoVersion { get; private set; } = string.Empty;

    /// <summary>The SISO-REF-010 names of Kind, Domain and Country values; empty until a SISO-REF-010 file is read.</summary>
    public SisoFieldNames SisoFieldNames { get; private set; } = SisoFieldNames.Empty;

    /// <summary>Lowest Extra value for custom codes (project convention, default 200).</summary>
    public byte CustomExtraMin { get; private set; } = DefaultCustomExtraMin;

    public IReadOnlyList<SimulationSystem> Systems => _systems;

    public SisoEntityList SisoList { get; } = new();

    /// <summary>
    /// Changes with every edit of the workbook's content (systems, entities, custom columns and column order, the SISO Entity List, its field
    /// names and the custom Extra minimum), not with group states: a sheet kept from an earlier visit tells by it whether
    /// anything changed since.
    /// </summary>
    public int Revision { get; private set; }

    // ---- Systems ----

    public SimulationSystem AddSystem(string name) => AddSystem(name, id: null);

    public void RenameSystem(long systemId, string name)
    {
        string trimmed = RequireName(name, "System");
        EnsureUniqueSystemName(trimmed, systemId);
        RequireSystem(systemId).Name = trimmed;
        Changed();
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
        Changed();
    }

    /// <summary>Puts the systems in name order, ignoring case and with numbers by value ("System 2" before "System 10").</summary>
    public void SortSystems(bool descending)
    {
        StringComparer byName = StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
        int direction = descending ? -1 : 1;
        _systems.Sort((a, b) => direction * byName.Compare(a.Name, b.Name));
        Changed();
    }

    /// <summary>Removes the system with its entities.</summary>
    public void RemoveSystem(long systemId)
    {
        _systems.Remove(RequireSystem(systemId));
        Changed();
    }

    public SimulationSystem? FindSystem(long systemId) => _systems.Find(s => s.Id == systemId);

    // ---- Entities ----

    /// <summary>Adds an entity with no entity type yet.</summary>
    public NativeEntity AddEntity(long systemId, string name) => AddEntity(systemId, name, entityType: null, id: null);

    /// <summary>
    /// Adds an entity with its entity type in one step, so the name is checked against that type: a system may hold the
    /// same name more than once, each with a different entity type.
    /// </summary>
    /// <exception cref="DomainRuleException">The name or type is not valid, or the system has that name with that type.</exception>
    public NativeEntity AddEntity(long systemId, string name, string? entityType) => AddEntity(systemId, name, entityType, id: null);

    public void RenameEntity(long systemId, long entityId, string name)
    {
        SimulationSystem system = RequireSystem(systemId);
        string trimmed = RequireName(name, "Entity");
        NativeEntity entity = RequireEntity(system, entityId);
        EnsureUniqueEntity(system, trimmed, entity.EntityType, entityId);
        entity.Name = trimmed;
        Changed();
    }

    /// <summary>
    /// Renames an entity and sets its type in one step, the new name checked against the new type (a paste of both): one
    /// at a time, the rename would be checked against the old type and could be refused for a pair that is allowed.
    /// </summary>
    /// <exception cref="DomainRuleException">The name or type is not valid, or the system has that name with that type.</exception>
    public void SetEntityNameAndType(long systemId, long entityId, string name, string? entityType)
    {
        SimulationSystem system = RequireSystem(systemId);
        NativeEntity entity = RequireEntity(system, entityId);
        string trimmed = RequireName(name, "Entity");
        NativeEntityType type = CompleteEntityType(entityType);
        EnsureUniqueEntity(system, trimmed, type, entityId);
        entity.Name = trimmed;
        entity.EntityType = type;
        Changed();
    }

    /// <summary>
    /// Why <paramref name="name"/> cannot name an entity of the system, or null. <paramref name="entityId"/> is the one
    /// being renamed, checked with its own entity type; null for a new row, which has no type yet.
    /// </summary>
    public string? EntityNameProblem(long systemId, long? entityId, string? name)
    {
        if (NameProblem(name, "Entity") is { } problem)
        {
            return problem;
        }

        SimulationSystem system = RequireSystem(systemId);
        NativeEntityType type = entityId is long id ? RequireEntity(system, id).EntityType : NativeEntityType.Empty;
        return DuplicateEntityProblem(system, name!.Trim(), type, entityId);
    }

    /// <summary>
    /// Why <paramref name="text"/> cannot be the entity's type, or null: not an entity type, or another entity of the
    /// system already has this entity's name with that type.
    /// </summary>
    public string? EntityTypeProblem(long systemId, long entityId, string? text)
    {
        if (!NativeEntityType.TryComplete(text, out NativeEntityType value, out string? problem))
        {
            return problem;
        }

        SimulationSystem system = RequireSystem(systemId);
        return DuplicateEntityProblem(system, RequireEntity(system, entityId).Name, value, entityId);
    }

    /// <summary>Sets an entity's type as typed, missing trailing parts taken as 0 ("20:110" is 20:110:0:0:0:0:0).</summary>
    /// <exception cref="DomainRuleException">
    /// The text cannot be an entity type, or another entity of the system has this name with this type; the message says why.
    /// </exception>
    public void SetEntityType(long systemId, long entityId, string? text)
    {
        SimulationSystem system = RequireSystem(systemId);
        NativeEntity entity = RequireEntity(system, entityId);
        NativeEntityType value = CompleteEntityType(text);
        EnsureUniqueEntity(system, entity.Name, value, entityId);
        entity.EntityType = value;
        Changed();
    }

    /// <summary>Stores the SISO entity type as typed; unknown or invalid codes are kept and flagged by the Check rules.</summary>
    public void SetEntitySiso(long systemId, long entityId, string? text)
    {
        RequireEntity(RequireSystem(systemId), entityId).SetSisoText(text);
        Changed();
    }

    public void RemoveEntity(long systemId, long entityId)
    {
        SimulationSystem system = RequireSystem(systemId);
        system.RemoveEntity(RequireEntity(system, entityId));
        Changed();
    }

    // ---- Custom columns (each belongs to one system) ----

    /// <summary>Adds a custom column to the system; no other system gets it.</summary>
    public CustomColumnDefinition AddCustomColumn(long systemId, string name, string? unit, CustomColumnType type) =>
        AddCustomColumn(systemId, name, unit, type, id: null);

    /// <summary>Puts the system's columns, fixed and custom, in the order its sheet shows them (<see cref="SimulationSystem.Columns"/>).</summary>
    public void SetColumnOrder(long systemId, IEnumerable<Sheets.SystemColumn> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        RequireSystem(systemId).SetColumnOrder(order);
        Changed();
    }

    public void RenameCustomColumn(long columnId, string name)
    {
        RequireColumn(columnId).Name = RequireName(name, "Column");
        Changed();
    }

    public void SetCustomColumnUnit(long columnId, string? unit)
    {
        RequireColumn(columnId).Unit = unit?.Trim() ?? string.Empty;
        Changed();
    }

    /// <summary>Changes the type; existing values are kept even when they no longer fit (see <see cref="CountInvalidValues"/>).</summary>
    public void SetCustomColumnType(long columnId, CustomColumnType type)
    {
        RequireColumn(columnId).Type = type;
        Changed();
    }

    /// <summary>How many stored values of the column would be invalid under <paramref name="type"/>.</summary>
    public int CountInvalidValues(long columnId, CustomColumnType type)
    {
        RequireColumn(columnId);
        return type == CustomColumnType.Text
            ? 0
            : AllEntities().Count(e => e.CustomValues.TryGetValue(columnId, out string? v) && !CustomColumnDefinition.IsValidValue(type, v));
    }

    /// <summary>How many values the column holds (shown in the Remove Column confirmation).</summary>
    public int CountValues(long columnId)
    {
        RequireColumn(columnId);
        return AllEntities().Count(e => e.CustomValues.ContainsKey(columnId));
    }

    /// <summary>Removes the column and its values from its system.</summary>
    public void RemoveCustomColumn(long columnId)
    {
        CustomColumnDefinition column = RequireColumn(columnId);
        _systems.Find(s => s.CustomColumns.Contains(column))!.RemoveCustomColumn(column);
        Changed();
    }

    /// <summary>Why <paramref name="value"/> cannot go in the custom column (a Number column needs a number), or null.</summary>
    public string? CustomValueProblem(long columnId, string? value)
    {
        CustomColumnDefinition column = RequireColumn(columnId);
        return CustomColumnDefinition.IsValidValue(column.Type, value?.Trim() ?? string.Empty) ? null : $"{column.Name} must be a number.";
    }

    /// <exception cref="DomainRuleException">The system has no such column, or a Number column received a value that is not a number.</exception>
    public void SetCustomValue(long systemId, long entityId, long columnId, string? value)
    {
        SimulationSystem system = RequireSystem(systemId);
        NativeEntity entity = RequireEntity(system, entityId);
        RequireColumnOf(system, columnId);
        if (CustomValueProblem(columnId, value) is { } problem)
        {
            throw new DomainRuleException(problem);
        }

        entity.SetCustomValue(columnId, value?.Trim() ?? string.Empty);
        Changed();
    }

    // ---- SISO Entity List ----

    /// <summary>Replaces every imported entry and keeps custom entries; mappings in systems are untouched.</summary>
    public void ReplaceImported(IEnumerable<SisoEntry> entries, string version)
    {
        string trimmed = version?.Trim() ?? string.Empty;
        SisoList.ReplaceImported(entries, trimmed);
        SisoVersion = trimmed;
        Changed();
    }

    public void SetSisoFieldNames(SisoFieldNames names)
    {
        ArgumentNullException.ThrowIfNull(names);
        SisoFieldNames = names;
        Changed();
    }

    /// <summary>The entities, in tab order, whose SISO Entity Type is <paramref name="code"/> (several may share it).</summary>
    public IReadOnlyList<(SimulationSystem System, NativeEntity Entity)> EntitiesMappedTo(SisoEntityType code) =>
        _systems.SelectMany(s => s.Entities.Where(e => e.SisoType == code).Select(e => (s, e))).ToList();

    public SisoEntry AddCustomEntry(SisoEntityType code, string name)
    {
        SisoEntry entry = SisoList.AddCustom(code, name);
        Changed();
        return entry;
    }

    public void RenameCustomEntry(SisoEntityType code, string name)
    {
        SisoList.RenameCustom(code, name);
        Changed();
    }

    /// <exception cref="DomainRuleException">A system uses the code (it is locked), or the new code already exists.</exception>
    public void ChangeCustomEntryCode(SisoEntityType oldCode, SisoEntityType newCode)
    {
        if (IsUsedDirectly(oldCode))
        {
            throw new DomainRuleException($"{oldCode} is used by a system, so its code can't be changed.");
        }

        SisoList.ChangeCustomCode(oldCode, newCode);
        Changed();
    }

    /// <summary>Removes a custom entry; systems that use it keep the code, which then shows as not in the list.</summary>
    public void RemoveCustomEntry(SisoEntityType code)
    {
        SisoList.RemoveCustom(code);
        Changed();
    }

    public void SetCustomExtraMin(byte value)
    {
        CustomExtraMin = value;
        Changed();
    }

    // ---- Group state (saved with the workbook) ----

    private readonly Dictionary<string, IReadOnlyCollection<string>> _groupStates = new(StringComparer.Ordinal);

    /// <summary>
    /// For each grouped sheet (by <see cref="GroupStateKey"/>), the groups the user turned from their default state:
    /// collapsed on a sheet that opens expanded, expanded on one that opens collapsed. Saved with the workbook, so each
    /// sheet reopens as it was left.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyCollection<string>> GroupStates => _groupStates;

    /// <summary>
    /// The key of a sheet's group state: "system:&lt;id&gt;", "mapping" or "siso_list". (A first build had the list start
    /// closed and kept its opened groups under "list"; that state means the opposite now, so it is no longer read.)
    /// </summary>
    public static string GroupStateKey(Sheets.SheetKind kind, long? systemId) => kind switch
    {
        Sheets.SheetKind.System => "system:" + systemId!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Sheets.SheetKind.SisoMapping => "mapping",
        _ => "siso_list",
    };

    /// <summary>Sets a sheet's turned groups; none removes its entry.</summary>
    public void SetGroupState(string key, IEnumerable<string> toggled)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(toggled);
        var names = toggled.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (names.Count == 0)
        {
            _groupStates.Remove(key);
        }
        else
        {
            _groupStates[key] = names;
        }
    }

    /// <summary>The group states worth saving: those of sheets that still exist (an old or unknown key is dropped).</summary>
    public IEnumerable<KeyValuePair<string, IReadOnlyCollection<string>>> LiveGroupStates() =>
        _groupStates.Where(s => s.Key == GroupStateKey(Sheets.SheetKind.SisoMapping, null)
            || s.Key == GroupStateKey(Sheets.SheetKind.SisoEntityList, null)
            || _systems.Exists(system => GroupStateKey(Sheets.SheetKind.System, system.Id) == s.Key));

    // ---- Restore (storage only: the same rules, but with the stored ids) ----

    internal SimulationSystem RestoreSystem(long id, string name) => AddSystem(name, id);

    internal NativeEntity RestoreEntity(long systemId, long id, string name, string? entityType) => AddEntity(systemId, name, entityType, id);

    internal CustomColumnDefinition RestoreCustomColumn(long systemId, long id, string name, string unit, CustomColumnType type) =>
        AddCustomColumn(systemId, name, unit, type, id);

    /// <summary>Restores a stored value without the Number check: values kept after a type change may not be numbers.</summary>
    internal void RestoreCustomValue(long systemId, long entityId, long columnId, string value)
    {
        SimulationSystem system = RequireSystem(systemId);
        RequireColumnOf(system, columnId);
        RequireEntity(system, entityId).SetCustomValue(columnId, value);
        Changed();
    }

    // ---- Helpers ----

    private SimulationSystem AddSystem(string name, long? id)
    {
        string trimmed = RequireName(name, "System");
        EnsureUniqueSystemName(trimmed, exceptId: null);
        var system = new SimulationSystem(ClaimId(id), trimmed);
        _systems.Add(system);
        Changed();
        return system;
    }

    private NativeEntity AddEntity(long systemId, string name, string? entityType, long? id)
    {
        SimulationSystem system = RequireSystem(systemId);
        string trimmed = RequireName(name, "Entity");
        NativeEntityType type = CompleteEntityType(entityType);
        EnsureUniqueEntity(system, trimmed, type, exceptId: null);
        var entity = new NativeEntity(ClaimId(id), trimmed) { EntityType = type };
        system.AddEntity(entity);
        Changed();
        return entity;
    }

    private static NativeEntityType CompleteEntityType(string? text) =>
        NativeEntityType.TryComplete(text, out NativeEntityType value, out string? problem)
            ? value
            : throw new DomainRuleException(problem!);

    private CustomColumnDefinition AddCustomColumn(long systemId, string name, string? unit, CustomColumnType type, long? id)
    {
        SimulationSystem system = RequireSystem(systemId);
        var column = new CustomColumnDefinition(ClaimId(id), RequireName(name, "Column"), unit?.Trim() ?? string.Empty, type);
        system.AddCustomColumn(column);
        Changed();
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

    private void Changed() => Revision++;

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

    /// <summary>
    /// Why the system cannot hold another entity with this name and this type, or null: the same name is fine with a
    /// different entity type.
    /// </summary>
    internal static string? DuplicateEntityProblem(SimulationSystem system, string name, NativeEntityType entityType, long? exceptId) =>
        !system.HasEntity(name, entityType, exceptId) ? null
        : entityType.IsEmpty
            ? $"{system.Name} already has an entity called \"{name}\" with no entity type. Give one of them an entity type, or another name."
            : $"{system.Name} already has an entity called \"{name}\" with the entity type {entityType}. The same name needs a different entity type.";

    private static void EnsureUniqueEntity(SimulationSystem system, string name, NativeEntityType entityType, long? exceptId)
    {
        if (DuplicateEntityProblem(system, name, entityType, exceptId) is { } problem)
        {
            throw new DomainRuleException(problem);
        }
    }

    private SimulationSystem RequireSystem(long systemId) =>
        FindSystem(systemId) ?? throw new DomainRuleException("This system no longer exists.");

    private static NativeEntity RequireEntity(SimulationSystem system, long entityId) =>
        system.FindEntity(entityId) ?? throw new DomainRuleException($"This entity is no longer in {system.Name}.");

    private CustomColumnDefinition RequireColumn(long columnId) =>
        _systems.Select(s => s.FindCustomColumn(columnId)).FirstOrDefault(c => c is not null) ?? throw NoColumn();

    private static CustomColumnDefinition RequireColumnOf(SimulationSystem system, long columnId) =>
        system.FindCustomColumn(columnId) ?? throw NoColumn();

    private static DomainRuleException NoColumn() => new("This column no longer exists.");
}
