using SisoEntityMapper.App.Services;

namespace SisoEntityMapper.App.Tests;

/// <summary>The release is one exe, so the licence texts it must carry are inside it and readable from About.</summary>
public class ThirdPartyNoticesTests
{
    [Fact]
    public void Read_HasTheNoticesAndEveryLicenceText()
    {
        string notices = ThirdPartyNotices.Read();

        Assert.StartsWith("# Third-Party Notices", notices, StringComparison.Ordinal);
        Assert.Contains("SISO-REF-010", notices, StringComparison.Ordinal);
        foreach (string licence in Directory.EnumerateFiles(LicencesFolder(), "*", SearchOption.AllDirectories))
        {
            string name = "Licenses/" + Path.GetRelativePath(LicencesFolder(), licence).Replace('\\', '/');
            Assert.Contains($"==== {name} ====", notices, StringComparison.Ordinal);
        }
    }

    private static string LicencesFolder([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src", "SisoEntityMapper.App", "Licenses"));
}
