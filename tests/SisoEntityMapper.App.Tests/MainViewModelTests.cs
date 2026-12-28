using Microsoft.Data.Sqlite;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Core.Sheets;
using SisoEntityMapper.Infrastructure.Settings;
using SisoEntityMapper.Infrastructure.Storage;

namespace SisoEntityMapper.App.Tests;

public sealed class MainViewModelTests : IDisposable
{
    private const string Password = "correct horse";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SisoEntityMapperAppTests", Guid.NewGuid().ToString("N"));
    private readonly FakeDialogService _dialogs = new();
    private readonly AppSettingsStore _settings;
    private readonly MainViewModel _shell;

    public MainViewModelTests()
    {
        Directory.CreateDirectory(_folder);
        _settings = new AppSettingsStore(Path.Combine(_folder, "settings.json"));
        string bundled = Path.Combine(AppContext.BaseDirectory, "Fixtures", "siso-ref-010-excerpt.xml");
        _shell = new MainViewModel(_dialogs, _settings, BundledSisoList.FromFile(bundled), _folder);
    }

    private string DbPath => Path.Combine(_folder, "Exercise.db");

    public void Dispose()
    {
        _shell.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Start_NothingRemembered_StaysOnTheStartScreen()
    {
        await _shell.StartAsync();

        Assert.True(_shell.IsStartVisible);
        Assert.False(_shell.HasWorkbook);
    }

    [Fact]
    public async Task Start_RememberedFileMissing_SaysSoAndForgetsIt()
    {
        _settings.RecordOpened(DbPath);

        await _shell.StartAsync();

        (string title, string message) = Assert.Single(_dialogs.Messages);
        Assert.Equal("Last Workbook Not Found", title);
        Assert.Contains(DbPath, message, StringComparison.Ordinal);
        Assert.True(_shell.IsStartVisible);
        Assert.Null(_settings.Load().LastWorkbookPath);
    }

    [Fact]
    public async Task Start_RememberedWithoutPassword_OpensStraightAway()
    {
        CreateWorkbook(password: null);
        _settings.RecordOpened(DbPath);

        await _shell.StartAsync();

        Assert.Empty(_dialogs.PasswordPromptTitles);
        Assert.True(_shell.HasWorkbook);
        Assert.True(_shell.IsUnprotected);
    }

    [Fact]
    public async Task Start_RememberedWithPassword_AsksAndRetriesAfterAWrongOne()
    {
        CreateWorkbook(Password);
        _settings.RecordOpened(DbPath);
        _dialogs.Passwords.Enqueue("wrong password");
        _dialogs.Passwords.Enqueue(Password);

        await _shell.StartAsync();

        Assert.Equal(["Enter Password"], _dialogs.PasswordPromptTitles);
        Assert.Contains("Wrong password", Assert.Single(_dialogs.PasswordErrors), StringComparison.Ordinal);
        Assert.True(_shell.HasWorkbook);
        Assert.True(_shell.IsPasswordProtected);
    }

    [Fact]
    public async Task Start_PasswordCancelled_StaysOnTheStartScreen()
    {
        CreateWorkbook(Password);
        _settings.RecordOpened(DbPath);

        await _shell.StartAsync();

        Assert.True(_shell.IsStartVisible);
    }

    [Fact]
    public async Task NewWorkbook_WithPassword_ImportsTheBundledListAndIsRemembered()
    {
        _dialogs.NewWorkbookPaths.Enqueue(DbPath);
        _dialogs.NewPasswords.Enqueue((null, Password));

        await _shell.NewWorkbookCommand.ExecuteAsync(null);

        Assert.True(_shell.HasWorkbook);
        Assert.True(_shell.IsPasswordProtected);
        Assert.Equal(32, _shell.Session!.Workbook.SisoList.ImportedCount);
        Assert.Equal(DbPath, _settings.Load().LastWorkbookPath);
        Assert.Empty(_shell.SystemTabs);
        Assert.Equal(["SISO Mapping", "SISO Entity List"], _shell.ReferenceTabs.Select(t => t.Title));
        Assert.Equal(SheetKind.SisoEntityList, _shell.ActiveSheet!.Kind);
        Assert.Equal(32, Assert.IsType<SisoListSheetViewModel>(_shell.ActiveSheet).Rows.Count);
        Assert.Equal(("Exercise.db", DbPath), (_shell.WorkbookFileName, _shell.WorkbookPath));
        Assert.Equal(_shell.Session.Workbook.SisoVersion, _shell.SisoVersionText);
        Assert.NotEmpty(_shell.SisoVersionText);
    }

    [Fact]
    public async Task FileMenuImport_ShowsTheSisoEntityList_AndAsksForTheXml()
    {
        _dialogs.NewWorkbookPaths.Enqueue(DbPath);
        _dialogs.NewPasswords.Enqueue((null, null));
        await _shell.NewWorkbookCommand.ExecuteAsync(null);
        _shell.ReferenceTabs.Single(t => t.Kind == SheetKind.SisoMapping).SelectCommand.Execute(null);
        _dialogs.FilesToOpen.Enqueue(null); // the Open dialog is cancelled

        await _shell.ImportSisoXmlCommand.ExecuteAsync(null);

        Assert.Equal(SheetKind.SisoEntityList, _shell.ActiveSheet!.Kind);
        Assert.Empty(_dialogs.FilesToOpen);
    }

    [Fact]
    public async Task LeavingASheet_SwitchingTabOrClosingTheWorkbook_EndsItsCellEditFirst()
    {
        await NewPlainWorkbookAsync();
        var asked = new List<SheetViewModel>();
        _shell.ActiveSheet!.EndEditRequested += (sheet, _) => asked.Add((SheetViewModel)sheet!);
        SheetViewModel list = _shell.ActiveSheet;

        _shell.ReferenceTabs.Single(t => t.Kind == SheetKind.SisoMapping).SelectCommand.Execute(null);
        Assert.Contains(list, asked);
        Assert.Equal(SheetKind.SisoMapping, _shell.ActiveSheet!.Kind);

        SheetViewModel mapping = _shell.ActiveSheet;
        _shell.ActiveSheet.EndEditRequested += (sheet, _) => asked.Add((SheetViewModel)sheet!);
        _shell.CloseWorkbookCommand.Execute(null);
        Assert.Contains(mapping, asked);
        Assert.False(_shell.HasWorkbook);
    }

    [Fact]
    public async Task ACellThatRefusesItsValue_KeepsTheSheetAndTheWorkbookOpen()
    {
        await NewPlainWorkbookAsync();
        var list = (SisoListSheetViewModel)_shell.ActiveSheet!;
        list.RowsView.EditItem(list.Rows[0]); // the grid keeps the edit: the cell refused what was typed

        _shell.ReferenceTabs.Single(t => t.Kind == SheetKind.SisoMapping).SelectCommand.Execute(null);
        Assert.Same(list, _shell.ActiveSheet);

        _shell.CloseWorkbookCommand.Execute(null);
        Assert.True(_shell.HasWorkbook);
        Assert.False(_shell.EndActiveEdit());

        _dialogs.Texts.Enqueue("System C");
        _shell.AddSystemCommand.Execute(null);
        Assert.Empty(_shell.SystemTabs);
        Assert.Same(list, _shell.ActiveSheet);

        list.RowsView.CommitEdit(); // the user fixed the value, or pressed Esc
        Assert.True(_shell.EndActiveEdit());
    }

    [Fact]
    public async Task NewWorkbook_WithoutPassword_OpensWithoutAPromptNextTime()
    {
        _dialogs.NewWorkbookPaths.Enqueue(DbPath);
        _dialogs.NewPasswords.Enqueue((null, null));
        await _shell.NewWorkbookCommand.ExecuteAsync(null);
        _shell.CloseWorkbookCommand.Execute(null);

        await _shell.OpenPathAsync(DbPath);

        Assert.Empty(_dialogs.PasswordPromptTitles);
        Assert.True(_shell.IsUnprotected);
    }

    [Fact]
    public async Task NewWorkbook_ExistingFile_IsRefusedAndTheLocationAskedAgain()
    {
        File.WriteAllText(DbPath, "x");
        _dialogs.NewWorkbookPaths.Enqueue(DbPath);
        _dialogs.NewWorkbookPaths.Enqueue(null);

        await _shell.NewWorkbookCommand.ExecuteAsync(null);

        Assert.Equal("File Already Exists", Assert.Single(_dialogs.Messages).Title);
        Assert.False(_shell.HasWorkbook);
    }

    [Fact]
    public async Task NewWorkbook_MissingBundledList_StillCreatesTheWorkbookAndSaysWhy()
    {
        using var shell = new MainViewModel(_dialogs, _settings, BundledSisoList.FromFile(Path.Combine(_folder, "missing.xml")), _folder);
        _dialogs.NewWorkbookPaths.Enqueue(DbPath);
        _dialogs.NewPasswords.Enqueue((null, null));

        await shell.NewWorkbookCommand.ExecuteAsync(null);

        Assert.True(shell.HasWorkbook);
        Assert.Equal("SISO Entity List Not Imported", Assert.Single(_dialogs.Messages).Title);
    }

    [Fact]
    public async Task Systems_AddRenameMoveDelete_KeepTabsInOrderAndSaved()
    {
        await NewPlainWorkbookAsync();

        AddSystems("System A", "System B");
        _dialogs.Texts.Enqueue("system a");
        _dialogs.Texts.Enqueue("System C");
        _shell.AddSystemCommand.Execute(null);
        Assert.Equal(["System A", "System B", "System C"], _shell.SystemTabs.Select(t => t.Title));
        Assert.Contains("already exists", Assert.Single(_dialogs.TextErrors), StringComparison.Ordinal);
        Assert.True(_shell.SystemTabs[2].IsActive);

        _dialogs.Texts.Enqueue("System Bravo");
        _shell.SystemTabs[1].RenameCommand.Execute(null);
        _shell.SystemTabs[1].MoveLeftCommand.Execute(null);
        _shell.SystemTabs[0].MoveLeftCommand.Execute(null);
        Assert.Equal(["System Bravo", "System A", "System C"], _shell.SystemTabs.Select(t => t.Title));

        _dialogs.Confirmations.Enqueue(true);
        _shell.SystemTabs[0].DeleteCommand.Execute(null);
        (string title, string message, bool isDanger) = Assert.Single(_dialogs.ConfirmRequests);
        Assert.Equal("Delete “System Bravo”?", title);
        Assert.Contains("and its 0 entities", message, StringComparison.Ordinal);
        Assert.True(isDanger);

        _shell.CloseWorkbookCommand.Execute(null);
        await _shell.OpenPathAsync(DbPath);
        Assert.Equal(["System A", "System C"], _shell.SystemTabs.Select(t => t.Title));
    }

    [Fact]
    public async Task SortTabs_BothWays_IsSaved()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System 10", "System 2", "Alpha");

        _shell.SystemTabs[0].SortAscendingCommand.Execute(null);
        Assert.Equal(["Alpha", "System 2", "System 10"], _shell.SystemTabs.Select(t => t.Title));
        Assert.True(_shell.SystemTabs[0].IsActive);

        _shell.SystemTabs[0].SortDescendingCommand.Execute(null);
        _shell.CloseWorkbookCommand.Execute(null);
        await _shell.OpenPathAsync(DbPath);
        Assert.Equal(["System 10", "System 2", "Alpha"], _shell.SystemTabs.Select(t => t.Title));
    }

    [Fact]
    public async Task ReorderingTabs_KeepsTheActiveSheetAndItsSearch()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A", "System B", "System C");
        SheetViewModel active = _shell.ActiveSheet!;
        active.SearchText = "tank";

        _shell.MoveSystem(_shell.SystemTabs[2], 0);
        _shell.SystemTabs[1].SelectCommand.Execute(null);
        _shell.SystemTabs[0].SelectCommand.Execute(null);

        Assert.Equal(["System C", "System A", "System B"], _shell.SystemTabs.Select(t => t.Title));
        Assert.Same(active, _shell.ActiveSheet);
        Assert.Equal("tank", active.SearchText);
    }

    [Fact]
    public async Task ReorderingTabs_ReordersTheSystemsInSuggestions()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A", "System B", "System C");
        Core.Workbook workbook = _shell.Session!.Workbook;
        string code = workbook.SisoList.Entries[0].Code.ToString();
        foreach (Core.SimulationSystem system in workbook.Systems.Take(2))
        {
            workbook.SetEntitySiso(system.Id, workbook.AddEntity(system.Id, "Tank").Id, code);
        }

        _shell.SystemTabs[1].SelectCommand.Execute(null);
        _shell.SystemTabs[2].SelectCommand.Execute(null);
        var sheet = (SystemSheetViewModel)_shell.ActiveSheet!;

        _shell.MoveSystem(_shell.SystemTabs[1], 0);

        Assert.Same(sheet, _shell.ActiveSheet);
        Assert.Equal(["System B", "System A"], sheet.Suggest(code).Items[0].UsedBySystems);
    }

    [Fact]
    public async Task ReorderingTabs_OnSisoMapping_StartsItAfresh_ForItsColumnPerSystem()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A", "System B");
        _shell.ReferenceTabs[0].SelectCommand.Execute(null);
        SheetViewModel before = _shell.ActiveSheet!;

        _shell.MoveSystem(_shell.SystemTabs[0], 1);

        Assert.IsType<SisoMappingSheetViewModel>(_shell.ActiveSheet);
        Assert.NotSame(before, _shell.ActiveSheet);
        Assert.DoesNotContain(before, _shell.OpenSheets);
        Assert.True(_shell.ReferenceTabs[0].IsActive);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(2)]
    public async Task MoveSystem_NowhereToGo_ChangesNothing(int target)
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A", "System B");
        int revision = _shell.Session!.Workbook.Revision;

        _shell.MoveSystem(_shell.SystemTabs[0], target);

        Assert.Equal(revision, _shell.Session.Workbook.Revision);
    }

    [Fact]
    public async Task DeleteSystem_Cancelled_KeepsIt()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A");
        _dialogs.Confirmations.Enqueue(false);

        _shell.SystemTabs[0].DeleteCommand.Execute(null);

        Assert.Single(_shell.SystemTabs);
    }

    [Fact]
    public async Task FormulaBar_ShowsTheSelectedCell()
    {
        await NewPlainWorkbookAsync();
        var list = Assert.IsType<SisoListSheetViewModel>(_shell.ActiveSheet);

        list.OnCurrentCellChanged(list.Rows[0], 1);
        Assert.Equal(("Row 1 · SISO Name", list.Rows[0].Name), (list.NameBox, list.CellValue));

        list.OnCurrentCellChanged(null, -1);
        Assert.Equal((string.Empty, string.Empty), (list.NameBox, list.CellValue));
    }

    [Fact]
    public void APreferenceThatCannotBeSaved_StillApplies_AndTheUserIsTold()
    {
        _settings.RecordDarkTheme(false);
        File.SetAttributes(_settings.FilePath, FileAttributes.ReadOnly);
        try
        {
            _shell.UseDarkThemeCommand.Execute(null);

            Assert.True(_shell.IsDarkTheme);
            Assert.Equal("Setting Not Remembered", Assert.Single(_dialogs.Messages).Title);
        }
        finally
        {
            File.SetAttributes(_settings.FilePath, FileAttributes.Normal);
        }
    }

    [Fact]
    public void RestoringSavedPreferences_DoesNotWriteThemAgain()
    {
        _settings.RecordDarkTheme(true);
        DateTime written = File.GetLastWriteTimeUtc(_settings.FilePath);
        File.SetAttributes(_settings.FilePath, FileAttributes.ReadOnly);
        try
        {
            using var next = new MainViewModel(_dialogs, _settings, BundledSisoList.FromFile(Path.Combine(_folder, "missing.xml")), _folder);

            Assert.True(next.IsDarkTheme);
            Assert.Empty(_dialogs.Messages);
            Assert.Equal(written, File.GetLastWriteTimeUtc(_settings.FilePath));
        }
        finally
        {
            File.SetAttributes(_settings.FilePath, FileAttributes.Normal);
        }
    }

    [Fact]
    public void Theme_IsRememberedForNextTime()
    {
        Assert.Equal((false, true), (_shell.IsDarkTheme, _shell.IsLightTheme));

        _shell.UseDarkThemeCommand.Execute(null);

        Assert.Equal((true, false), (_shell.IsDarkTheme, _shell.IsLightTheme));
        Assert.True(_settings.Load().IsDarkTheme);
        using var next = new MainViewModel(_dialogs, _settings, BundledSisoList.FromFile(Path.Combine(_folder, "missing.xml")), _folder);
        Assert.True(next.IsDarkTheme);

        _shell.UseLightThemeCommand.Execute(null);
        Assert.False(_settings.Load().IsDarkTheme);
    }

    [Fact]
    public async Task Problems_ListNonOkChecksAndGoSelectsTheCell()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A");
        var workbook = _shell.Session!.Workbook;
        long systemId = workbook.Systems[0].Id;
        workbook.AddEntity(systemId, "Fighter_A");
        var unknown = workbook.AddEntity(systemId, "Truck_A");
        workbook.SetEntitySiso(systemId, workbook.Systems[0].Entities[0].Id, "1:1:1:93:2:0:0");
        workbook.SetEntitySiso(systemId, unknown.Id, "9:9:9:9:9:9:9");
        workbook.AddEntity(systemId, "Unmapped_A"); // not mapped: a choice, not a problem

        await _shell.RefreshProblemsAsync();

        ProblemItemViewModel problem = Assert.Single(_shell.Problems);
        Assert.Equal("Problems (1)", _shell.ProblemsTitle);
        Assert.Equal(("Row 2 · SISO Entity Type", "Not in SISO Entity List", "Truck_A"), (problem.Problem.Cell, problem.Problem.Text, problem.Problem.Subject));
        Assert.True(problem.IsError);

        _shell.ReferenceTabs[0].SelectCommand.Execute(null);
        var mapping = (SisoMappingSheetViewModel)_shell.ActiveSheet!;
        mapping.RowsView.EditItem(mapping.RowsView.GetItemAt(0)); // a cell that refused its value keeps the sheet
        problem.GoCommand.Execute(null);
        Assert.Same(mapping, _shell.ActiveSheet);

        mapping.RowsView.CommitEdit();
        problem.GoCommand.Execute(null);

        Assert.True(_shell.SystemTabs[0].IsActive);
        Assert.Equal(("Row 2 · SISO Entity Type", "9:9:9:9:9:9:9"), (_shell.ActiveSheet!.NameBox, _shell.ActiveSheet.CellValue));
    }

    [Fact]
    public async Task Passwords_AddChangeRemove_SwitchTheMenu()
    {
        await NewPlainWorkbookAsync();
        Assert.False(_shell.ChangePasswordCommand.CanExecute(null));

        _dialogs.NewPasswords.Enqueue((null, Password));
        _shell.AddPasswordCommand.Execute(null);
        Assert.True(_shell.IsPasswordProtected);
        Assert.True(_shell.ChangePasswordCommand.CanExecute(null));
        Assert.False(_shell.AddPasswordCommand.CanExecute(null));

        _dialogs.NewPasswords.Enqueue(("not it", "battery staple"));
        _dialogs.NewPasswords.Enqueue((Password, "battery staple"));
        _shell.ChangePasswordCommand.Execute(null);
        Assert.Equal("The current password is wrong. Please try again.", Assert.Single(_dialogs.PasswordErrors));

        _dialogs.Passwords.Enqueue("battery staple");
        _shell.RemovePasswordCommand.Execute(null);
        Assert.True(_shell.IsUnprotected);
        Assert.Equal("Remove the Password?", _dialogs.PasswordPromptTitles.Last());
    }

    private void CreateWorkbook(string? password)
    {
        WorkbookCreateResult result = WorkbookDatabase.Create(DbPath, password);
        result.Session!.Dispose();
    }

    [Fact]
    public async Task ReturningToASheet_ShowsTheSameSheetWithItsSearch_WhenNothingChanged()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A");
        _shell.ReferenceTabs[1].SelectCommand.Execute(null);
        var list = (SisoListSheetViewModel)_shell.ActiveSheet!;
        list.SearchText = "fighter";

        _shell.SystemTabs[0].SelectCommand.Execute(null);
        SheetViewModel system = _shell.ActiveSheet!;
        _shell.ReferenceTabs[1].SelectCommand.Execute(null);

        Assert.Same(list, _shell.ActiveSheet);
        Assert.Equal("fighter", list.SearchText);
        Assert.Equal([system, list], _shell.OpenSheets);
        Assert.Equal([false, true], _shell.OpenSheets.Select(s => s.IsActiveSheet));
    }

    [Fact]
    public async Task MappingAnEntity_UpdatesUsedByOnTheKeptList_KeepingItsRows()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A");
        _shell.Session!.Workbook.AddEntity(_shell.Session.Workbook.Systems[0].Id, "Fighter_A");
        _shell.ReferenceTabs[1].SelectCommand.Execute(null);
        var list = (SisoListSheetViewModel)_shell.ActiveSheet!;
        SisoEntryRowViewModel row = list.Rows.First(r => r.Entry is not null);
        Assert.False(row.IsUsed);

        _shell.SystemTabs[0].SelectCommand.Execute(null);
        ((SystemSheetViewModel)_shell.ActiveSheet!).Rows.Single(r => r.Name == "Fighter_A").SisoText = row.Code;
        _shell.ReferenceTabs[1].SelectCommand.Execute(null);

        Assert.Same(list, _shell.ActiveSheet);
        Assert.Same(row, list.Rows.First(r => r.Entry is not null));
        Assert.Equal(["System A"], row.UsedBy);
    }

    [Fact]
    public async Task ChangingWhatTheListShows_RebuildsTheKeptListsRows_KeepingTheSheet()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A");
        _shell.ReferenceTabs[1].SelectCommand.Execute(null);
        var list = (SisoListSheetViewModel)_shell.ActiveSheet!;
        SisoEntryRowViewModel row = list.Rows[0];

        _shell.SystemTabs[0].SelectCommand.Execute(null);
        _shell.Session!.Workbook.SetCustomExtraMin(210); // the custom-entry Check of every row may change
        _shell.ReferenceTabs[1].SelectCommand.Execute(null);

        Assert.Same(list, _shell.ActiveSheet);
        Assert.DoesNotContain(row, list.Rows);
    }

    [Fact]
    public async Task ASystemSheet_IsBuiltAgain_WhenTheWorkbookChangedSinceItWasShown()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A", "System B");
        _shell.SystemTabs[0].SelectCommand.Execute(null);
        SheetViewModel systemA = _shell.ActiveSheet!;

        _shell.SystemTabs[1].SelectCommand.Execute(null);
        Core.Workbook workbook = _shell.Session!.Workbook;
        workbook.AddCustomColumn(workbook.Systems[0].Id, "Notes", null, Core.CustomColumnType.Text);
        _shell.SystemTabs[0].SelectCommand.Execute(null);

        Assert.NotSame(systemA, _shell.ActiveSheet);
        Assert.Single(((SystemSheetViewModel)_shell.ActiveSheet!).Columns);
        Assert.DoesNotContain(systemA, _shell.OpenSheets);
    }

    [Fact]
    public async Task AddingASystem_LetsGoOfTheKeptSheets()
    {
        await NewPlainWorkbookAsync();
        AddSystems("System A");
        _shell.ReferenceTabs[1].SelectCommand.Execute(null);
        _shell.ReferenceTabs[0].SelectCommand.Execute(null);

        AddSystems("System B");

        SheetViewModel active = _shell.ActiveSheet!;
        Assert.Equal([active], _shell.OpenSheets);
        Assert.True(active.IsActiveSheet);
    }

    private async Task NewPlainWorkbookAsync()
    {
        _dialogs.NewWorkbookPaths.Enqueue(DbPath);
        _dialogs.NewPasswords.Enqueue((null, null));
        await _shell.NewWorkbookCommand.ExecuteAsync(null);
    }

    private void AddSystems(params string[] names)
    {
        foreach (string name in names)
        {
            _dialogs.Texts.Enqueue(name);
            _shell.AddSystemCommand.Execute(null);
        }
    }
}
