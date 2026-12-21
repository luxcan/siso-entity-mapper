namespace SisoEntityMapper.Infrastructure.Settings;

/// <summary>
/// What the app remembers between runs: the last opened workbook, whether the details pane was open, and whether the
/// dark theme is on. Never a password or key.
/// </summary>
public sealed record AppSettings(string? LastWorkbookPath, bool IsDetailsOpen = false, bool IsDarkTheme = false)
{
    public static AppSettings Empty { get; } = new(LastWorkbookPath: null);
}
