namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// Whether each custom value of a row fits its column type, so a cell style can bind to "Invalid[columnId]".
/// The row hands out a new instance after every change, so bindings re-read it.
/// </summary>
public sealed class InvalidCustomValues
{
    private readonly SystemSheetViewModel _sheet;
    private readonly EntityRowViewModel _row;

    internal InvalidCustomValues(SystemSheetViewModel sheet, EntityRowViewModel row)
    {
        _sheet = sheet;
        _row = row;
    }

    public bool this[long columnId] => _sheet.IsInvalidValue(_row, columnId);
}
