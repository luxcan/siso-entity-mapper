using System.Globalization;
using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>A system's column order as stored: "EntityName,EntityType,SisoEntityType,…,Check,Custom:12".</summary>
internal static class ColumnOrderText
{
    public static string Write(IEnumerable<SystemColumn> columns) =>
        string.Join(',', columns.Select(c => c.CustomColumnId is long id ? string.Create(CultureInfo.InvariantCulture, $"{c.Kind}:{id}") : c.Kind.ToString()));

    /// <summary>The columns it names. Only an order: a part that can't be read is dropped, not the workbook.</summary>
    public static IEnumerable<SystemColumn> Read(string text)
    {
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pieces = part.Split(':');
            if (!Enum.TryParse(pieces[0], out SystemColumnKind kind))
            {
                continue;
            }

            if (pieces.Length == 1)
            {
                yield return new SystemColumn(kind);
            }
            else if (long.TryParse(pieces[1], NumberStyles.None, CultureInfo.InvariantCulture, out long id))
            {
                yield return new SystemColumn(kind, id);
            }
        }
    }
}
