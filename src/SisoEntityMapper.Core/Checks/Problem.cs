using SisoEntityMapper.Core.Sheets;

namespace SisoEntityMapper.Core.Checks;

/// <summary>One non-OK Check in the workbook, for the Problems panel.</summary>
/// <param name="Sheet">Which kind of sheet it is on.</param>
/// <param name="SystemId">The system, for system sheets; null on the SISO Entity List.</param>
/// <param name="SheetName">The tab name.</param>
/// <param name="RowIndex">0-based data row in the unfiltered sheet (its row number is index + 1).</param>
/// <param name="Column">0-based column of the cell.</param>
/// <param name="Cell">The cell, named by row and column, e.g. "Row 7 · SISO Entity Type".</param>
/// <param name="Text">The Check text, e.g. "No SISO Type".</param>
/// <param name="Subject">The entity name, or the code and name of a custom entry.</param>
/// <param name="Severity">Error or warning.</param>
public sealed record Problem(
    SheetKind Sheet,
    long? SystemId,
    string SheetName,
    int RowIndex,
    int Column,
    string Cell,
    string Text,
    string Subject,
    ProblemSeverity Severity);
