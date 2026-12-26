using SisoEntityMapper.Core.Search;

namespace SisoEntityMapper.Core.Tests.Search;

public class SearchHighlightsTests
{
    /// <summary>The text with each highlighted part in brackets, e.g. "Truck[_A]".</summary>
    private static string Marked(string text, IReadOnlyList<(int Start, int Length)> ranges)
    {
        string marked = text;
        foreach ((int start, int length) in ranges.Reverse())
        {
            marked = marked[..start] + "[" + marked.Substring(start, length) + "]" + marked[(start + length)..];
        }

        return marked;
    }

    [Theory]
    [InlineData("v38", " V38 ", "[v38]")]
    [InlineData("v38", "38", "v38")]
    [InlineData("v38", "v3", "v38")]
    [InlineData("v38", "", "v38")]
    [InlineData("", "", "")]
    public void InWhole_MarksOnlyTheWholeText(string text, string query, string expected) =>
        Assert.Equal(expected, Marked(text, SearchHighlights.InWhole(text, query)));

    [Theory]
    [InlineData("Truck_A", "_A", "Truck[_A]")]
    [InlineData("Truck_A", " _a ", "Truck[_A]")]                       // any case, trimmed as the search is
    [InlineData("Tank_A_A", "_A", "Tank[_A_A]")]                       // touching matches join
    [InlineData("Banana", "ana", "B[anana]")]                          // overlapping matches join
    [InlineData("Rifle Mk.2", "mk.2", "Rifle [Mk.2]")]
    [InlineData("01:001:045:006", "045", "01:001:[045]:006")]
    [InlineData("Tank_T72", "007", "Tank_T72")]                        // as typed only: not the normalized "7"
    [InlineData("Type 1:2", "type 1:002", "Type 1:2")]
    [InlineData("Truck_A", "zz", "Truck_A")]
    [InlineData("Truck_A", "", "Truck_A")]
    [InlineData("Truck_A", "   ", "Truck_A")]
    [InlineData("", "a", "")]
    public void InText_MarksEveryPlaceTheSearchIsFound(string text, string query, string expected)
    {
        Assert.Equal(expected, Marked(text, SearchHighlights.InText(text, query)));
    }

    [Theory]
    [InlineData("Rifle Mk.2", "mk.2", "Rifle [Mk.2]")]                 // as typed: normalizing would make it "mk:2"
    [InlineData("Fighter, Type 1:2", "type 1:002", "Fighter, [Type 1:2]")] // as normalized, the other way SISO names are searched
    [InlineData("Air › F-16", "air › f", "[Air › F]-16")]
    [InlineData("Air › F-16", "zz", "Air › F-16")]
    public void InSisoName_MarksTheSearchAsTypedOrNormalized(string name, string query, string expected)
    {
        Assert.Equal(expected, Marked(name, SearchHighlights.InSisoName(name, query)));
    }

    [Theory]
    [InlineData(0, 3, "[Air]")]            // the parents' share of a match across the separator
    [InlineData(6, 4, "[F]-16")]           // the own name's share
    public void Within_GivesAPartItsShareOfEachMatch(int start, int length, string expected)
    {
        IReadOnlyList<(int Start, int Length)> ranges = SearchHighlights.InSisoName("Air › F-16", "air › f");

        IReadOnlyList<(int Start, int Length)> inside = SearchHighlights.Within(ranges, start, length);

        Assert.Equal(expected, Marked("Air › F-16".Substring(start, length), inside));
    }

    [Fact]
    public void Within_LeavesOutMatchesOutsideThePart()
    {
        Assert.Empty(SearchHighlights.Within([(0, 3)], 5, 4));
        Assert.Equal([(0, 2)], SearchHighlights.Within([(3, 4)], 5, 4));
    }

    [Theory]
    [InlineData("1:2:222:1:3:0:0", "1:2:222", "[1:2:222]:1:3:0:0")]
    [InlineData("1:2:222:1:3:0:0", "1:2:22", "[1:2:22]2:1:3:0:0")]      // a field typed in part
    [InlineData("1:2:222:1:3:0:0", "1:2:", "[1:2:]222:1:3:0:0")]        // ending with a separator: whole fields
    [InlineData("1:22:5:1:3:0:0", "1:2", "[1:2]2:5:1:3:0:0")]           // as the search: "1:2" also finds 1:22
    [InlineData("01:002:045:001:000:000:000", "1:2:4", "[01:002:04]5:001:000:000:000")] // leading zeros go with their field
    [InlineData("01:002:045:001:000:000:000", "1.2.45.1.0", "[01:002:045:001:000]:000:000")]
    [InlineData("1:2:222:1:3:0:0", "01.002.0222", "[1:2:222]:1:3:0:0")] // typed with zeros and dots
    [InlineData("1:2:222:1:3:0:0", "1:3", "1:2:222:1:3:0:0")]           // does not start with it
    [InlineData("1:2:222:1:3:0:0", "222", "1:2:222:1:3:0:0")]           // codes are searched from the start only
    [InlineData("1:2:222:1:3:0:0", "tank", "1:2:222:1:3:0:0")]
    [InlineData("1:2:222:1:3:0:0", "1:2:222:1:3:0:0:9", "1:2:222:1:3:0:0")] // longer than the code
    [InlineData("1:2:222:1:3:0:0", "", "1:2:222:1:3:0:0")]
    [InlineData("", "1", "")]
    public void InCode_MarksTheFieldsTheSearchMatchedFromTheStart(string code, string query, string expected)
    {
        Assert.Equal(expected, Marked(code, SearchHighlights.InCode(code, query)));
    }

    [Theory]
    [InlineData("1:2:222:1:3:0:0", "1:2:22")]
    [InlineData("1:22:5:1:3:0:0", "1:2")]
    [InlineData("1:2:222:1:3:0:0", "1:3")]
    [InlineData("01:002:045:001:000:000:000", "1:2:4")]
    public void InCode_HighlightsExactlyWhenTheCodeSearchMatches(string code, string query)
    {
        string normalizedCode = SisoSuggestionService.Normalize(code);
        bool matches = SisoSuggestionService.Matches(SisoSuggestionService.Normalize(query), normalizedCode, string.Empty);

        Assert.Equal(matches, SearchHighlights.InCode(code, query).Count > 0);
    }
}
