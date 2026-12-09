namespace SisoEntityMapper.Core.Checks;

/// <summary>
/// The Check column of a system sheet. First match wins:
/// fallback target, no SISO type, not in the SISO Entity List, collision with an earlier row, custom entity, OK.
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

        var firstRowByCode = new Dictionary<SisoEntityType, int>();
        var results = new List<CheckResult>(system.Entities.Count);
        for (int index = 0; index < system.Entities.Count; index++)
        {
            results.Add(Evaluate(system.Entities[index], index, sisoList, firstRowByCode));
        }

        return results;
    }

    private static CheckResult Evaluate(
        NativeEntity entity,
        int index,
        SisoEntityList sisoList,
        Dictionary<SisoEntityType, int> firstRowByCode)
    {
        if (entity.IsFallbackTarget)
        {
            return new CheckResult(CheckKind.FallbackTarget, "Fallback Target");
        }

        if (entity.SisoText.Length == 0)
        {
            return new CheckResult(CheckKind.NoSisoType, "No SISO Type");
        }

        if (entity.SisoType is not SisoEntityType code || !sisoList.TryGet(code, out SisoEntry entry))
        {
            return new CheckResult(CheckKind.NotInList, "Not In SISO Entity List");
        }

        int row = index + FirstDataRow;
        if (!firstRowByCode.TryAdd(code, row))
        {
            int firstRow = firstRowByCode[code];
            return new CheckResult(CheckKind.Collision, $"Collision (Row {firstRow})", firstRow);
        }

        return entry.IsCustom
            ? new CheckResult(CheckKind.OkCustom, "OK (Custom Entity)")
            : new CheckResult(CheckKind.Ok, "OK");
    }
}
