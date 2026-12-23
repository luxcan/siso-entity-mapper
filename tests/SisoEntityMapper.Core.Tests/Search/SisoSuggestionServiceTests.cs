using System.Diagnostics;
using System.Text.RegularExpressions;
using SisoEntityMapper.Core.Mapping;
using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.Core.Tests.Search;

public class SisoSuggestionServiceTests
{
    private static SuggestionResult Search(SampleWorkbook sample, string query, string systemName = "System B") =>
        new SisoSuggestionService(sample.Workbook.SisoList)
            .Search(query, sample.System(systemName), UsageIndex.Build(sample.Workbook));

    [Theory]
    [InlineData("", true)]
    [InlineData("1:2:22", true)]
    [InlineData("1:2:222:1:3:0:0", true)]
    [InlineData("2:2", false)]
    [InlineData("type 1", true)]
    [InlineData("bomber", false)]
    public void Matches_ByCodePrefixOrPartOfTheName(string normalizedQuery, bool expected)
    {
        Assert.Equal(expected, SisoSuggestionService.Matches(normalizedQuery, "1:2:222:1:3:0:0", "fighter, type 1"));
    }

    [Theory]
    [InlineData("air fighter", "fight", true)]
    [InlineData("dogfight", "fight", false)]
    [InlineData("dogfight fighter", "fight", true)]          // the first hit is inside a word, a later one starts one
    [InlineData("fighter/air defense", "air", true)]         // after '/'
    [InlineData("f-35 joint strike fighter (jsf)", "(jsf", false)] // a non-word char after a space: no boundary, as in the regex
    [InlineData("f-35(jsf)", "(jsf", true)]                  // a non-word char right after a word char
    [InlineData("mk_2 trainer", "2", false)]                 // '_' is a word char
    [InlineData("type 1", "1", true)]
    [InlineData("type 1", "", false)]
    [InlineData("", "a", false)]
    [InlineData("baaa", "aa", false)]                        // overlapping hits, all inside the word
    [InlineData("é-fighter", "fighter", true)]
    [InlineData("éfighter", "fighter", false)]               // é is a letter
    [InlineData("a‍fighter", "fighter", false)]         // the regex treats zero-width joiners as word chars at a boundary
    [InlineData("a‌fighter", "fighter", false)]
    [InlineData("aःfighter", "fighter", true)]          // a spacing combining mark (Mc) is not a word char
    public void ContainsAtWordStart_AgreesWithTheRegexWordBoundary(string text, string value, bool expected)
    {
        bool viaRegex = value.Length > 0 && Regex.IsMatch(text, @"\b" + Regex.Escape(value), RegexOptions.CultureInvariant);

        Assert.Equal(expected, SisoSuggestionService.ContainsAtWordStart(text, value, StringComparison.Ordinal));
        Assert.Equal(viaRegex, expected);
    }

    [Fact]
    public void ContainsAtWordStart_IgnoresCaseWhenAsked()
    {
        Assert.True(SisoSuggestionService.ContainsAtWordStart("f-35 lightning ii", "Lightning", StringComparison.OrdinalIgnoreCase));
        Assert.False(SisoSuggestionService.ContainsAtWordStart("f-35 lightning ii", "Lightning", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("mk:2", "Mk.2", true)]     // normalizing turned the dot into a colon: the text as typed still finds it
    [InlineData("mk:2", "MK.2", true)]
    [InlineData("mk:2", null, false)]
    [InlineData("mk:2", "   ", false)]
    [InlineData("mk:3", "Mk.3", false)]
    public void Matches_ByTheNameAsTyped(string normalizedQuery, string? typedQuery, bool expected)
    {
        Assert.Equal(expected, SisoSuggestionService.Matches(normalizedQuery, "1:2:222:1:3:0:0", "f-15 mk.2", typedQuery));
    }

    [Fact]
    public void Search_CodePrefixRanksUsedElsewhereThenUsedHereThenUnused()
    {
        SuggestionResult result = Search(new SampleWorkbook(), "1:2:222:");

        Assert.Equal(
            [
                "1:2:222:1:3:0:200", "1:2:222:50:1:0:0", "1:2:222:50:1:0:200",
                "1:2:222:1:3:0:0", "1:2:222:20:1:0:0", "1:2:222:21:1:0:0",
                "1:2:222:1:4:0:0",
            ],
            result.Items.Take(7).Select(s => s.Entry.Code.ToString()));
        Assert.Equal((8, 8), (result.Items.Count, result.Total));
        Assert.Equal("8 matches", result.HeaderText);
    }

    [Fact]
    public void Search_OffersTheBest25_AndCountsThemAll()
    {
        var sample = new SampleWorkbook();
        for (int i = 1; i <= 30; i++)
        {
            sample.Workbook.AddCustomEntry(SisoEntityType.Parse($"1:1:77:1:{i}:0:0"), $"Type {i}");
        }

        SuggestionResult result = Search(sample, "1:1:77:");

        Assert.Equal((25, 30), (result.Items.Count, result.Total));
        Assert.Equal("Showing 25 of 30 · keep typing to narrow", result.HeaderText);
    }

    [Fact]
    public void Search_UnusedDeprecatedCodesComeLastButUsedOnesKeepTheirRank()
    {
        var workbook = new Workbook();
        workbook.ReplaceImported(
            [
                new SisoEntry(SisoEntityType.Parse("1:3:2:61:1:0:0"), "Container Class", SisoSource.Imported) { IsDeprecated = true },
                new SisoEntry(SisoEntityType.Parse("1:3:2:61:2:0:0"), "Old Used Class", SisoSource.Imported) { IsDeprecated = true },
                new SisoEntry(SisoEntityType.Parse("1:3:2:81:3:0:0"), "Container Ship", SisoSource.Imported),
            ],
            "test");
        SimulationSystem system = workbook.AddSystem("System A");
        NativeEntity entity = workbook.AddEntity(system.Id, "Ship_01");
        workbook.SetEntitySiso(system.Id, entity.Id, "1:3:2:61:2:0:0");

        SuggestionResult result = new SisoSuggestionService(workbook.SisoList)
            .Search("1:3:2:", workbook.AddSystem("System B"), UsageIndex.Build(workbook));

        Assert.Equal(
            ["1:3:2:61:2:0:0", "1:3:2:81:3:0:0", "1:3:2:61:1:0:0"],
            result.Items.Select(s => s.Entry.Code.ToString()));
    }

    [Fact]
    public void Search_TagsCustomAndUsage()
    {
        SuggestionResult result = Search(new SampleWorkbook(), "1:2:222:");

        Suggestion trainer = result.Items[0];
        Assert.True(trainer.Entry.IsCustom);
        Assert.Equal("Used by System A", trainer.UsageText);
        Assert.Equal("Used by System A, System C", result.Items[1].UsageText);
        Assert.Equal("Used Here", result.Items[3].UsageText);
        Assert.Equal(string.Empty, result.Items[6].UsageText);
    }

    [Fact]
    public void Search_MatchesByNameCaseInsensitively()
    {
        SuggestionResult result = Search(new SampleWorkbook(), "HELI");

        Assert.Equal(
            ["1:2:222:20:1:0:0", "1:2:222:21:1:0:0", "1:2:225:20:1:0:0"],
            result.Items.Select(s => s.Entry.Code.ToString()));
        Assert.Equal("3 matches", result.HeaderText);
    }

    [Fact]
    public void Search_PartialFieldMatchesEveryCodeStartingWithIt()
    {
        SuggestionResult result = Search(new SampleWorkbook(), "1:2:222:2");

        Assert.Equal(["1:2:222:20:1:0:0", "1:2:222:21:1:0:0"], result.Items.Select(s => s.Entry.Code.ToString()));
    }

    [Fact]
    public void Search_IgnoresLeadingZerosAndDotSeparators()
    {
        var sample = new SampleWorkbook();

        Assert.Equal(
            Search(sample, "1:2:222:").Items.Select(s => s.Entry.Code),
            Search(sample, "01.002.0222.").Items.Select(s => s.Entry.Code));
    }

    [Fact]
    public void Search_SingleMatchHeader()
    {
        Assert.Equal("1 match", Search(new SampleWorkbook(), "submarine").HeaderText);
    }

    [Fact]
    public void Search_ByDottedName_RanksAWordStartFirst()
    {
        var sample = new SampleWorkbook();
        sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:50:2:0:201"), "Gun XMk.2");
        sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:50:2:0:202"), "Rifle Mk.2");

        SuggestionResult result = Search(sample, "Mk.2");

        Assert.Equal(["Rifle Mk.2", "Gun XMk.2"], result.Items.Select(s => s.Entry.Name));
    }

    [Fact]
    public void Search_RebuildsItsIndexWhenTheListChanges()
    {
        var sample = new SampleWorkbook();
        var service = new SisoSuggestionService(sample.Workbook.SisoList);
        UsageIndex usage = UsageIndex.Build(sample.Workbook);
        Assert.Equal(0, service.Search("drone x", sample.System("System B"), usage).Total);

        sample.Workbook.AddCustomEntry(SisoEntityType.Parse("1:2:222:50:2:0:200"), "Drone X");

        Assert.Equal(1, service.Search("drone x", sample.System("System B"), usage).Total);
    }

    [Theory]
    [InlineData("1:2:222:99:9:0:0", true)]
    [InlineData("1:2:222:1:3:0:0", false)]
    [InlineData("1:2:222:1:3:0:200", false)]
    [InlineData("1:2:", false)]
    public void CanAddAsCustom_OnlyForValidCodesNotInTheList(string query, bool expected)
    {
        var sample = new SampleWorkbook();

        Assert.Equal(expected, new SisoSuggestionService(sample.Workbook.SisoList).CanAddAsCustom(query));
    }

    [Fact]
    public void Search_TwentyThousandEntriesIsFastEnough()
    {
        var workbook = new Workbook();
        IEnumerable<SisoEntry> entries =
            from country in Enumerable.Range(1, 40)
            from category in Enumerable.Range(1, 50)
            from specific in Enumerable.Range(0, 10)
            select new SisoEntry(
                new SisoEntityType(1, 2, (ushort)country, (byte)category, 1, (byte)specific, 0),
                $"Platform {country} {category} Variant {specific}",
                SisoSource.Imported);
        workbook.ReplaceImported(entries, "bench");
        SimulationSystem system = workbook.AddSystem("System A");
        var service = new SisoSuggestionService(workbook.SisoList);
        UsageIndex usage = UsageIndex.Build(workbook);
        service.Search("1:2:", system, usage);

        var stopwatch = Stopwatch.StartNew();
        const int runCount = 5;
        for (int i = 0; i < runCount; i++)
        {
            service.Search(i % 2 == 0 ? "1:2:3" : "variant 7", system, usage);
        }

        stopwatch.Stop();
        Assert.Equal(20_000, workbook.SisoList.Count);
        Assert.True(stopwatch.ElapsedMilliseconds / runCount < 100, $"Average {stopwatch.ElapsedMilliseconds / runCount} ms");
    }
}
