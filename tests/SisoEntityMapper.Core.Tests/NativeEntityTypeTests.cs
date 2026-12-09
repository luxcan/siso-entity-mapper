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

    [Fact]
    public void Default_EqualsEmpty()
    {
        Assert.Equal(string.Empty, default(NativeEntityType).Value);
        Assert.True(default(NativeEntityType) == NativeEntityType.Empty);
    }
}
