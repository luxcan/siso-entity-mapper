using System.Globalization;
using System.Text;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Tests.Storage;

/// <summary>A canonical text form of a workbook, so two workbooks can be compared with one assertion.</summary>
internal static class WorkbookDump
{
    public static string Of(Workbook workbook)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"siso version: {workbook.SisoVersion}; custom extra min: {workbook.CustomExtraMin}");
        foreach (SisoEntry e in workbook.SisoList.Entries)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"siso {e.Code} {e.Source} deprecated={e.IsDeprecated} added={e.AddedWith} deprecatedWith={e.DeprecatedWith} {e.Name}");
        }

        foreach (SimulationSystem s in workbook.Systems)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"system {s.Id} {s.Name}: {string.Join(", ", s.Columns)}");
            foreach (CustomColumnDefinition c in s.CustomColumns)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  column {c.Id} {c.Name} [{c.Unit}] {c.Type}");
            }

            foreach (NativeEntity e in s.Entities)
            {
                string values = string.Join(", ", e.CustomValues.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"));
                text.AppendLine(CultureInfo.InvariantCulture, $"  entity {e.Id} {e.Name} type={e.EntityType} siso={e.SisoText} values=({values})");
            }
        }

        return text.ToString();
    }
}
