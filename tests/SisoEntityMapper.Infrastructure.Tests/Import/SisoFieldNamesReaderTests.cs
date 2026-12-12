using System.Text;
using SisoEntityMapper.Core;
using SisoEntityMapper.Infrastructure.Import;

namespace SisoEntityMapper.Infrastructure.Tests.Import;

public class SisoFieldNamesReaderTests
{
    private const string Tables = """
        <ebv xmlns="http://www.sisostds.org/schemas/SISO-REF-010/2.7" title="T">
          <enum uid="7" name="Entity Kind" size="8">
            <enumrow value="1" description="Platform" />
            <enumrow value="2" description="Munition" />
          </enum>
          <enum uid="8" name="Platform Domain" applicability="1,3-5" size="8">
            <enumrow value="1" description="Land" />
          </enum>
          <enum uid="14" name="Munition Domain" applicability="2" size="8">
            <enumrow value="1" description="Anti-Air" />
          </enum>
          <enum uid="356" name="Aircraft Present Domain" size="8">
            <enumrow value="1" description="Airborne" />
          </enum>
          <enum uid="29" name="Country" size="16">
            <enumrow value="225" description="United States of America (USA)"><cr value="1" /></enumrow>
            <enumrow value="263" description="Baker Island (United States)" deprecated="true" />
            <enumrow value="x" description="Not a number" />
          </enum>
          <cet uid="30" name="Entity Types" />
        </ebv>
        """;

    [Fact]
    public void Read_TakesKindCountryAndTheDomainTablesForKinds_AndNothingElse()
    {
        SisoFieldNames names = Read(Tables);

        Assert.Equal(("Platform", "Munition"), (names.KindName(1), names.KindName(2)));
        Assert.Equal(("Land", "Land", "Anti-Air"), (names.DomainName(1, 1), names.DomainName(4, 1), names.DomainName(2, 1)));
        Assert.Null(names.DomainName(6, 1)); // "Aircraft Present Domain" lists no Kinds: not a Domain field table
        Assert.Equal(2, names.Domains.Count);
        Assert.Equal("United States of America (USA)", names.CountryName(225));
        Assert.Equal(2, names.Countries.Count);
        Assert.Equal([263], names.DeprecatedCountries);
    }

    [Fact]
    public void Import_ReturnsTheSameNames()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Tables));
        SisoImportResult result = SisoRef010XmlImporter.Import(stream, "t.xml");

        Assert.Equal("Anti-Air", result.FieldNames.DomainName(2, 1));
    }

    [Fact]
    public void BundledFile_NamesTheCommonValues()
    {
        using FileStream xml = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Data", "SISO-REF-010.xml"));
        SisoFieldNames names = SisoFieldNamesReader.Read(xml, "SISO-REF-010.xml");

        Assert.Equal(("Platform", "Land", "Air", "Anti-Air"), (names.KindName(1), names.DomainName(1, 1), names.DomainName(1, 2), names.DomainName(2, 1)));
        Assert.Equal("United States of America (USA)", names.CountryName(225));
        Assert.Equal(29, names.DeprecatedCountries.Count);
        Assert.True(names.IsDomainDeprecated(6, 5)); // Supply Domain: Class 5 - Ammunition
        Assert.False(names.IsDomainDeprecated(1, 1));
    }

    [Theory]
    [InlineData("1-99999999999")] // beyond a Kind: skipped, never an overflow
    [InlineData("0-2147483647")] // never an endless loop
    [InlineData("9-1")] // reversed: nothing
    public void ApplicabilityOutsideKinds_AddsNothingAndNeverFails(string applicability)
    {
        SisoFieldNames names = Read($"""<ebv><enum uid="8" name="Platform Domain" applicability="{applicability}"><enumrow value="1" description="Land" /></enum></ebv>""");

        Assert.Null(names.DomainName(9, 1));
        Assert.Null(names.DomainName(1, 1));
    }

    [Fact]
    public void NotXml_IsAnImportError()
    {
        Assert.Throws<SisoImportException>(() => Read("<ebv><enum"));
    }

    private static SisoFieldNames Read(string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        return SisoFieldNamesReader.Read(stream, "t.xml");
    }
}
