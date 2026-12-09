using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Core.Checks;

/// <summary>
/// Every non-OK Check in the workbook, in tab order: per system sheet, row by row, the Check (No SISO Type,
/// Not In SISO Entity List, Collision) and then values of Number columns that are not numbers (kept after a type change);
/// then custom SISO entries (Conflicts With SISO, Outside Custom Range). Not Mapped cells are expected and not listed.
/// </summary>
public static class WorkbookValidator
{
    public const string SisoEntityListSheetName = "SISO Entity List";

    public const string NotANumberText = "Not A Number";

    public static IReadOnlyList<Problem> Validate(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var problems = new List<Problem>();
        IReadOnlyList<CustomColumnDefinition> customColumns = workbook.CustomColumns;
        int sisoColumn = SheetColumns.SystemSisoEntityTypeIndex(customColumns.Count);

        foreach (SimulationSystem system in workbook.Systems)
        {
            IReadOnlyList<CheckResult> checks = EntityCheck.EvaluateAll(system, workbook.SisoList);
            for (int row = 0; row < checks.Count; row++)
            {
                NativeEntity entity = system.Entities[row];
                if (SeverityOf(checks[row].Kind) is ProblemSeverity severity)
                {
                    problems.Add(SystemProblem(system, row, sisoColumn, SheetColumns.SisoEntityTypeName, checks[row].Text, entity.Name, severity));
                }

                for (int c = 0; c < customColumns.Count; c++)
                {
                    CustomColumnDefinition column = customColumns[c];
                    if (entity.CustomValues.TryGetValue(column.Id, out string? value) && !CustomColumnDefinition.IsValidValue(column.Type, value))
                    {
                        int index = SheetColumns.SystemCustomColumnIndex(c);
                        problems.Add(SystemProblem(system, row, index, column.HeaderText, NotANumberText, entity.Name, ProblemSeverity.Warning));
                    }
                }
            }
        }

        IReadOnlyList<SisoEntry> entries = workbook.SisoList.Entries;
        for (int row = 0; row < entries.Count; row++)
        {
            SisoEntry entry = entries[row];
            string check = CustomEntryCheck.Evaluate(entry, workbook.SisoList, workbook.CustomExtraMin);
            if (entry.IsCustom && check != CustomEntryCheck.OkText)
            {
                problems.Add(new Problem(
                    SheetKind.SisoEntityList,
                    null,
                    SisoEntityListSheetName,
                    row,
                    0,
                    SheetColumns.CellName(row + EntityCheck.FirstDataRow, SheetColumns.SisoEntityTypeName),
                    check,
                    $"{entry.Code}  {entry.Name}",
                    ProblemSeverity.Warning));
            }
        }

        return problems;
    }

    private static Problem SystemProblem(SimulationSystem system, int row, int column, string columnName, string text, string subject, ProblemSeverity severity) =>
        new(
            SheetKind.System,
            system.Id,
            system.Name,
            row,
            column,
            SheetColumns.CellName(row + EntityCheck.FirstDataRow, columnName),
            text,
            subject,
            severity);

    private static ProblemSeverity? SeverityOf(CheckKind kind) => kind switch
    {
        CheckKind.NoSisoType or CheckKind.NotInList => ProblemSeverity.Error,
        CheckKind.Collision => ProblemSeverity.Warning,
        _ => null,
    };
}
