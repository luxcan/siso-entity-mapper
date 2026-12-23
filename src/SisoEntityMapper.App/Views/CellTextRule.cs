using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Checks a cell's typed text through its row (<see cref="ICellTextCheck"/>) while the grid commits the cell. The grid
/// only writes cell values to the row when the whole row is committed, so a problem found then could not be shown on
/// the cell; found here, the cell stays open with the reason beside it (the editor's error template).
/// </summary>
public sealed class CellTextRule : ValidationRule
{
    public CellTextRule()
        : base(ValidationStep.RawProposedValue, validatesOnTargetUpdated: false)
    {
    }

    /// <summary>The sheet column the rule checks, on a sheet whose columns stay in place.</summary>
    public int Column { get; set; }

    /// <summary>On a sheet whose columns can be dragged: the grid column, whose position now is the sheet column.</summary>
    public DataGridColumn? GridColumn { get; set; }

    // Without the binding there is no row to ask; the grid always passes it.
    public override ValidationResult Validate(object value, CultureInfo cultureInfo) => ValidationResult.ValidResult;

    public override ValidationResult Validate(object value, CultureInfo cultureInfo, BindingExpressionBase owner) =>
        (owner as BindingExpression)?.DataItem is ICellTextCheck row && row.CheckCellText(GridColumn?.DisplayIndex ?? Column, value as string) is { } problem
            ? new ValidationResult(false, problem)
            : ValidationResult.ValidResult;
}
