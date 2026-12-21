using System.Globalization;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Mapping;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One row of the SISO Mapping sheet: a SISO entity type that at least one entity maps to, where it comes from, its
/// status, in how many systems it is mapped, and per system the entities that map to it. Read-only.
/// </summary>
public sealed class MappingRowViewModel
{
    internal MappingRowViewModel(MappingCoverage coverage, IReadOnlyList<IReadOnlyList<MappedEntityViewModel>> entities)
    {
        Coverage = coverage;
        Entities = entities;
        CoverageText = string.Format(CultureInfo.CurrentCulture, Strings.CoverageFormat, coverage.SystemsMapped, coverage.EntitiesBySystem.Count);
    }

    public MappingCoverage Coverage { get; }

    public SisoEntityType Code => Coverage.Code;

    public SisoEntry? Entry => Coverage.Entry;

    /// <summary>Per system, in tab order, the entities that map to the type (several are fine; none shows a dash).</summary>
    public IReadOnlyList<IReadOnlyList<MappedEntityViewModel>> Entities { get; }

    public int SheetRow { get; internal set; }

    /// <summary>The Kind divider the row sits under when grouped, e.g. "Platform · Kind 1".</summary>
    public string GroupKind { get; internal set; } = Core.Sheets.SisoGroup.NotListedLabel;

    /// <summary>The Domain divider, e.g. "Air · Domain 1:2"; empty in the last group (not in the list).</summary>
    public string GroupDomain { get; internal set; } = string.Empty;

    /// <summary>The Category divider, e.g. "Fighter/Air Defense · Category 1:2:*:1"; empty in the last group.</summary>
    public string GroupCategory { get; internal set; } = string.Empty;

    internal long GroupOrder { get; set; } = Core.Sheets.SisoGroup.NotListed.Order;

    public string CodeText => Code.ToString();

    /// <summary>The entry's whole name, or that the code is not in the SISO Entity List.</summary>
    public string NameText { get; internal set; } = string.Empty;

    /// <summary>Imported or Custom; empty when the code is not in the list.</summary>
    public string SourceText { get; internal set; } = string.Empty;

    public bool IsCustom { get; internal set; }

    public bool IsUnknown => Entry is null;

    public string StatusText { get; internal set; } = string.Empty;

    /// <summary>Deprecated in SISO-REF-010 (amber), with the reason in <see cref="StatusTip"/>.</summary>
    public bool IsNotCurrent { get; internal set; }

    public string StatusTip { get; internal set; } = string.Empty;

    /// <summary>"3 of 4": in how many systems some entity maps to it.</summary>
    public string CoverageText { get; }

    /// <summary>Some system has no entity for it (amber).</summary>
    public bool IsMissingInSome => !Coverage.IsInEverySystem;

    /// <summary>A system's cell as text (copying): the entity names, comma-separated.</summary>
    public string SystemText(int systemIndex) => string.Join(", ", Entities[systemIndex].Select(e => e.Name));

    /// <summary>
    /// Whether the row matches a search: its code or SISO name by the normalized query
    /// (<see cref="SisoSuggestionService.Normalize"/>), or the name of an entity that maps to it by the text as typed.
    /// </summary>
    internal bool MatchesSearch(string normalizedQuery, string term) =>
        normalizedQuery.Length == 0
        || SisoSuggestionService.Matches(normalizedQuery, CodeText, NameText.ToLowerInvariant(), term)
        || Entities.Any(list => list.Any(e => e.Name.Contains(term, StringComparison.OrdinalIgnoreCase)));
}
