namespace SisoEntityMapper.Core;

/// <summary>
/// All SISO entity types known to the workbook: the SISO-REF-010 import plus the user's custom entries.
/// A custom code can share a code with an imported entry only after a re-import (flagged by the custom-entry check).
/// </summary>
public sealed class SisoEntityList
{
    private readonly Dictionary<SisoEntityType, SisoEntry> _imported = [];
    private readonly Dictionary<SisoEntityType, SisoEntry> _custom = [];
    private IReadOnlyList<SisoEntry>? _sorted;

    public int ImportedCount => _imported.Count;

    public int CustomCount => _custom.Count;

    public int Count => _imported.Count + _custom.Count;

    /// <summary>Changes on every add, rename, code change, removal or re-import; lets caches know when to rebuild.</summary>
    public int Revision { get; private set; }

    /// <summary>All entries sorted numerically by code; an imported entry comes before a custom one with the same code.</summary>
    public IReadOnlyList<SisoEntry> Entries => _sorted ??= _imported.Values
        .Concat(_custom.Values)
        .OrderBy(e => e.Code)
        .ThenBy(e => e.Source)
        .ToList();

    /// <summary>Finds the entry for a code; the imported entry wins when a custom one shares its code.</summary>
    public bool TryGet(SisoEntityType code, out SisoEntry entry)
    {
        if (_imported.TryGetValue(code, out SisoEntry? imported))
        {
            entry = imported;
            return true;
        }

        if (_custom.TryGetValue(code, out SisoEntry? custom))
        {
            entry = custom;
            return true;
        }

        entry = null!;
        return false;
    }

    /// <summary>The custom entry with this code, or null (an imported entry with the same code is ignored).</summary>
    public SisoEntry? FindCustom(SisoEntityType code) => _custom.GetValueOrDefault(code);

    public bool Contains(SisoEntityType code) => _imported.ContainsKey(code) || _custom.ContainsKey(code);

    public bool IsImported(SisoEntityType code) => _imported.ContainsKey(code);

    public bool IsCustom(SisoEntityType code) => _custom.ContainsKey(code);

    /// <summary>Why <paramref name="code"/> cannot be a new custom code, or null when it can.</summary>
    public string? NewCodeProblem(SisoEntityType code) => Contains(code) ? $"{code} is already in the SISO Entity List." : null;

    /// <summary>Why <paramref name="name"/> cannot be a SISO name, or null when it can.</summary>
    public static string? NameProblem(string? name) => string.IsNullOrWhiteSpace(name) ? "A SISO name is required." : null;

    /// <summary>
    /// A custom entry keeps only its own name: its place in the list (its Parent) comes from its code, so it follows
    /// renames above it (<see cref="SisoHierarchy.PathOf"/>). A path typed or saved before ("ABC › ABC kid") keeps its
    /// last level.
    /// </summary>
    private static string CustomName(string name) => RequireName(SisoEntry.OwnNameOf(name ?? string.Empty));

    internal SisoEntry AddCustom(SisoEntityType code, string name)
    {
        if (NewCodeProblem(code) is { } problem)
        {
            throw new DomainRuleException(problem);
        }

        var entry = new SisoEntry(code, CustomName(name), SisoSource.Custom);
        _custom.Add(code, entry);
        Invalidate();
        return entry;
    }

    internal void RenameCustom(SisoEntityType code, string name)
    {
        _custom[code] = RequireCustom(code) with { Name = CustomName(name) };
        Invalidate();
    }

    internal void ChangeCustomCode(SisoEntityType oldCode, SisoEntityType newCode)
    {
        SisoEntry entry = RequireCustom(oldCode);
        if (oldCode == newCode)
        {
            return;
        }

        if (NewCodeProblem(newCode) is { } problem)
        {
            throw new DomainRuleException(problem);
        }

        _custom.Remove(oldCode);
        _custom.Add(newCode, entry with { Code = newCode });
        Invalidate();
    }

    internal void RemoveCustom(SisoEntityType code)
    {
        RequireCustom(code);
        _custom.Remove(code);
        Invalidate();
    }

    /// <summary>
    /// Replaces the imported entries. One that does not say which version added or deprecated it keeps what the list knew
    /// of its code, or, when that is new to the list, gets <paramref name="version"/>.
    /// </summary>
    internal void ReplaceImported(IEnumerable<SisoEntry> entries, string version)
    {
        var replacement = new Dictionary<SisoEntityType, SisoEntry>();
        foreach (SisoEntry entry in entries)
        {
            if (entry.Source != SisoSource.Imported)
            {
                throw new DomainRuleException($"{entry.Code} isn't an imported entity.");
            }

            SisoEntry? known = _imported.GetValueOrDefault(entry.Code);
            SisoEntry dated = entry with
            {
                AddedWith = entry.AddedWith ?? (known is null ? version : known.AddedWith),
                DeprecatedWith = !entry.IsDeprecated ? null : entry.DeprecatedWith ?? (known?.IsDeprecated == true ? known.DeprecatedWith : version),
            };
            if (!replacement.TryAdd(entry.Code, dated))
            {
                throw new DomainRuleException($"{entry.Code} appears more than once in the file.");
            }
        }

        _imported.Clear();
        foreach (KeyValuePair<SisoEntityType, SisoEntry> pair in replacement)
        {
            _imported.Add(pair.Key, pair.Value);
        }

        Invalidate();
    }

    private void Invalidate()
    {
        _sorted = null;
        Revision++;
    }

    private SisoEntry RequireCustom(SisoEntityType code) =>
        _custom.TryGetValue(code, out SisoEntry? entry)
            ? entry
            : throw new DomainRuleException($"{code} isn't a custom entity.");

    private static string RequireName(string name) =>
        NameProblem(name) is { } problem ? throw new DomainRuleException(problem) : name.Trim();
}
