namespace SisoEntityMapper.Infrastructure.Settings;

/// <summary>What the app remembers between runs: only the last opened workbook. Never a password or key.</summary>
public sealed record AppSettings(string? LastWorkbookPath)
{
    public static AppSettings Empty { get; } = new(LastWorkbookPath: null);
}
