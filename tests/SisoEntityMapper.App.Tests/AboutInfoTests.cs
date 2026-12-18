using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Tests;

/// <summary>Help › About is the one place the app says which build it is, so the version must be the running one.</summary>
public class AboutInfoTests
{
    [Theory]
    [InlineData("0.2.1+8f3129b1c2d3e4f5", "Version 0.2.1 (8f3129b)")] // what the SDK stamps on a build from a git checkout
    [InlineData("1.2.3-beta+abcdef0123", "Version 1.2.3-beta (abcdef0)")]
    [InlineData("1.0.0+abc", "Version 1.0.0 (abc)")]                  // a short commit is not cut short of itself
    [InlineData("1.0.0+", "Version 1.0.0")]                           // no commit: no empty brackets
    [InlineData("1.0.0", "Version 1.0.0")]
    public void DescribeVersion_CarriesTheCommitWhenTheBuildRecordedOne(string informational, string expected) =>
        Assert.Equal(expected, AboutInfo.DescribeVersion(informational, new Version(9, 9, 9)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DescribeVersion_WithoutAnInformationalVersion_FallsBackToTheAssemblys(string? informational) =>
        Assert.Equal("Version 4.5.6", AboutInfo.DescribeVersion(informational, new Version(4, 5, 6, 7)));

    [Fact]
    public void DescribeVersion_WithNothingToGoOn_SaysSoRatherThanShowingNothing() =>
        Assert.Equal("Version ?", AboutInfo.DescribeVersion(null, null));

    [Theory]
    [InlineData("2026-12-18", "18 December 2026")]
    [InlineData("2026-01-01", "1 January 2026")]
    public void DescribeBuildDate_WritesTheStampedDayOut(string stamped, string expected) =>
        Assert.Equal(expected, AboutInfo.DescribeBuildDate(stamped));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("18 December 2026")]
    [InlineData("not a date")]
    public void DescribeBuildDate_WithoutADay_SaysNothingRatherThanGuessing(string? stamped) =>
        Assert.Null(AboutInfo.DescribeBuildDate(stamped));

    [Fact]
    public void Current_ReadsThisBuild_AndPointsAtTheLatestRelease()
    {
        AboutInfo about = AboutInfo.Current;

        Assert.Equal("SISO Entity Mapper", about.Name);
        Assert.StartsWith("Version ", about.Version, StringComparison.Ordinal);
        Assert.Equal("Maps your simulation entities to SISO entity types.", about.Description);
        Assert.Equal("https://github.com/luxcan/siso-entity-mapper/releases/latest", about.ReleasesUrl);
        Assert.Equal("https://github.com/luxcan/siso-entity-mapper/issues", about.IssuesUrl);
        Assert.Equal("github.com/luxcan/siso-entity-mapper", about.RepositoryLabel);
    }

    [Fact]
    public void Current_CarriesTheDayThisBuildWasMade()
    {
        AboutInfo about = AboutInfo.Current;

        Assert.NotNull(about.BuildDate);
        Assert.Equal($"{about.Version} · Built {about.BuildDate}", about.VersionAndBuild);
    }

    [Fact]
    public void VersionAndBuild_WithoutABuildDate_IsJustTheVersion() =>
        Assert.Equal("Version 1.0.0", new AboutInfo("X", "Version 1.0.0", null, "D", "https://github.com/a/b").VersionAndBuild);
}
