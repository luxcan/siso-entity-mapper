using System.Text.Json;

namespace SisoEntityMapper.Infrastructure.Settings;

/// <summary>
/// Reads and writes settings.json (by default in %LOCALAPPDATA%\SisoEntityMapper).
/// A missing or corrupt file falls back to empty settings; writes are atomic (temp file, then replace).
/// </summary>
public sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions s_jsonOptions = new() { WriteIndented = true };

    public AppSettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
    }

    public static string DefaultFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SisoEntityMapper", "settings.json");

    public string FilePath { get; }

    /// <summary>Loads the settings as saved. The last workbook may no longer exist: the app checks and says so.</summary>
    public AppSettings Load()
    {
        StoredSettings? stored;
        try
        {
            stored = JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(FilePath), s_jsonOptions);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or JsonException)
        {
            return AppSettings.Empty;
        }

        if (stored is null)
        {
            return AppSettings.Empty;
        }

        return new AppSettings(string.IsNullOrWhiteSpace(stored.LastWorkbookPath) ? null : stored.LastWorkbookPath, stored.IsDetailsOpen, stored.ExportColumns, stored.IsDarkTheme);
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string json = JsonSerializer.Serialize(new StoredSettings(settings.LastWorkbookPath, settings.IsDetailsOpen, settings.ExportColumns, settings.IsDarkTheme), s_jsonOptions);
        string tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, FilePath, overwrite: true);
    }

    /// <summary>Remembers a workbook that was just opened, so the next start offers it.</summary>
    public AppSettings RecordOpened(string workbookPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workbookPath);
        AppSettings updated = Load() with { LastWorkbookPath = Path.GetFullPath(workbookPath) };
        Save(updated);
        return updated;
    }

    /// <summary>Remembers whether the details pane is open, so it opens the same way next time.</summary>
    public AppSettings RecordDetailsOpen(bool isOpen)
    {
        AppSettings updated = Load() with { IsDetailsOpen = isOpen };
        Save(updated);
        return updated;
    }

    /// <summary>Remembers the columns ticked in the Export dialog (by header), or forgets them (null).</summary>
    public AppSettings RecordExportColumns(IReadOnlyList<string>? headers)
    {
        AppSettings updated = Load() with { ExportColumns = headers };
        Save(updated);
        return updated;
    }

    /// <summary>Remembers the light or dark theme, so the app starts the same way next time.</summary>
    public AppSettings RecordDarkTheme(bool isDark)
    {
        AppSettings updated = Load() with { IsDarkTheme = isDark };
        Save(updated);
        return updated;
    }

    private sealed record StoredSettings(string? LastWorkbookPath, bool IsDetailsOpen, IReadOnlyList<string>? ExportColumns = null, bool IsDarkTheme = false);
}
