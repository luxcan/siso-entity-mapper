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
            text.AppendLine(CultureInfo.InvariantCulture, $"siso {e.Code} {e.Source} deprecated={e.IsDeprecated} {e.Name}");
        }

        foreach (CustomColumnDefinition c in workbook.CustomColumns)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"column {c.Id} {c.Name} [{c.Unit}] {c.Type}");
        }

        foreach (SimulationSystem s in workbook.Systems)
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"system {s.Id} {s.Name}");
            foreach (NativeEntity e in s.Entities)
            {
                string values = string.Join(", ", e.CustomValues.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"));
                text.AppendLine(CultureInfo.InvariantCulture, $"  entity {e.Id} {e.Name} type={e.EntityType} siso={e.SisoText} fallback={e.IsFallbackTarget} values=({values})");
            }
        }

        foreach (FallbackRule r in workbook.FallbackRules)
        {
            string targets = string.Join(", ", r.EntityBySystem.OrderBy(p => p.Key).Select(p => $"{p.Key}->{p.Value}"));
            text.AppendLine(CultureInfo.InvariantCulture, $"rule {r.Id} {r.Pattern} \"{r.Description}\" ({targets})");
        }

        foreach (MappingOverride o in workbook.Overrides.OrderBy(o => o.Code).ThenBy(o => o.SystemId))
        {
            text.AppendLine(CultureInfo.InvariantCulture, $"override {o.Code} system {o.SystemId} -> {o.EntityId}");
        }

        return text.ToString();
    }
}
