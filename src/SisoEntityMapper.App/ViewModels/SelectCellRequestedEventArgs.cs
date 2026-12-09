namespace SisoEntityMapper.App.ViewModels;

/// <summary>Asks the sheet view to scroll to, select and focus one cell.</summary>
public sealed class SelectCellRequestedEventArgs(object item, int column) : EventArgs
{
    /// <summary>The row view model.</summary>
    public object Item { get; } = item;

    public int Column { get; } = column;

    /// <summary>When set, the view also starts editing the cell (e.g. the name of an entry just added).</summary>
    public bool BeginEdit { get; init; }
}
