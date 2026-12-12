using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Import;

/// <summary>
/// Reads the entity types of a SISO-REF-010 XML file (the "Entity Types" table, cet uid 30).
/// Structure: entity(kind, domain, country) → category → subcategory → specific → extra, each with value and description.
/// Every category, subcategory, specific and extra is a complete entity type; lower fields are 0.
/// </summary>
public static class SisoRef010XmlImporter
{
    public const string NameSeparator = SisoEntry.NameSeparator;

    private const string EntityTypesTableUid = "30";
    private static readonly string[] s_levels = ["category", "subcategory", "specific", "extra"];

    /// <param name="xml">The file content.</param>
    /// <param name="sourceName">The file name, used in messages and as the version when the file has none.</param>
    /// <exception cref="SisoImportException">The file is not a readable SISO-REF-010 file. Nothing is imported.</exception>
    public static SisoImportResult Import(Stream xml, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(xml);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        XDocument document = Load(xml, sourceName);
        XElement root = document.Root!;
        if (root.Name.LocalName != "ebv")
        {
            throw new SisoImportException($"{sourceName} Is Not A SISO-REF-010 File: The Root Element Is <{root.Name.LocalName}>, Not <ebv>.");
        }

        XElement table = root.Elements()
            .FirstOrDefault(e => e.Name.LocalName == "cet" && (string?)e.Attribute("uid") == EntityTypesTableUid)
            ?? throw new SisoImportException($"{sourceName} Has No Entity Types Table (cet uid {EntityTypesTableUid}).");

        var warnings = new List<string>();
        string version = ReadVersion(root, sourceName, warnings);
        var collector = new EntryCollector(warnings);
        foreach (XElement entity in table.Elements().Where(e => e.Name.LocalName == "entity"))
        {
            ReadEntity(entity, collector);
        }

        SisoFieldNames fieldNames = SisoFieldNamesReader.FromTables(root.Elements().Where(e => e.Name.LocalName == "enum"));
        return new SisoImportResult(version, collector.Entries, warnings, fieldNames);
    }

    private static XDocument Load(Stream xml, string sourceName)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(xml, settings);
            return XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            throw new SisoImportException($"{sourceName} Is Not Valid XML: {ex.Message}", ex);
        }
    }

    private static string ReadVersion(XElement root, string sourceName, List<string> warnings)
    {
        string title = ((string?)root.Attribute("title"))?.Trim() ?? string.Empty;
        string date = ((string?)root.Attribute("date"))?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            warnings.Add($"The File Has No Version Title; Using The File Name \"{sourceName}\" Instead.");
            return sourceName;
        }

        return date.Length == 0 ? title : $"{title} ({date})";
    }

    private static void ReadEntity(XElement entity, EntryCollector collector)
    {
        string uid = (string?)entity.Attribute("uid") ?? "?";
        if (!TryReadByte(entity, "kind", out byte kind)
            || !TryReadByte(entity, "domain", out byte domain)
            || !TryReadUShort(entity, "country", out ushort country))
        {
            collector.Warn($"Skipped Entity uid {uid}: Kind, Domain Or Country Is Missing Or Out Of Range.");
            return;
        }

        var entityBase = new SisoEntityType(kind, domain, country, 0, 0, 0, 0);
        foreach (XElement category in Children(entity, s_levels[0]))
        {
            ReadLevel(category, 0, entityBase, parentCode: null, [], parentDeprecated: false, collector);
        }
    }

    // baseCode: the code of the level above (for categories: kind, domain and country with zeros).
    // parentCode: the code of the parent entry, or null for categories (the entity level has no entry).
    private static void ReadLevel(
        XElement node,
        int level,
        SisoEntityType baseCode,
        SisoEntityType? parentCode,
        IReadOnlyList<string> parentPath,
        bool parentDeprecated,
        EntryCollector collector)
    {
        string uid = (string?)node.Attribute("uid") ?? "?";
        if (!TryReadByte(node, "value", out byte value))
        {
            collector.Warn($"Skipped {Title(s_levels[level])} uid {uid}: Value Is Missing Or Out Of Range.");
            return;
        }

        SisoEntityType code = WithLevel(baseCode, level, value);
        string description = ((string?)node.Attribute("description"))?.Trim() ?? string.Empty;
        List<string> path = [.. parentPath, description.Length == 0 ? $"Value {value}" : description];
        bool deprecated = parentDeprecated || IsTrue(node, "deprecated");

        // A child with value 0 has its parent's code: the parent's entry already stands for it.
        if (code != parentCode)
        {
            collector.Add(new SisoEntry(code, string.Join(NameSeparator, path), SisoSource.Imported) { IsDeprecated = deprecated }, uid);
        }

        if (level + 1 >= s_levels.Length)
        {
            return;
        }

        foreach (XElement unsupported in Children(node, s_levels[level + 1] + "_xref"))
        {
            collector.Warn($"Skipped {Title(s_levels[level + 1])} Cross-Reference uid {(string?)unsupported.Attribute("uid") ?? "?"} (\"{(string?)unsupported.Attribute("description")}\"): Its Values Come From Another Table.");
        }

        foreach (XElement child in Children(node, s_levels[level + 1]))
        {
            ReadLevel(child, level + 1, code, code, path, deprecated, collector);
        }
    }

    private static SisoEntityType WithLevel(SisoEntityType code, int level, byte value) => level switch
    {
        0 => code with { Category = value },
        1 => code with { Subcategory = value },
        2 => code with { Specific = value },
        _ => code with { Extra = value },
    };

    private static IEnumerable<XElement> Children(XElement node, string localName) =>
        node.Elements().Where(e => e.Name.LocalName == localName);

    private static bool TryReadByte(XElement node, string attribute, out byte value) =>
        byte.TryParse((string?)node.Attribute(attribute), NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static bool TryReadUShort(XElement node, string attribute, out ushort value) =>
        ushort.TryParse((string?)node.Attribute(attribute), NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static bool IsTrue(XElement node, string attribute) =>
        (string?)node.Attribute(attribute) is "true" or "1";

    private static string Title(string level) => char.ToUpperInvariant(level[0]) + level[1..];

    /// <summary>Keeps the first entry for each code and warns about later duplicates.</summary>
    private sealed class EntryCollector(List<string> warnings)
    {
        private readonly Dictionary<SisoEntityType, SisoEntry> _byCode = [];
        private readonly List<SisoEntry> _entries = [];

        public IReadOnlyList<SisoEntry> Entries => _entries;

        public void Add(SisoEntry entry, string uid)
        {
            if (_byCode.TryGetValue(entry.Code, out SisoEntry? first))
            {
                Warn($"Duplicate {entry.Code} (uid {uid}, \"{entry.Name}\"): Kept The First One, \"{first.Name}\".");
                return;
            }

            _byCode.Add(entry.Code, entry);
            _entries.Add(entry);
        }

        public void Warn(string message) => warnings.Add(message);
    }
}
