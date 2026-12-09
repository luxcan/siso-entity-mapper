using SisoEntityMapper.Core.Mapping;

namespace SisoEntityMapper.Core;

/// <summary>
/// What replacing the imported SISO entries would change, shown before the user applies a re-import.
/// Codes are compared; a code in both lists counts as unchanged even when SISO renamed it.
/// </summary>
/// <param name="Version">The version of the incoming release.</param>
/// <param name="Added">Codes in the release that the list does not import yet.</param>
/// <param name="Removed">Imported codes that the release no longer has.</param>
/// <param name="Unchanged">Codes in both.</param>
/// <param name="RemovedButUsed">Removed codes that systems still map, sorted; they will show Not In SISO Entity List.</param>
/// <param name="NowConflicting">Custom codes that the release now contains; they will show Conflicts With SISO.</param>
public sealed record SisoReimportSummary(
    string Version,
    int Added,
    int Removed,
    int Unchanged,
    IReadOnlyList<SisoEntityType> RemovedButUsed,
    IReadOnlyList<SisoEntityType> NowConflicting)
{
    public static SisoReimportSummary Compare(Workbook workbook, IEnumerable<SisoEntry> incoming, string version)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(incoming);
        SisoEntityList list = workbook.SisoList;
        var incomingCodes = incoming.Select(e => e.Code).ToHashSet();
        List<SisoEntityType> current = list.Entries.Where(e => !e.IsCustom).Select(e => e.Code).ToList();
        int unchanged = current.Count(incomingCodes.Contains);
        List<SisoEntityType> removed = current.Where(c => !incomingCodes.Contains(c)).ToList();
        UsageIndex usage = UsageIndex.Build(workbook);

        return new SisoReimportSummary(
            version,
            incomingCodes.Count - unchanged,
            removed.Count,
            unchanged,
            removed.Where(usage.IsUsed).Order().ToList(),
            list.Entries.Where(e => e.IsCustom && incomingCodes.Contains(e.Code)).Select(e => e.Code).ToList());
    }
}
