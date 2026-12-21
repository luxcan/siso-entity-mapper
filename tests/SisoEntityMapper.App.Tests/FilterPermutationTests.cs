using System.Globalization;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// Every combination of each sheet's filters, several Kind/Domain/Country/Category choices and several searches, against
/// a rule written here from the filters' description (not from the sheets' code): a row shows only when it passes every
/// filter and the search. Each case also checks the count, the badge, and that Clear All brings every row back. A chip
/// test removes each kind of chip from a sheet with every filter on.
/// </summary>
public sealed class FilterPermutationTests
{
    private const int Any = SisoCodeFilterViewModel.AnyValue;

    /// <summary>Kind, Domain, Country, Category; a combination is tried only where each value exists under the ones before it.</summary>
    private static readonly int[][] s_codeChoices =
    [
        [Any, Any, Any, Any],
        [1, Any, Any, Any],
        [1, 1, Any, Any],
        [1, 1, 222, Any],
        [1, 1, 222, 1],
        [1, 1, 222, 2],
        [1, 2, 225, 1],
        [1, 4, Any, Any],
        [Any, Any, 222, Any],
        [Any, Any, 225, Any],
        [2, Any, Any, Any],
        [2, 2, 222, 1],
        [3, Any, Any, Any],
        [4, Any, Any, Any],
    ];

    private static readonly string[] s_searches = ["", "t80", "mk.2", "1.2.225", "10:001", "air", "trainer", "  Kilo  "];

    private readonly FilterWorkbook _data = new();
    private readonly FakeSheetHost _host;

    public FilterPermutationTests()
    {
        _host = new FakeSheetHost(_data.Workbook);
    }

    private SisoEntityList List => _data.Workbook.SisoList;

    private SisoFieldNames Names => _data.Workbook.SisoFieldNames;

    // ---- System sheets ----

    [Fact]
    public void SystemSheets_EveryCombination_ShowsExactlyTheRowsThatPassEveryFilterAndTheSearch()
    {
        var failures = new List<string>();
        int cases = 0;
        foreach (SimulationSystem system in _data.Workbook.Systems)
        {
            var sheet = new SystemSheetViewModel(_host, system) { IsGrouped = false }; // sheet order: these test the filters
            List<NativeEntity> entities = system.Entities.ToList();
            foreach (TagFilter tag in Enum.GetValues<TagFilter>())
            {
                foreach (StatusFilter status in Enum.GetValues<StatusFilter>())
                {
                    foreach (int[] code in Available(s_codeChoices, entities.Select(e => e.SisoType)))
                    {
                        foreach (string search in s_searches)
                        {
                            cases++;
                            sheet.ClearAllFiltersCommand.Execute(null);
                            sheet.SetFilterCommand.Execute(tag);
                            sheet.SetStatusCommand.Execute(status);
                            string? codeProblem = Choose(sheet.CodeFilter, code);
                            sheet.SearchText = search;

                            List<string> expected = entities
                                .Where(e => PassesTag(e, tag) && PassesStatus(EntryOf(e.SisoType), status, rowNeedsAnEntry: true)
                                    && PassesCode(e.SisoType, code) && SystemRowMatches(e, search))
                                .Select(e => e.Name).ToList();
                            List<string> shown = sheet.RowsView.OfType<EntityRowViewModel>().Where(r => !r.IsPending).Select(r => r.Name).ToList();
                            int filters = (tag == TagFilter.All ? 0 : 1) + (status == StatusFilter.All ? 0 : 1) + code.Count(v => v != Any);
                            Check(failures, $"{system.Name} tag={tag} status={status} code={Text(code)} search=\"{search}\"",
                                codeProblem, expected, shown, sheet, filters, entities.Count, search);
                        }
                    }
                }
            }

            sheet.ClearAllFiltersCommand.Execute(null);
            if (sheet.RowsView.OfType<EntityRowViewModel>().Count(r => !r.IsPending) != entities.Count)
            {
                failures.Add($"{system.Name}: Clear All did not bring every row back");
            }
        }

        Assert.True(cases > 1000, $"only {cases} cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {cases} cases failed:{Environment.NewLine}{string.Join(Environment.NewLine, failures.Take(25))}");
    }

    // ---- SISO Entity List ----

    [Fact]
    public void SisoList_EveryCombination_ShowsExactlyTheEntriesThatPassEveryFilterAndTheSearch()
    {
        var sheet = new SisoListSheetViewModel(_host) { IsGrouped = false }; // code order: these test the filters
        List<SisoEntry> entries = List.Entries.ToList();
        var failures = new List<string>();
        int cases = 0;
        foreach (SourceFilter source in Enum.GetValues<SourceFilter>())
        {
            foreach (UsageFilter usage in Enum.GetValues<UsageFilter>())
            {
                foreach (StatusFilter status in Enum.GetValues<StatusFilter>())
                {
                    foreach (int[] code in Available(s_codeChoices, entries.Select(e => (SisoEntityType?)e.Code)))
                    {
                        foreach (string search in s_searches)
                        {
                            cases++;
                            sheet.ClearAllFiltersCommand.Execute(null);
                            sheet.SetSourceCommand.Execute(source);
                            sheet.SetUsageCommand.Execute(usage);
                            sheet.SetStatusCommand.Execute(status);
                            string? codeProblem = Choose(sheet.CodeFilter, code);
                            sheet.SearchText = search;

                            List<string> expected = entries
                                .Where(e => PassesSource(e, source) && PassesUsage(e.Code, usage) && PassesStatus(e, status, rowNeedsAnEntry: false)
                                    && PassesCode(e.Code, code) && SisoMatches(e.Code.ToString(), SisoHierarchy.PathOf(List, e), search))
                                .Select(e => e.Code + " " + e.Source).ToList();
                            List<string> shown = sheet.RowsView.OfType<SisoEntryRowViewModel>().Where(r => r.Entry is not null)
                                .Select(r => r.Entry!.Code + " " + r.Entry.Source).ToList();
                            int filters = new[] { source != SourceFilter.All, usage != UsageFilter.All, status != StatusFilter.All }.Count(on => on)
                                + code.Count(v => v != Any);
                            Check(failures, $"source={source} usage={usage} status={status} code={Text(code)} search=\"{search}\"",
                                codeProblem, expected, shown, sheet, filters, entries.Count, search);
                        }
                    }
                }
            }
        }

        Assert.True(cases > 1000, $"only {cases} cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {cases} cases failed:{Environment.NewLine}{string.Join(Environment.NewLine, failures.Take(25))}");
    }

    // ---- SISO Mapping ----

    [Fact]
    public void SisoMapping_EveryCombination_ShowsExactlyTheTypesThatPassEveryFilterAndTheSearch()
    {
        var sheet = new SisoMappingSheetViewModel(_host) { IsGrouped = false }; // code order: these test the filters
        IReadOnlyList<SimulationSystem> systems = _data.Workbook.Systems;
        List<SisoEntityType> codes = systems.SelectMany(s => s.Entities).Select(e => e.SisoType).OfType<SisoEntityType>().Distinct().Order().ToList();
        var failures = new List<string>();
        int cases = 0;
        foreach (SourceFilter source in Enum.GetValues<SourceFilter>())
        {
            foreach (StatusFilter status in Enum.GetValues<StatusFilter>())
            {
                foreach (CoverageFilter coverage in Enum.GetValues<CoverageFilter>())
                {
                    foreach (int[] code in Available(s_codeChoices, codes.Select(c => (SisoEntityType?)c)))
                    {
                        foreach (string search in s_searches)
                        {
                            cases++;
                            sheet.ClearAllFiltersCommand.Execute(null);
                            sheet.SetSourceCommand.Execute(source);
                            sheet.SetStatusCommand.Execute(status);
                            sheet.SetCoverageCommand.Execute(coverage);
                            string? codeProblem = Choose(sheet.CodeFilter, code);
                            sheet.SearchText = search;

                            List<string> expected = codes
                                .Where(c => MappingRowPasses(c, systems, source, status, coverage, code, search))
                                .Select(c => c.ToString()).ToList();
                            List<string> shown = sheet.RowsView.Cast<MappingRowViewModel>().Select(r => r.CodeText).ToList();
                            int filters = new[] { source != SourceFilter.All, status != StatusFilter.All, coverage != CoverageFilter.All }.Count(on => on)
                                + code.Count(v => v != Any);
                            Check(failures, $"source={source} status={status} coverage={coverage} code={Text(code)} search=\"{search}\"",
                                codeProblem, expected, shown, sheet, filters, codes.Count, search);
                        }
                    }
                }
            }
        }

        Assert.True(cases > 1000, $"only {cases} cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {cases} cases failed:{Environment.NewLine}{string.Join(Environment.NewLine, failures.Take(25))}");
    }

    // ---- Removing one chip ----

    [Fact]
    public void SystemSheet_RemovingEachChip_ClearsOnlyThatFilter_AndTheCodeFieldsThatDependOnIt()
    {
        string[] chips = ["SISO Tag", "SISO Status", "Kind", "Domain", "Country", "Category"];
        foreach (string chip in chips)
        {
            var sheet = new SystemSheetViewModel(_host, _data.Alpha) { IsGrouped = false };
            sheet.SetFilterCommand.Execute(TagFilter.Tagged);
            sheet.SetStatusCommand.Execute(StatusFilter.Current);
            Assert.Null(Choose(sheet.CodeFilter, [1, 1, 222, 1]));
            Assert.Equal(6, sheet.ActiveFilterCount);

            sheet.ActiveFilters.Single(c => c.Text.StartsWith(chip + ":", StringComparison.Ordinal)).Remove.Execute(null);

            int[] code = AfterRemoving(chip, [1, 1, 222, 1]);
            TagFilter tag = chip == "SISO Tag" ? TagFilter.All : TagFilter.Tagged;
            StatusFilter status = chip == "SISO Status" ? StatusFilter.All : StatusFilter.Current;
            Assert.Equal((tag, status), (sheet.Filter, sheet.StatusFilter));
            Assert.Equal(code, CodeValues(sheet.CodeFilter));
            List<string> expected = _data.Alpha.Entities
                .Where(e => PassesTag(e, tag) && PassesStatus(EntryOf(e.SisoType), status, rowNeedsAnEntry: true) && PassesCode(e.SisoType, code))
                .Select(e => e.Name).ToList();
            Assert.Equal(expected, sheet.RowsView.OfType<EntityRowViewModel>().Where(r => !r.IsPending).Select(r => r.Name));
            Assert.DoesNotContain(sheet.ActiveFilters, c => c.Text.StartsWith(chip + ":", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void SisoListAndMapping_RemovingEachSheetChip_ClearsOnlyThatFilter()
    {
        foreach (string chip in new[] { "Source", "Usage", "Status" })
        {
            var list = new SisoListSheetViewModel(_host);
            list.SetSourceCommand.Execute(SourceFilter.Imported);
            list.SetUsageCommand.Execute(UsageFilter.Used);
            list.SetStatusCommand.Execute(StatusFilter.Current);

            list.ActiveFilters.Single(c => c.Text.StartsWith(chip + ":", StringComparison.Ordinal)).Remove.Execute(null);

            Assert.Equal(
                (chip == "Source" ? SourceFilter.All : SourceFilter.Imported, chip == "Usage" ? UsageFilter.All : UsageFilter.Used, chip == "Status" ? StatusFilter.All : StatusFilter.Current),
                (list.Source, list.Usage, list.StatusFilter));
            Assert.Equal(2, list.ActiveFilterCount);
        }

        foreach (string chip in new[] { "Source", "SISO Status", "Coverage" })
        {
            var mapping = new SisoMappingSheetViewModel(_host);
            mapping.SetSourceCommand.Execute(SourceFilter.Imported);
            mapping.SetStatusCommand.Execute(StatusFilter.Current);
            mapping.SetCoverageCommand.Execute(CoverageFilter.InEverySystem);

            mapping.ActiveFilters.Single(c => c.Text.StartsWith(chip + ":", StringComparison.Ordinal)).Remove.Execute(null);

            Assert.Equal(
                (chip == "Source" ? SourceFilter.All : SourceFilter.Imported, chip == "SISO Status" ? StatusFilter.All : StatusFilter.Current, chip == "Coverage" ? CoverageFilter.All : CoverageFilter.InEverySystem),
                (mapping.Source, mapping.StatusFilter, mapping.Coverage));
            Assert.Equal(2, mapping.ActiveFilterCount);
        }
    }

    // ---- Edits on the SISO Entity List ----

    [Fact]
    public void SisoList_RenamingACustomEntry_KeepsEveryFilter_AndTheSearchReappliesToIt()
    {
        var sheet = new SisoListSheetViewModel(_host);
        sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        Assert.Null(Choose(sheet.CodeFilter, [1, 2, 225, 1]));
        Assert.Equal([FilterWorkbook.F15Trainer], ListCodes(sheet));
        SisoEntryRowViewModel row = sheet.Rows.Single(r => r.Code == FilterWorkbook.F15Trainer);
        sheet.OnCurrentCellChanged(row, SisoListSheetViewModel.NameColumn);

        row.Name = "F-15 Two-Seat Trainer";

        Assert.Equal(SourceFilter.Custom, sheet.Source);
        Assert.Equal([1, 2, 225, 1], CodeValues(sheet.CodeFilter));
        Assert.Equal([FilterWorkbook.F15Trainer], ListCodes(sheet));
        Assert.Equal("F-15 Two-Seat Trainer", sheet.Rows.Single(r => r.Code == FilterWorkbook.F15Trainer).Name);

        sheet.SearchText = "two-seat";
        Assert.Equal([FilterWorkbook.F15Trainer], ListCodes(sheet));
        sheet.SearchText = "f-15 trainer";
        Assert.Empty(ListCodes(sheet));
    }

    [Fact]
    public void SisoList_DeletingTheOnlyEntryOfAChosenCategory_KeepsTheChoice()
    {
        var sheet = new SisoListSheetViewModel(_host);
        _host.FakeDialogs.Confirmations.Enqueue(true);
        Assert.Null(Choose(sheet.CodeFilter, [1, 1, 222, 1]));
        sheet.SetSourceCommand.Execute(SourceFilter.Custom);
        Assert.Equal([FilterWorkbook.TankTrainer], ListCodes(sheet));

        sheet.DeleteEntries([sheet.Rows.Single(r => r.Code == FilterWorkbook.TankTrainer)]);

        Assert.Equal([1, 1, 222, 1], CodeValues(sheet.CodeFilter));
        Assert.Equal(SourceFilter.Custom, sheet.Source);
        Assert.Empty(ListCodes(sheet));
    }

    // ---- The rules, written from the filters' description ----

    private SisoEntry? EntryOf(SisoEntityType? code) => code is { } c && List.TryGet(c, out SisoEntry entry) ? entry : null;

    /// <summary>Tagged: a SISO entity type that is in the list. Not Tagged: none, or one not in the list.</summary>
    private bool PassesTag(NativeEntity entity, TagFilter tag)
    {
        bool tagged = entity.SisoType is { } code && List.Contains(code);
        return tag switch { TagFilter.Tagged => tagged, TagFilter.NotTagged => !tagged, _ => true };
    }

    /// <summary>
    /// Current: SISO-REF-010 still stands behind the entry, its Kind, Domain and Country. Deprecated: it does not. On a system
    /// sheet a row without an entry has no status, so it shows only under All.
    /// </summary>
    private bool PassesStatus(SisoEntry? entry, StatusFilter status, bool rowNeedsAnEntry)
    {
        if (status == StatusFilter.All)
        {
            return true;
        }

        if (entry is null)
        {
            return !rowNeedsAnEntry && status == StatusFilter.Current;
        }

        bool current = !entry.IsDeprecated
            && !Names.DeprecatedKinds.Contains(entry.Code.Kind)
            && !Names.DeprecatedCountries.Contains(entry.Code.Country)
            && !(entry.Code.Domain == 4 && entry.Code.Kind is 1 or 3); // the test data's deprecated domain
        return status == StatusFilter.Current ? current : !current;
    }

    private static bool PassesSource(SisoEntry entry, SourceFilter source) => source switch
    {
        SourceFilter.Imported => !entry.IsCustom,
        SourceFilter.Custom => entry.IsCustom,
        _ => true,
    };

    /// <summary>Used: some entity of some system has exactly this SISO entity type.</summary>
    private bool PassesUsage(SisoEntityType code, UsageFilter usage)
    {
        bool used = _data.Workbook.Systems.SelectMany(s => s.Entities).Any(e => e.SisoType == code);
        return usage switch { UsageFilter.Used => used, UsageFilter.NotUsed => !used, _ => true };
    }

    /// <summary>Each chosen field equals the code's number; a row without a code passes only while nothing is chosen.</summary>
    private static bool PassesCode(SisoEntityType? code, int[] chosen)
    {
        if (code is not { } c)
        {
            return chosen.All(v => v == Any);
        }

        int[] fields = [c.Kind, c.Domain, c.Country, c.Category];
        return Enumerable.Range(0, 4).All(i => chosen[i] == Any || chosen[i] == fields[i]);
    }

    /// <summary>
    /// The search, ignoring case and the spaces around it: a code starts with it (typed with ':' or '.', with or without
    /// leading zeros), or a name contains it as typed.
    /// </summary>
    private static bool SisoMatches(string code, string name, string search)
    {
        string term = search.Trim();
        if (term.Length == 0)
        {
            return true;
        }

        string codeQuery = string.Join(':', term.ToLowerInvariant().Replace('.', ':').Split(':')
            .Select(part => part.Length > 1 && part.All(char.IsAsciiDigit) ? part.TrimStart('0') is { Length: > 0 } t ? t : "0" : part));
        return code.StartsWith(codeQuery, StringComparison.Ordinal)
            || name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || name.Contains(codeQuery, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A system row: its name or own entity type contains the search as typed, or its SISO type or SISO name matches.</summary>
    private bool SystemRowMatches(NativeEntity entity, string search)
    {
        string term = search.Trim();
        if (term.Length == 0)
        {
            return true;
        }

        SisoEntry? entry = EntryOf(entity.SisoType);
        return entity.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || entity.EntityType.Value.Contains(term, StringComparison.OrdinalIgnoreCase)
            || SisoMatches(entity.SisoType?.ToString() ?? string.Empty, entry is null ? string.Empty : SisoHierarchy.PathOf(List, entry), search);
    }

    private bool MappingRowPasses(
        SisoEntityType code, IReadOnlyList<SimulationSystem> systems, SourceFilter source, StatusFilter status, CoverageFilter coverage, int[] chosen, string search)
    {
        SisoEntry? entry = EntryOf(code);
        bool sourceOk = source switch
        {
            SourceFilter.Imported => entry is not null && List.IsImported(code),
            SourceFilter.Custom => entry is not null && !List.IsImported(code),
            _ => true,
        };
        int mappedIn = systems.Count(s => s.Entities.Any(e => e.SisoType == code));
        bool coverageOk = coverage switch
        {
            CoverageFilter.InEverySystem => mappedIn == systems.Count,
            CoverageFilter.MissingInSome => mappedIn < systems.Count,
            _ => true,
        };
        string name = entry is null ? "Not in SISO Entity List" : SisoHierarchy.PathOf(List, entry);
        bool searchOk = SisoMatches(code.ToString(), name, search)
            || systems.SelectMany(s => s.Entities).Any(e => e.SisoType == code && e.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
        return sourceOk && PassesStatus(entry, status, rowNeedsAnEntry: true) && coverageOk && PassesCode(code, chosen) && searchOk;
    }

    // ---- Helpers ----

    /// <summary>The choices whose every value exists among the codes matching the values before it (what the panel offers).</summary>
    private static IEnumerable<int[]> Available(int[][] choices, IEnumerable<SisoEntityType?> rowCodes)
    {
        List<SisoEntityType> codes = rowCodes.OfType<SisoEntityType>().ToList();
        foreach (int[] choice in choices)
        {
            List<SisoEntityType> left = codes;
            bool ok = true;
            for (int field = 0; field < 4 && ok; field++)
            {
                if (choice[field] == Any)
                {
                    continue;
                }

                left = left.Where(c => new[] { c.Kind, c.Domain, c.Country, c.Category }[field] == choice[field]).ToList();
                ok = left.Count > 0;
            }

            if (ok)
            {
                yield return choice;
            }
        }
    }

    /// <summary>Chooses Kind, Domain, Country, Category in that order; says what did not stick, else null.</summary>
    private static string? Choose(SisoCodeFilterViewModel filter, int[] code)
    {
        filter.KindFilter = code[0];
        filter.DomainFilter = code[1];
        filter.CountryFilter = code[2];
        filter.CategoryFilter = code[3];
        int[] actual = CodeValues(filter);
        return actual.SequenceEqual(code) ? null : $"code filter is {Text(actual)}, not {Text(code)}";
    }

    private static int[] CodeValues(SisoCodeFilterViewModel filter) => [filter.KindFilter, filter.DomainFilter, filter.CountryFilter, filter.CategoryFilter];

    /// <summary>A code chip's × clears that field and the fields that need it: Domain and Category need Kind; Category needs Domain and Country.</summary>
    private static int[] AfterRemoving(string chip, int[] code) => chip switch
    {
        "Kind" => [Any, Any, code[2], Any],
        "Domain" => [code[0], Any, code[2], Any],
        "Country" => [code[0], code[1], Any, Any],
        "Category" => [code[0], code[1], code[2], Any],
        _ => code,
    };

    private static string Text(int[] code) => string.Join(':', code.Select(v => v == Any ? "*" : v.ToString(CultureInfo.InvariantCulture)));

    private static List<string> ListCodes(SisoListSheetViewModel sheet) =>
        sheet.RowsView.OfType<SisoEntryRowViewModel>().Where(r => r.Entry is not null).Select(r => r.Code).ToList();

    private static void Check(
        List<string> failures, string what, string? codeProblem, List<string> expected, List<string> shown, SheetViewModel sheet, int filters, int total, string search)
    {
        if (codeProblem is not null)
        {
            failures.Add($"{what}: {codeProblem}");
        }

        if (!expected.SequenceEqual(shown))
        {
            failures.Add($"{what}: expected [{string.Join(", ", expected)}] but shown [{string.Join(", ", shown)}]");
        }

        string count = string.Format(CultureInfo.CurrentCulture, "{0:N0} of {1:N0}", shown.Count, total);
        bool filtered = filters > 0 || search.Length > 0;
        if (sheet.ActiveFilterCount != filters || sheet.ShownCountText != count || sheet.IsFiltered != filtered)
        {
            failures.Add($"{what}: badge {sheet.ActiveFilterCount} (expected {filters}), count \"{sheet.ShownCountText}\" (expected \"{count}\"), filtered {sheet.IsFiltered} (expected {filtered})");
        }
    }
}
