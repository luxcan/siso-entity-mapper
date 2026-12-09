namespace SisoEntityMapper.Core;

/// <summary>
/// Aggregate root: N systems, the SISO Entity List, custom columns, fallback rules and overrides.
/// Every mutation goes through this class so its invariants hold:
/// unique names, references only to entities of the right system, and cascades when things are removed.
/// </summary>
public sealed class Workbook
{
    public const byte DefaultCustomExtraMin = 200;

    private readonly List<SimulationSystem> _systems = [];
    private readonly List<CustomColumnDefinition> _customColumns = [];
    private readonly List<FallbackRule> _fallbackRules = [];
    private readonly Dictionary<(SisoEntityType Code, long SystemId), MappingOverride> _overrides = [];
    private long _nextId = 1;

    public string SisoVersion { get; private set; } = string.Empty;

    /// <summary>Lowest Extra value for custom codes (project convention, default 200).</summary>
    public byte CustomExtraMin { get; private set; } = DefaultCustomExtraMin;

    public IReadOnlyList<SimulationSystem> Systems => _systems;

    public SisoEntityList SisoList { get; } = new();

    public IReadOnlyList<CustomColumnDefinition> CustomColumns => _customColumns;

    public IReadOnlyList<FallbackRule> FallbackRules => _fallbackRules;

    public IEnumerable<MappingOverride> Overrides => _overrides.Values;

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
            throw new DomainRuleException("The New Position Is Outside The System List.");
        }

        _systems.Remove(system);
        _systems.Insert(newIndex, system);
    }

    /// <summary>Removes the system with its entities, rule targets and overrides.</summary>
    public void RemoveSystem(long systemId)
    {
        SimulationSystem system = RequireSystem(systemId);
        foreach (FallbackRule rule in _fallbackRules)
        {
            rule.RemoveSystem(systemId);
        }

        RemoveOverridesWhere(o => o.SystemId == systemId);
        _systems.Remove(system);
    }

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

    /// <exception cref="DomainRuleException">The text is not 7 colon-separated numeric parts.</exception>
    public void SetEntityType(long systemId, long entityId, string? text)
    {
        NativeEntity entity = RequireEntity(RequireSystem(systemId), entityId);
        entity.EntityType = NativeEntityType.TryParse(text, out NativeEntityType parsed)
            ? parsed
            : throw new DomainRuleException("An Entity Type Needs 7 Numeric Parts Separated By ':'.");
    }

    /// <summary>Stores the SISO entity type as typed; unknown or invalid codes are kept and flagged by the Check rules.</summary>
    public void SetEntitySiso(long systemId, long entityId, string? text) =>
        RequireEntity(RequireSystem(systemId), entityId).SetSisoText(text);

    public void SetFallbackTarget(long systemId, long entityId, bool isFallbackTarget) =>
        RequireEntity(RequireSystem(systemId), entityId).IsFallbackTarget = isFallbackTarget;

    /// <summary>Removes the entity and clears the rule targets and overrides that point at it.</summary>
    public void RemoveEntity(long systemId, long entityId)
    {
        SimulationSystem system = RequireSystem(systemId);
        NativeEntity entity = RequireEntity(system, entityId);
        foreach (FallbackRule rule in _fallbackRules)
        {
            rule.RemoveEntity(entityId);
        }

        RemoveOverridesWhere(o => o.EntityId == entityId);
        system.RemoveEntity(entity);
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

    /// <exception cref="DomainRuleException">A Number column received a value that is not a number.</exception>
    public void SetCustomValue(long systemId, long entityId, long columnId, string? value)
    {
        CustomColumnDefinition column = RequireColumn(columnId);
        NativeEntity entity = RequireEntity(RequireSystem(systemId), entityId);
        string trimmed = value?.Trim() ?? string.Empty;
        if (!CustomColumnDefinition.IsValidValue(column.Type, trimmed))
        {
            throw new DomainRuleException($"{column.Name} Needs A Number.");
        }

        entity.SetCustomValue(columnId, trimmed);
    }

    // ---- SISO Entity List ----

    /// <summary>Replaces every imported entry and keeps custom entries; mappings in systems are untouched.</summary>
    public void ReplaceImported(IEnumerable<SisoEntry> entries, string version)
    {
        SisoList.ReplaceImported(entries);
        SisoVersion = version?.Trim() ?? string.Empty;
    }

    public SisoEntry AddCustomEntry(SisoEntityType code, string name) => SisoList.AddCustom(code, name);

    public void RenameCustomEntry(SisoEntityType code, string name) => SisoList.RenameCustom(code, name);

    /// <exception cref="DomainRuleException">A system uses the code (it is locked), or the new code already exists.</exception>
    public void ChangeCustomEntryCode(SisoEntityType oldCode, SisoEntityType newCode)
    {
        if (IsUsedDirectly(oldCode))
        {
            throw new DomainRuleException($"{oldCode} Is Used By A System, So Its Code Is Locked.");
        }

        SisoList.ChangeCustomCode(oldCode, newCode);
    }

    /// <summary>Removes a custom entry; systems that use it keep the code, which then shows as not in the list.</summary>
    public void RemoveCustomEntry(SisoEntityType code) => SisoList.RemoveCustom(code);

    public void SetCustomExtraMin(byte value) => CustomExtraMin = value;

    // ---- Fallback rules ----

    public FallbackRule AddFallbackRule(SisoPattern pattern, string? description = null) =>
        AddFallbackRule(pattern, description, id: null);

    public void ChangeFallbackPattern(long ruleId, SisoPattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        EnsureUniquePattern(pattern, ruleId);
        RequireRule(ruleId).Pattern = pattern;
    }

    public void SetFallbackDescription(long ruleId, string? description) =>
        RequireRule(ruleId).Description = description?.Trim() ?? string.Empty;

    /// <summary>Sets (or clears with null) the entity a system shows for this rule.</summary>
    public void SetFallbackTarget(long ruleId, long systemId, long? entityId)
    {
        FallbackRule rule = RequireRule(ruleId);
        SimulationSystem system = RequireSystem(systemId);
        if (entityId is long id)
        {
            RequireEntity(system, id);
        }

        rule.SetTarget(systemId, entityId);
    }

    public void RemoveFallbackRule(long ruleId) => _fallbackRules.Remove(RequireRule(ruleId));

    // ---- Overrides ----

    public void SetOverride(SisoEntityType code, long systemId, long entityId)
    {
        RequireEntity(RequireSystem(systemId), entityId);
        _overrides[(code, systemId)] = new MappingOverride(code, systemId, entityId);
    }

    public bool ClearOverride(SisoEntityType code, long systemId) => _overrides.Remove((code, systemId));

    public bool TryGetOverride(SisoEntityType code, long systemId, out MappingOverride mappingOverride)
    {
        if (_overrides.TryGetValue((code, systemId), out MappingOverride? found))
        {
            mappingOverride = found;
            return true;
        }

        mappingOverride = null!;
        return false;
    }

    // ---- Restore (storage only: the same rules, but with the stored ids) ----

    internal SimulationSystem RestoreSystem(long id, string name) => AddSystem(name, id);

    internal NativeEntity RestoreEntity(long systemId, long id, string name) => AddEntity(systemId, name, id);

    internal CustomColumnDefinition RestoreCustomColumn(long id, string name, string unit, CustomColumnType type) =>
        AddCustomColumn(name, unit, type, id);

    internal FallbackRule RestoreFallbackRule(long id, SisoPattern pattern, string description) =>
        AddFallbackRule(pattern, description, id);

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

    private FallbackRule AddFallbackRule(SisoPattern pattern, string? description, long? id)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        EnsureUniquePattern(pattern, exceptId: null);
        var rule = new FallbackRule(ClaimId(id), pattern, description?.Trim() ?? string.Empty);
        _fallbackRules.Add(rule);
        return rule;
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
        AllEntities().Any(e => !e.IsFallbackTarget && e.SisoType == code);

    private void RemoveOverridesWhere(Func<MappingOverride, bool> predicate)
    {
        foreach ((SisoEntityType Code, long SystemId) key in _overrides.Where(p => predicate(p.Value)).Select(p => p.Key).ToList())
        {
            _overrides.Remove(key);
        }
    }

    private static string RequireName(string? name, string what) =>
        string.IsNullOrWhiteSpace(name) ? throw new DomainRuleException($"A {what} Name Is Required.") : name.Trim();

    private void EnsureUniqueSystemName(string name, long? exceptId)
    {
        if (_systems.Exists(s => s.Id != exceptId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainRuleException($"A System Named \"{name}\" Already Exists.");
        }
    }

    private static void EnsureUniqueEntityName(SimulationSystem system, string name, long? exceptId)
    {
        if (system.HasEntityNamed(name, exceptId))
        {
            throw new DomainRuleException($"{system.Name} Already Has An Entity Named \"{name}\".");
        }
    }

    private void EnsureUniquePattern(SisoPattern pattern, long? exceptId)
    {
        if (_fallbackRules.Exists(r => r.Id != exceptId && r.Pattern.Equals(pattern)))
        {
            throw new DomainRuleException($"A Fallback Rule For {pattern.ToShortString()} Already Exists.");
        }
    }

    private SimulationSystem RequireSystem(long systemId) =>
        FindSystem(systemId) ?? throw new DomainRuleException("The System No Longer Exists.");

    private static NativeEntity RequireEntity(SimulationSystem system, long entityId) =>
        system.FindEntity(entityId) ?? throw new DomainRuleException($"The Entity Is Not Part Of {system.Name}.");

    private CustomColumnDefinition RequireColumn(long columnId) =>
        _customColumns.Find(c => c.Id == columnId) ?? throw new DomainRuleException("The Column No Longer Exists.");

    private FallbackRule RequireRule(long ruleId) =>
        _fallbackRules.Find(r => r.Id == ruleId) ?? throw new DomainRuleException("The Fallback Rule No Longer Exists.");
}
