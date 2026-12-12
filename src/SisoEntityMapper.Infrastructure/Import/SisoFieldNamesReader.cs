using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Import;

/// <summary>
/// Reads the names of Kind, Domain and Country values from a SISO-REF-010 file: the "Entity Kind" table (enum uid 7),
/// "Country" (uid 29), and every "… Domain" table whose applicability lists the Kinds it is for, e.g. Platform Domain
/// "1,3-5,7-9", Munition Domain "2".
/// </summary>
public static partial class SisoFieldNamesReader
{
    private const string KindTableUid = "7";
    private const string CountryTableUid = "29";

    /// <summary>Reads only those tables, without loading the rest of the file.</summary>
    /// <exception cref="SisoImportException">The file is not valid XML.</exception>
    public static SisoFieldNames Read(Stream xml, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(xml);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreWhitespace = true };
        var tables = new List<XElement>();
        try
        {
            using var reader = XmlReader.Create(xml, settings);
            while (!reader.EOF)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "enum"
                    && IsFieldNameTable(reader.GetAttribute("uid"), reader.GetAttribute("name"), reader.GetAttribute("applicability")))
                {
                    tables.Add((XElement)XNode.ReadFrom(reader));
                    continue;
                }

                reader.Read();
            }
        }
        catch (XmlException ex)
        {
            throw new SisoImportException($"{sourceName} Is Not Valid XML: {ex.Message}", ex);
        }

        return FromTables(tables);
    }

    /// <summary>The names in <paramref name="enums"/> (any enum elements; the others are ignored).</summary>
    public static SisoFieldNames FromTables(IEnumerable<XElement> enums)
    {
        ArgumentNullException.ThrowIfNull(enums);
        (Dictionary<int, string> Names, HashSet<int> Deprecated) kinds = ([], []);
        (Dictionary<int, string> Names, HashSet<int> Deprecated) countries = ([], []);
        var domains = new List<SisoDomainNames>();
        foreach (XElement table in enums)
        {
            string? uid = (string?)table.Attribute("uid");
            string? applicability = (string?)table.Attribute("applicability");
            if (!IsFieldNameTable(uid, (string?)table.Attribute("name"), applicability))
            {
                continue;
            }

            (Dictionary<int, string> Names, HashSet<int> Deprecated) rows = Rows(table);
            switch (uid)
            {
                case KindTableUid:
                    kinds = rows;
                    break;
                case CountryTableUid:
                    countries = rows;
                    break;
                default:
                    domains.Add(new SisoDomainNames(KindsIn(applicability!), rows.Names, rows.Deprecated));
                    break;
            }
        }

        return new SisoFieldNames(kinds.Names, domains, countries.Names, kinds.Deprecated, countries.Deprecated);
    }

    private static bool IsFieldNameTable(string? uid, string? name, string? applicability) =>
        uid is KindTableUid or CountryTableUid
        || (name?.EndsWith(" Domain", StringComparison.Ordinal) == true && applicability is not null && KindList().IsMatch(applicability));

    /// <summary>A table's values: their names, and those marked deprecated="true".</summary>
    private static (Dictionary<int, string> Names, HashSet<int> Deprecated) Rows(XElement table)
    {
        var names = new Dictionary<int, string>();
        var deprecated = new HashSet<int>();
        foreach (XElement row in table.Elements().Where(e => e.Name.LocalName == "enumrow"))
        {
            string description = ((string?)row.Attribute("description"))?.Trim() ?? string.Empty;
            if (int.TryParse((string?)row.Attribute("value"), NumberStyles.None, CultureInfo.InvariantCulture, out int value) && description.Length > 0)
            {
                names.TryAdd(value, description);
                if ((string?)row.Attribute("deprecated") is "true" or "1")
                {
                    deprecated.Add(value);
                }
            }
        }

        return (names, deprecated);
    }

    /// <summary>"1,3-5,7-9" → 1, 3, 4, 5, 7, 8, 9. Kinds are 0–255: a part beyond that, or a reversed range, adds nothing.</summary>
    private static HashSet<int> KindsIn(string applicability)
    {
        var kinds = new HashSet<int>();
        foreach (string part in applicability.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] range = part.Split('-', StringSplitOptions.TrimEntries);
            if (!byte.TryParse(range[0], NumberStyles.None, CultureInfo.InvariantCulture, out byte first)
                || !byte.TryParse(range[^1], NumberStyles.None, CultureInfo.InvariantCulture, out byte last))
            {
                continue;
            }

            for (int kind = first; kind <= last; kind++)
            {
                kinds.Add(kind);
            }
        }

        return kinds;
    }

    [GeneratedRegex(@"^\s*\d+(\s*-\s*\d+)?(\s*,\s*\d+(\s*-\s*\d+)?)*\s*$")]
    private static partial Regex KindList();
}
