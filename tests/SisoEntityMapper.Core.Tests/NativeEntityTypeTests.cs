namespace SisoEntityMapper.Core.Tests;

public class NativeEntityTypeTests
{
    [Theory]
    [InlineData("20:110:007:003:000:000:000")]
    [InlineData("1:2:3:4:5:6:7")]
    public void TryParse_AcceptsSevenNumericPartsAsEntered(string text)
    {
        Assert.True(NativeEntityType.TryParse(text, out NativeEntityType value));
        Assert.Equal(text, value.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void TryParse_TreatsBlankAsEmpty(string? text)
    {
        Assert.True(NativeEntityType.TryParse(text, out NativeEntityType value));
        Assert.True(value.IsEmpty);
        Assert.Equal(NativeEntityType.Empty, value);
    }

    [Theory]
    [InlineData("20:110:007:003:000:000")]
    [InlineData("20:110:007:003:000:000:000:1")]
    [InlineData("20:110:00A:003:000:000:000")]
    [InlineData("20.110.007.003.000.000.000")]
    public void TryParse_RejectsInvalidText(string text)
    {
        Assert.False(NativeEntityType.TryParse(text, out _));
    }

    [Theory]
    [InlineData("1:", "An entity type needs 7 numbers separated by ':', e.g. 20:110:007:003:000:000:000, but this has 2 parts.")]
    [InlineData("20.110.007.003.000.000.000", "An entity type needs 7 numbers separated by ':', e.g. 20:110:007:003:000:000:000, but this has 1 part.")]
    [InlineData("20:110:00A:003:000:000:000", "Each of an entity type's 7 parts must be a whole number, e.g. 20:110:007:003:000:000:000.")]
    [InlineData("20:110:007:003:000:000:000", null)]
    [InlineData("  ", null)]
    public void Problem_SaysHowTheTextIsWrong_WithAnExample(string text, string? problem)
    {
        Assert.Equal(problem, NativeEntityType.Problem(text));
    }

    [Fact]
    public void Default_EqualsEmpty()
    {
        Assert.Equal(string.Empty, default(NativeEntityType).Value);
        Assert.True(default(NativeEntityType) == NativeEntityType.Empty);
    }

    [Theory]
    [InlineData("20:110", "20:110:0:0:0:0:0", ":0:0:0:0:0")]
    [InlineData("1:0:", "1:0:0:0:0:0:0", "0:0:0:0:0")]
    [InlineData(" 20:110:007:003:000:000:001 ", "20:110:007:003:000:000:001", "")]
    [InlineData("300", "300:0:0:0:0:0:0", ":0:0:0:0:0:0")] // widths and values are the system's own
    [InlineData("", "", "")]
    public void TryComplete_FillsMissingTrailingPartsWithZero_AndCompletionOfShowsThem(string text, string value, string completion)
    {
        Assert.True(NativeEntityType.TryComplete(text, out NativeEntityType type, out string? problem));
        Assert.Equal((value, null), (type.Value, problem));
        Assert.Equal(completion, NativeEntityType.CompletionOf(text));
    }

    [Theory]
    [InlineData("1::3", "Part 2 is empty. Type a number, or 0.")]
    [InlineData("1:x", "Part 2 must be a number, e.g. 20:110:007:003:000:000:000.")]
    [InlineData("1:2:3:4:5:6:7:8", "An entity type has at most 7 parts, separated by ':', e.g. 20:110:007:003:000:000:000.")]
    public void TryComplete_SaysWhyTextCannotBeOne_AndShowsNoCompletion(string text, string reason)
    {
        Assert.False(NativeEntityType.TryComplete(text, out _, out string? problem));
        Assert.Equal(reason, problem);
        Assert.Equal(string.Empty, NativeEntityType.CompletionOf(text));
    }
}
