namespace SisoEntityMapper.Core.Checks;

/// <summary>
/// The Check column of a system sheet. First match wins: not mapped (no SISO type), not in the SISO Entity List,
/// custom entity, OK. Several entities may map to the same SISO type.
/// </summary>
public static class EntityCheck
{
    /// <summary>
    /// The row number of a sheet's first entity or entry: rows are numbered from 1, the header has no number. (Import
    /// messages count the file's own lines instead, header included, as "Line N" or "Excel Row N", so they point at the
    /// right place in the file and are not mistaken for a sheet row.)
    /// </summary>
    public const int FirstDataRow = 1;

    /// <summary>Evaluates every row of the system in one pass, in sheet order.</summary>
    public static IReadOnlyList<CheckResult> EvaluateAll(SimulationSystem system, SisoEntityList sisoList)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(sisoList);

        return system.Entities.Select(e => Evaluate(e, sisoList)).ToList();
    }

    private static CheckResult Evaluate(NativeEntity entity, SisoEntityList sisoList)
    {
        if (entity.SisoText.Length == 0)
        {
            return new CheckResult(CheckKind.NotMapped, "Not Mapped");
        }

        if (entity.SisoType is not SisoEntityType code || !sisoList.TryGet(code, out SisoEntry entry))
        {
            return new CheckResult(CheckKind.NotInList, "Not In SISO Entity List");
        }

        return entry.IsCustom
            ? new CheckResult(CheckKind.OkCustom, "OK (Custom Entity)")
            : new CheckResult(CheckKind.Ok, "OK");
    }
}
