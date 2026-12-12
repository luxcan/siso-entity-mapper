using SisoEntityMapper.Infrastructure.Settings;
using SisoEntityMapper.Infrastructure.Tests.Storage;

namespace SisoEntityMapper.Infrastructure.Tests.Settings;

public sealed class AppSettingsStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly AppSettingsStore _store;

    public AppSettingsStoreTests()
    {
        _store = new AppSettingsStore(_folder.File(Path.Combine("SisoEntityMapper", "settings.json")));
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void MissingFile_GivesEmptySettings()
    {
        Assert.Equal(AppSettings.Empty, _store.Load());
    }

    [Fact]
    public void CorruptFile_GivesEmptySettings()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_store.FilePath)!);
        File.WriteAllText(_store.FilePath, "{ not json");

        AppSettings settings = _store.Load();

        Assert.Null(settings.LastWorkbookPath);
    }

    [Fact]
    public void LastPath_RoundTrips()
    {
        string workbook = Workbook("a.db");

        _store.RecordOpened(workbook);

        Assert.Equal(workbook, _store.Load().LastWorkbookPath);
    }

    [Fact]
    public void DetailsPane_IsRemembered_AlongsideTheLastWorkbook()
    {
        string workbook = Workbook("a.db");
        _store.RecordOpened(workbook);

        _store.RecordDetailsOpen(true);
        _store.RecordOpened(workbook);

        Assert.Equal(new AppSettings(workbook, IsDetailsOpen: true), _store.Load());
    }

    [Fact]
    public void ExportColumns_AreRememberedAndForgotten_WithoutTouchingTheRest()
    {
        _store.RecordDetailsOpen(true);

        _store.RecordExportColumns(["Entity Name", "SISO Entity Type"]);
        Assert.Equal(["Entity Name", "SISO Entity Type"], _store.Load().ExportColumns);
        Assert.True(_store.Load().IsDetailsOpen);

        _store.RecordExportColumns(null);
        Assert.Null(_store.Load().ExportColumns);
    }

    [Fact]
    public void LastPath_IsTheMostRecentlyOpened()
    {
        _store.RecordOpened(Workbook("a.db"));
        string b = Workbook("b.db");

        _store.RecordOpened(b);

        Assert.Equal(b, _store.Load().LastWorkbookPath);
    }

    [Fact]
    public void MissingLastWorkbook_IsStillReturned_SoTheAppCanSaySo()
    {
        string gone = Workbook("gone.db");
        _store.RecordOpened(gone);
        File.Delete(gone);

        Assert.Equal(gone, _store.Load().LastWorkbookPath);
    }

    [Fact]
    public void SettingsFile_HoldsOnlyPathsAndNoTempFileIsLeft()
    {
        _store.RecordOpened(Workbook("a.db"));

        string json = File.ReadAllText(_store.FilePath);

        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("key", json, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(_store.FilePath + ".tmp"));
    }

    private string Workbook(string name)
    {
        string path = _folder.File(name);
        File.WriteAllText(path, "x");
        return path;
    }
}
