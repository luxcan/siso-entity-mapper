namespace SisoEntityMapper.App.ViewModels;

/// <summary>A sheet row that can say why text typed into one of its cells cannot go in, before the grid commits it.</summary>
public interface ICellTextCheck
{
    /// <summary>The reason to show beside the cell (which then stays open), or null when the text can go in.</summary>
    string? CheckCellText(int column, string? text);
}
