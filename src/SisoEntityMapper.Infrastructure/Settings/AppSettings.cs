namespace SisoEntityMapper.Infrastructure.Settings;

/// <summary>
/// What the app remembers between runs: the last opened workbook, whether the details pane was open, the columns
/// ticked in the Export dialog when "Remember these columns" was on (by header; null when not remembered), and whether
/// the dark theme is on. Never a password or key.
/// </summary>
public sealed record AppSettings(string? LastWorkbookPath, bool IsDetailsOpen = false, IReadOnlyList<string>? ExportColumns = null, bool IsDarkTheme = false)
{
    public static AppSettings Empty { get; } = new(LastWorkbookPath: null);
}
