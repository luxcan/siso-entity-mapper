using SisoEntityMapper.App.Views;

namespace SisoEntityMapper.App.Tests;

public sealed class TabDragTests
{
    // Tabs at 0-100, 100-150 and 150-350.
    private static readonly double[] s_widths = [100, 50, 200];

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(0, 25, 0)]
    [InlineData(0, 26, 1)]
    [InlineData(0, 150, 1)]
    [InlineData(0, 151, 2)]
    [InlineData(1, 100, 1)]
    [InlineData(1, 49, 0)]
    [InlineData(1, 201, 2)]
    [InlineData(2, 150, 2)]
    [InlineData(2, 124, 1)]
    [InlineData(2, 49, 0)]
    public void TargetIndex_GoesBeyondATab_OnceTheLeadingEdgePassesItsMiddle(int from, double left, int expected)
    {
        Assert.Equal(expected, TabDrag.TargetIndex(s_widths, from, left));
    }
}
