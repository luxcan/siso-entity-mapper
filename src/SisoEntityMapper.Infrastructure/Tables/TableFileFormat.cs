namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>The file formats a sheet can be imported from and exported to.</summary>
public enum TableFileFormat
{
    /// <summary>Comma-separated values (.csv), UTF-8 with a byte order mark so Excel reads non-ASCII names.</summary>
    Csv,

    /// <summary>An Excel workbook (.xlsx): one worksheet, the header row frozen, numbers stored as numbers.</summary>
    Xlsx,
}
