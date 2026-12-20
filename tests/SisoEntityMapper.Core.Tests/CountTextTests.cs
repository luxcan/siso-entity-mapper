using System.Globalization;

namespace SisoEntityMapper.Core.Tests;

public sealed class CountTextTests
{
    [Theory]
    [InlineData(0, "0 entities")]
    [InlineData(1, "1 entity")]
    [InlineData(2, "2 entities")]
    [InlineData(1234, "1,234 entities")]
    public void Plural_PutsTheCountBeforeTheWordThatFitsIt(int count, string expected)
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-GB");
        try
        {
            Assert.Equal(expected, CountText.Plural(count, "entity", "entities"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData(1, "one")]
    [InlineData(0, "many")]
    [InlineData(-1, "many")]
    [InlineData(5, "many")]
    public void Choose_TakesTheSingularOnlyForExactlyOne(int count, string expected)
    {
        Assert.Equal(expected, CountText.Choose(count, "one", "many"));
    }

    [Fact]
    public void Choose_RefusesAMissingForm()
    {
        Assert.Throws<ArgumentNullException>(() => CountText.Choose(1, null!, "many"));
        Assert.Throws<ArgumentNullException>(() => CountText.Choose(1, "one", null!));
    }
}
