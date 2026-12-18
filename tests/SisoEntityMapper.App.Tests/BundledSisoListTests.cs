using SisoEntityMapper.App.Services;
using SisoEntityMapper.Infrastructure.Import;

namespace SisoEntityMapper.App.Tests;

/// <summary>The release is one exe with the SISO list inside it; tests read the list from a file.</summary>
public sealed class BundledSisoListTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SisoEntityMapperAppTests", Guid.NewGuid().ToString("N"));

    public BundledSisoListTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Embedded_IsTheWholeSisoList()
    {
        BundledSisoList bundled = BundledSisoList.Embedded();

        Assert.True(bundled.Exists);
        using Stream xml = bundled.Open();
        SisoImportResult import = SisoRef010XmlImporter.Import(xml, bundled.FileName);
        Assert.Equal("SISO-REF-010-v37 (2026-05-25)", import.Version);
        Assert.Equal(27_301, import.Entries.Count);
    }

    [Fact]
    public void Embedded_SaysWhereItIsReadFrom()
    {
        Assert.Equal("The Copy Inside SisoEntityMapper.exe", BundledSisoList.Embedded().Where);
    }

    [Fact]
    public void FromFile_ReadsThatFile()
    {
        string path = Path.Combine(_folder, "SISO-REF-010.xml");
        File.WriteAllText(path, "<ebv />");

        BundledSisoList bundled = BundledSisoList.FromFile(path);

        Assert.Equal((path, "SISO-REF-010.xml"), (bundled.Where, bundled.FileName));
        using var reader = new StreamReader(bundled.Open());
        Assert.Equal("<ebv />", reader.ReadToEnd());
    }

    [Fact]
    public void FromFile_Missing_SaysSoWhenOpened()
    {
        BundledSisoList bundled = BundledSisoList.FromFile(Path.Combine(_folder, "missing.xml"));

        Assert.False(bundled.Exists);
        Assert.ThrowsAny<IOException>(() => bundled.Open().Dispose());
    }
}
