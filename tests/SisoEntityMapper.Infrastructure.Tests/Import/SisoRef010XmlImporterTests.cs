using System.Diagnostics;
using System.Text;
using SisoEntityMapper.Core;
using SisoEntityMapper.Infrastructure.Import;

namespace SisoEntityMapper.Infrastructure.Tests.Import;

public class SisoRef010XmlImporterTests
{
    private const string ExcerptFile = "siso-ref-010-excerpt.xml";

    private static readonly string s_excerptPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", ExcerptFile);
    private static readonly string s_bundledPath = Path.Combine(AppContext.BaseDirectory, "Data", "SISO-REF-010.xml");

    [Fact]
    public void Excerpt_YieldsEveryLevelAsAnEntry()
    {
        SisoImportResult result = ImportFile(s_excerptPath);

        Assert.Equal(32, result.Entries.Count);
        Assert.All(result.Entries, e => Assert.Equal(SisoSource.Imported, e.Source));
    }

    [Fact]
    public void Excerpt_ReadsVersionFromTitleAndDate()
    {
        SisoImportResult result = ImportFile(s_excerptPath);

        Assert.Equal("SISO-REF-010-v37 (2026-05-25)", result.Version);
    }

    [Theory]
    [InlineData("1:1:1:93:0:0:0", "Utility/Emergency Car")]
    [InlineData("1:1:1:93:2:0:0", "Utility/Emergency Car › Police Car")]
    [InlineData("1:3:2:81:3:1:0", "Dry Cargo Ship (Group 2 Merchant) › Container Ship › Florida")]
    [InlineData("8:2:222:1:1:7:1", "Chaff › Bundle › 50mm chaff cartridge › PPR-50 Chaff cartridge")]
    [InlineData("4:1:0:0:0:0:0", "Other")]
    public void Excerpt_NamesAreTheDescriptionPath(string code, string expectedName)
    {
        SisoImportResult result = ImportFile(s_excerptPath);

        Assert.Equal(expectedName, EntryFor(result, code).Name);
    }

    [Fact]
    public void ChildWithValueZero_KeepsTheParentEntryAndStillReadsItsChildren()
    {
        SisoImportResult result = ImportFile(s_excerptPath);

        // "Flare, Other" (subcategory 0) shares 8:2:222:2:0:0:0 with the category "Flare".
        Assert.Equal("Flare", EntryFor(result, "8:2:222:2:0:0:0").Name);
        Assert.Equal("Flare › Flare, Other › TACCSF notional hostile flare", EntryFor(result, "8:2:222:2:0:1:0").Name);
        Assert.Equal("Chaff › Bundle › Bundle, Other › TACCSF notional hostile chaff", EntryFor(result, "8:2:222:1:1:0:1").Name);
    }

    [Fact]
    public void Deprecated_IsReadAndInheritedByChildren()
    {
        SisoImportResult result = ImportFile(s_excerptPath);

        Assert.True(EntryFor(result, "1:3:2:61:1:0:0").IsDeprecated);
        Assert.True(EntryFor(result, "1:3:2:61:1:1:0").IsDeprecated);
        Assert.False(EntryFor(result, "1:3:2:61:0:0:0").IsDeprecated);
        Assert.False(EntryFor(result, "1:3:2:81:3:1:0").IsDeprecated);
    }

    [Fact]
    public void Duplicates_KeepTheFirstAndWarn()
    {
        SisoImportResult result = ImportFile(s_excerptPath);

        Assert.Equal("Utility/Emergency Car › Police Car", EntryFor(result, "1:1:1:93:2:0:0").Name);
        Assert.Equal(2, result.Warnings.Count(w => w.StartsWith("Duplicate 1:1:1:93:", StringComparison.Ordinal)));
    }

    [Fact]
    public void CrossReferencedSubcategory_IsSkippedWithAWarning()
    {
        SisoImportResult result = ImportFile(s_excerptPath);

        Assert.Contains(result.Warnings, w => w.Contains("uid 23897", StringComparison.Ordinal) && w.Contains("another table", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Entries, e => e.Name.Contains("Powder Spill, Residue", StringComparison.Ordinal));
        Assert.Equal(3, result.Warnings.Count);
    }

    [Fact]
    public void MissingTitle_UsesFileNameAndWarns()
    {
        string xml = Wrap("""<ebv><cet uid="30"><entity kind="1" domain="2" country="222"><category value="1" description="Fighter" /></entity></cet></ebv>""");

        SisoImportResult result = ImportText(xml, "custom-list.xml");

        Assert.Equal("custom-list.xml", result.Version);
        Assert.Single(result.Warnings);
        Assert.Equal("1:2:222:1:0:0:0", Assert.Single(result.Entries).Code.ToString());
    }

    [Fact]
    public void OutOfRangeValues_AreSkippedWithWarnings()
    {
        string xml = Wrap("""
            <ebv title="t"><cet uid="30">
              <entity kind="1" domain="2" country="70000" uid="e1"><category value="1" description="Too Big Country" /></entity>
              <entity kind="1" domain="2" country="222" uid="e2">
                <category value="300" description="Too Big Category" uid="c1"><subcategory value="1" description="Lost" /></category>
                <category value="2" description="Kept" />
              </entity>
            </cet></ebv>
            """);

        SisoImportResult result = ImportText(xml, "t.xml");

        Assert.Equal("1:2:222:2:0:0:0", Assert.Single(result.Entries).Code.ToString());
        Assert.Contains(result.Warnings, w => w.Contains("entity uid e1", StringComparison.Ordinal));
        Assert.Contains(result.Warnings, w => w.Contains("Category uid c1", StringComparison.Ordinal));
    }

    [Fact]
    public void OtherEntityTables_AreIgnored()
    {
        string xml = Wrap("""
            <ebv title="t">
              <cet uid="207" name="Aggregate State-Aggregate Types"><entity kind="1" domain="1" country="1"><category value="1" description="Aggregate" /></entity></cet>
              <cet uid="30" name="Entity Types"><entity kind="1" domain="1" country="1"><category value="2" description="Platform" /></entity></cet>
            </ebv>
            """);

        SisoImportResult result = ImportText(xml, "t.xml");

        Assert.Equal("Platform", Assert.Single(result.Entries).Name);
    }

    [Fact]
    public void TruncatedFile_ThrowsAndNamesTheFile()
    {
        string text = File.ReadAllText(s_excerptPath);
        string truncated = text[..(text.Length / 2)];

        SisoImportException ex = Assert.Throws<SisoImportException>(() => ImportText(truncated, ExcerptFile));

        Assert.StartsWith(ExcerptFile + " isn't valid XML", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void WrongRootElement_Throws()
    {
        SisoImportException ex = Assert.Throws<SisoImportException>(() => ImportText(Wrap("<objectModel />"), "rpr.xml"));

        Assert.Contains("isn't a SISO-REF-010 file", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NoEntityTypesTable_Throws()
    {
        SisoImportException ex = Assert.Throws<SisoImportException>(() => ImportText(Wrap("""<ebv title="t"><enum uid="7" /></ebv>"""), "t.xml"));

        Assert.Contains("has no entity types", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DtdIsRefused()
    {
        string xml = """<?xml version="1.0"?><!DOCTYPE ebv [<!ENTITY x "y">]><ebv title="t"><cet uid="30" /></ebv>""";

        Assert.Throws<SisoImportException>(() => ImportText(xml, "t.xml"));
    }

    [Fact]
    public void BundledFile_ImportsInSecondsWithKnownCodes()
    {
        var watch = Stopwatch.StartNew();
        SisoImportResult result = ImportFile(s_bundledPath);
        watch.Stop();

        Assert.StartsWith("SISO-REF-010-v", result.Version, StringComparison.Ordinal);
        Assert.InRange(result.Entries.Count, 25_000, 40_000);
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 5);
        Assert.Equal(result.Entries.Count, result.Entries.Select(e => e.Code).Distinct().Count());
        Assert.Equal("Utility/Emergency Car › Police Car", EntryFor(result, "1:1:1:93:2:0:0").Name);
    }

    private static SisoImportResult ImportFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return SisoRef010XmlImporter.Import(stream, Path.GetFileName(path));
    }

    private static SisoImportResult ImportText(string xml, string sourceName)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return SisoRef010XmlImporter.Import(stream, sourceName);
    }

    private static SisoEntry EntryFor(SisoImportResult result, string code)
    {
        SisoEntityType parsed = SisoEntityType.Parse(code);
        return Assert.Single(result.Entries, e => e.Code == parsed);
    }

    private static string Wrap(string body) => """<?xml version="1.0" encoding="utf-8"?>""" + body;
}
