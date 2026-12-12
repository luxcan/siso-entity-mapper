namespace SisoEntityMapper.Core.Tests;

public class SisoEntityTypeTests
{
    [Theory]
    [InlineData("1:2:222:1:3:0:0")]
    [InlineData("1.2.222.1.3.0.0")]
    [InlineData(" 01:02:0222:1:3:0:0 ")]
    public void TryParse_AcceptsSeparatorsWhitespaceAndLeadingZeros(string text)
    {
        Assert.True(SisoEntityType.TryParse(text, out SisoEntityType value));
        Assert.Equal(new SisoEntityType(1, 2, 222, 1, 3, 0, 0), value);
        Assert.Equal("1:2:222:1:3:0:0", value.ToString());
    }

    [Fact]
    public void TryParse_CountryIsSixteenBit()
    {
        Assert.True(SisoEntityType.TryParse("1:2:65535:1:3:0:0", out SisoEntityType value));
        Assert.Equal(65535, value.Country);
        Assert.False(SisoEntityType.TryParse("1:2:65536:1:3:0:0", out _));
    }

    [Theory]
    [InlineData("256:2:222:1:3:0:0")]
    [InlineData("1:2:222:1:3:0:256")]
    [InlineData("1:2:222:1:3:0")]
    [InlineData("1:2:222:1:3:0:0:0")]
    [InlineData("a:b:c:d:e:f:g")]
    [InlineData("1:2:222:1:-3:0:0")]
    [InlineData("1:2:222:1: 3:0:0")]
    [InlineData("1:2:222:1::0:0")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void TryParse_RejectsInvalidText(string? text)
    {
        Assert.False(SisoEntityType.TryParse(text, out _));
    }

    [Fact]
    public void Parse_ExplainsWhichFieldIsOutOfRange()
    {
        FormatException error = Assert.Throws<FormatException>(() => SisoEntityType.Parse("1:2:70000:1:3:0:0"));
        Assert.Contains("Country", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, "255", null)]
    [InlineData(0, "256", "Kind must be 0–255.")]
    [InlineData(2, "65535", null)]
    [InlineData(2, "65536", "Country must be 0–65535.")]
    [InlineData(6, "007", null)]
    [InlineData(6, "-1", "Extra must be a number from 0 to 255.")]
    [InlineData(6, "", "Extra must be a number from 0 to 255.")]
    [InlineData(3, null, "Category must be a number from 0 to 255.")]
    public void FieldProblem_SaysWhyAFieldIsInvalid(int index, string? text, string? problem)
    {
        Assert.Equal(problem, SisoEntityType.FieldProblem(index, text));
    }

    [Theory]
    [InlineData("1:1:0:80:2", "1:1:0:80:2:0:0", ":0:0")]
    [InlineData("1", "1:0:0:0:0:0:0", ":0:0:0:0:0:0")]
    [InlineData("1:2:", "1:2:0:0:0:0:0", "0:0:0:0:0")]
    [InlineData(" 1.2.222 ", "1:2:222:0:0:0:0", ":0:0:0:0")]
    [InlineData("1:2:222:1:3:0:200", "1:2:222:1:3:0:200", "")]
    public void TryComplete_FillsMissingTrailingFieldsWithZero_AndCompletionOfShowsThem(string text, string code, string completion)
    {
        Assert.True(SisoEntityType.TryComplete(text, out SisoEntityType value, out string? problem));
        Assert.Equal((code, null), (value.ToString(), problem));
        Assert.Equal(completion, SisoEntityType.CompletionOf(text));
    }

    [Theory]
    [InlineData("1:300")]
    [InlineData("1:x:")]
    [InlineData("1::3")]
    [InlineData("1:2:3:4:5:6:7:8")]
    public void CompletionOf_ShowsNothing_ForTextThatCannotBecomeACode(string text)
    {
        Assert.Equal(string.Empty, SisoEntityType.CompletionOf(text));
    }

    [Theory]
    [InlineData("1::3", "Domain is empty. Type a number, or 0.")]
    [InlineData("1:300", "Domain must be 0–255.")]
    [InlineData("1:2:3:4:5:6:7:8", "A SISO entity type has at most 7 fields, separated by ':' or '.'.")]
    [InlineData("", "A SISO entity type has at most 7 fields, separated by ':' or '.'.")]
    public void TryComplete_SaysWhyTextCannotBeACode(string text, string reason)
    {
        Assert.False(SisoEntityType.TryComplete(text, out _, out string? problem));
        Assert.Equal(reason, problem);
    }

    [Fact]
    public void WithField_ReplacesOneField()
    {
        SisoEntityType code = SisoEntityType.Parse("1:2:222:1:3:0:0");

        Assert.Equal("1:2:225:1:3:0:0", code.WithField(2, 225).ToString());
        Assert.Equal("1:2:222:1:3:0:200", code.WithField(6, 200).ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => code.WithField(0, 256));
        Assert.Throws<ArgumentOutOfRangeException>(() => code.WithField(7, 0));
    }

    [Fact]
    public void CompareTo_OrdersNumericallyFieldByField()
    {
        SisoEntityType two = SisoEntityType.Parse("1:2:222:2:1:0:0");
        SisoEntityType twenty = SisoEntityType.Parse("1:2:222:20:1:0:0");
        SisoEntityType custom = SisoEntityType.Parse("1:2:222:2:1:0:200");

        Assert.True(two < twenty);
        Assert.True(two < custom);
        Assert.True(custom < twenty);
        Assert.Equal(0, two.CompareTo(SisoEntityType.Parse("1.2.222.2.1.0.0")));
    }
}
