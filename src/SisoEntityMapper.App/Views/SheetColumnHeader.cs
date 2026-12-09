namespace SisoEntityMapper.App.Views;

/// <summary>The content of a sheet column header: its caption, and whether the column is read-only or custom.</summary>
public sealed class SheetColumnHeader
{
    public string Caption { get; set; } = string.Empty;

    /// <summary>Calculated or locked: the header is grey with a lock.</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>A user-defined column: the header is tinted blue.</summary>
    public bool IsCustomColumn { get; set; }

    /// <summary>"(Editable)", "(Calculated, Read-Only)" and the like.</summary>
    public string ToolTip { get; set; } = string.Empty;
}
