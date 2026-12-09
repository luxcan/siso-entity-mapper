using System.Text;

namespace SisoEntityMapper.Infrastructure.Csv;

/// <summary>Header names and file encoding shared by the entity CSV import and export.</summary>
public static class EntityCsvColumns
{
    public const string EntityName = "Entity Name";
    public const string EntityType = "Entity Type";
    public const string SisoEntityType = "SISO Entity Type";
    public const string SisoName = "SISO Name";
    public const string Check = "Check";
    public const string FallbackTarget = "Fallback Target";

    /// <summary>UTF-8 with a byte order mark, so Excel reads non-ASCII names correctly.</summary>
    public static Encoding FileEncoding { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    /// <summary>Calculated columns: written by the export, accepted and ignored by the import.</summary>
    internal static IReadOnlyList<string> Calculated { get; } = [SisoName, Check];
}
