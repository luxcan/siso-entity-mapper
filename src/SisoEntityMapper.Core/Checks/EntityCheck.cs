namespace SisoEntityMapper.Core.Checks;

/// <summary>
/// The Check column of a system sheet. First match wins: not mapped (no SISO type), not in the SISO Entity List,
/// custom entity, OK. Several entities may map to the same SISO type.
/// </summary>
public static class EntityCheck
{
    /// <summary>Sheet row of the first data row (the header is row 1).</summary>
    public const int FirstDataRow = 2;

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
