namespace SisoEntityMapper.Core.Tests;

public class SisoPatternTests
{
    [Fact]
    public void TryParse_ShortFormEqualsLongForm()
    {
        Assert.True(SisoPattern.TryParse("1:2:*", out SisoPattern? shortForm));
        Assert.True(SisoPattern.TryParse("1:2:*:*:*:*:*", out SisoPattern? longForm));

        Assert.Equal(longForm, shortForm);
        Assert.Equal("1:2:*:*:*:*:*", shortForm!.ToString());
        Assert.Equal("1:2:*", longForm!.ToShortString());
        Assert.Equal(2, shortForm.Specificity);
    }

    [Theory]
    [InlineData("1:*:3")]
    [InlineData("1:*:*:*:*:*:3")]
    [InlineData("1:2:222")]
    [InlineData("1:2:222:1:3:0:0:*")]
    [InlineData("1:2:70000:*")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_RejectsInvalidPatterns(string? text)
    {
        Assert.False(SisoPattern.TryParse(text, out _));
    }

    [Fact]
    public void TryParse_AcceptsFullyFixedAndFullyWildcard()
    {
        Assert.True(SisoPattern.TryParse("1:2:222:1:3:0:0", out SisoPattern? exact));
        Assert.Equal(7, exact!.Specificity);
        Assert.True(SisoPattern.TryParse("*", out SisoPattern? any));
        Assert.Equal(0, any!.Specificity);
    }

    [Theory]
    [InlineData("1:2:222:1:*", "1:2:222:1:3:0:0", true)]
    [InlineData("1:2:222:1:*", "1:2:222:1:3:0:200", true)]
    [InlineData("1:2:222:1:*", "1:2:222:20:1:0:0", false)]
    [InlineData("1:1:*", "1:2:222:1:3:0:0", false)]
    [InlineData("1:*", "1:3:222:6:1:0:0", true)]
    [InlineData("1:2:222:1:3:0:0", "1:2:222:1:3:0:0", true)]
    public void Matches_ComparesFixedFieldsOnly(string pattern, string code, bool expected)
    {
        Assert.True(SisoPattern.TryParse(pattern, out SisoPattern? parsed));
        Assert.Equal(expected, parsed!.Matches(SisoEntityType.Parse(code)));
    }
}
