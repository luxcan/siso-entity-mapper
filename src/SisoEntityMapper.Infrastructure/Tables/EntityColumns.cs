namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>Header names shared by a system sheet's import and export.</summary>
public static class EntityColumns
{
    public const string EntityName = "Entity Name";
    public const string EntityType = "Entity Type";
    public const string Kind = "Kind";
    public const string Domain = "Domain";
    public const string Category = "Category";
    public const string SisoEntityType = "SISO Entity Type";
    public const string SisoName = "SISO Name";
    public const string SisoStatus = "SISO Status";
    public const string Check = "Check";

    /// <summary>Written by files from before fallback targets were removed; read and ignored.</summary>
    public const string FallbackTarget = "Fallback Target";

    /// <summary>Columns the import accepts and skips: the calculated ones, and Fallback Target from older files.</summary>
    internal static IReadOnlyList<string> Ignored { get; } = [Kind, Domain, Category, SisoName, SisoStatus, Check, FallbackTarget];
}
