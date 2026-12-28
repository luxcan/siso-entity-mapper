using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Checks;
using SisoEntityMapper.Core.Sheets;
using SisoEntityMapper.Infrastructure.Import;
using SisoEntityMapper.Infrastructure.Settings;
using SisoEntityMapper.Infrastructure.Storage;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// The shell: start screen, opening and creating workbooks, passwords, sheet tabs, formula bar source,
/// status bar and the Problems panel. Passwords only pass through dialog callbacks; none is stored here.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable, ISheetHost, ISisoTypeNavigator
{
    private static readonly TimeSpan s_problemsDelay = TimeSpan.FromMilliseconds(300);

    /// <summary>The details pane waits this long after the selection moves, so holding an arrow key stays smooth.</summary>
    private static readonly TimeSpan s_detailsDelay = TimeSpan.FromMilliseconds(80);

    private readonly IDialogService _dialogs;
    private readonly AppSettingsStore _settings;
    private bool _restoringPreferences;
    private readonly BundledSisoList _bundledSiso;
    private readonly string _defaultFolder;
    private CancellationTokenSource? _problemsRefresh;
    private CancellationTokenSource? _detailsRefresh;
    private readonly Dictionary<SheetTabViewModel, SheetViewModel> _keptSheets = [];

    /// <param name="dialogs">Every dialog the shell shows.</param>
    /// <param name="settings">Where the last opened workbook is remembered.</param>
    /// <param name="bundledSiso">The SISO-REF-010 XML that new workbooks import.</param>
    /// <param name="defaultFolder">Where New Workbook suggests saving (the app folder).</param>
    public MainViewModel(IDialogService dialogs, AppSettingsStore settings, BundledSisoList bundledSiso, string defaultFolder)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(bundledSiso);
        _dialogs = dialogs;
        _settings = settings;
        _bundledSiso = bundledSiso;
        _defaultFolder = defaultFolder;
        Details = new SisoTypeDetailsViewModel(this);
        AppSettings saved = settings.Load();
        _restoringPreferences = true; // what was saved is applied, not saved again
        IsDetailsOpen = saved.IsDetailsOpen;
        IsDarkTheme = saved.IsDarkTheme;
        _restoringPreferences = false;
    }

    /// <summary>The details pane: the SISO entity type of the selected row.</summary>
    public SisoTypeDetailsViewModel Details { get; }

    public ObservableCollection<SheetTabViewModel> SystemTabs { get; } = [];

    public ObservableCollection<SheetTabViewModel> ReferenceTabs { get; } = [];

    public ObservableCollection<ProblemItemViewModel> Problems { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWorkbook), nameof(IsStartVisible), nameof(WorkbookPath), nameof(WorkbookFileName), nameof(SisoVersionText), nameof(IsPasswordProtected), nameof(IsUnprotected))]
    [NotifyCanExecuteChangedFor(nameof(CloseWorkbookCommand), nameof(ImportSisoXmlCommand), nameof(AddSystemCommand), nameof(ToggleProblemsCommand), nameof(ToggleDetailsCommand), nameof(ChangePasswordCommand), nameof(AddPasswordCommand), nameof(RemovePasswordCommand))]
    public partial WorkbookSession? Session { get; private set; }

    [ObservableProperty]
    public partial SheetViewModel? ActiveSheet { get; private set; }

    /// <summary>
    /// The sheets visited since the tabs were last built, the active one among them: the window keeps their views, and
    /// shows only the active one, so going back to a sheet (27,000 rows on the SISO Entity List) does not build it again.
    /// </summary>
    public ObservableCollection<SheetViewModel> OpenSheets { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStartVisible))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial string BusyText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsProblemsOpen { get; set; }

    /// <summary>The details pane is open (Details button, View › Details, F4).</summary>
    [ObservableProperty]
    public partial bool IsDetailsOpen { get; set; }

    [ObservableProperty]
    public partial string ProblemsTitle { get; private set; } = string.Format(CultureInfo.CurrentCulture, Strings.ProblemsTitle, 0);

    public bool HasWorkbook => Session is not null;

    public bool IsStartVisible => Session is null && !IsBusy;

    public bool HasNoProblems => Problems.Count == 0;

    public string WorkbookPath => Session?.Path ?? string.Empty;

    /// <summary>The workbook's file name for the status bar (its full path is the tooltip).</summary>
    public string WorkbookFileName => Path.GetFileName(WorkbookPath);

    /// <summary>The SISO-REF-010 version the workbook's list comes from, for the status bar.</summary>
    public string SisoVersionText => Session is null
        ? string.Empty
        : Session.Workbook.SisoVersion.Length == 0 ? Strings.SisoRef010 : Session.Workbook.SisoVersion;

    public bool IsPasswordProtected => Session?.IsPasswordProtected == true;

    public bool IsUnprotected => Session is { IsPasswordProtected: false };

    /// <summary>At launch: open the last workbook (asking for its password if it has one), else stay on the start screen.</summary>
    public async Task StartAsync()
    {
        string? last = _settings.Load().LastWorkbookPath;
        if (last is null)
        {
            return;
        }

        if (!File.Exists(last))
        {
            _dialogs.ShowMessage(Strings.LastNotFoundTitle, string.Format(CultureInfo.CurrentCulture, Strings.LastNotFoundMessage, last));
            _settings.Save(_settings.Load() with { LastWorkbookPath = null });
            return;
        }

        await OpenPathAsync(last);
    }

    /// <summary>Opens a workbook file: straight away without a password, else through the password dialog.</summary>
    public async Task OpenPathAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        WorkbookOpenResult result = await RunBusyAsync(Strings.BusyOpening, () => WorkbookDatabase.Open(path));
        switch (result.Status)
        {
            case WorkbookOpenStatus.Opened:
                Attach(result.Session!);
                break;
            case WorkbookOpenStatus.PasswordRequired:
                await PromptPasswordAndOpenAsync(path);
                break;
            default:
                _dialogs.ShowMessage(Strings.CannotOpenTitle, result.Detail);
                break;
        }
    }

    /// <summary>Recomputes the Problems panel now (normally debounced after each edit).</summary>
    public async Task RefreshProblemsAsync()
    {
        IReadOnlyList<Problem> problems = [];
        if (Session is { } session)
        {
            try
            {
                problems = await Task.Run(() => WorkbookValidator.Validate(session.Workbook));
            }
            catch (InvalidOperationException)
            {
                // The workbook changed while it was being read; the edit has scheduled another refresh.
                ScheduleProblemsRefresh();
                return;
            }
        }

        Problems.Clear();
        foreach (Problem problem in problems)
        {
            Problems.Add(new ProblemItemViewModel(this, problem));
        }

        ProblemsTitle = string.Format(CultureInfo.CurrentCulture, Strings.ProblemsTitle, problems.Count);
        OnPropertyChanged(nameof(HasNoProblems));
    }

    public void Dispose()
    {
        _problemsRefresh?.Cancel();
        _problemsRefresh?.Dispose();
        _detailsRefresh?.Cancel();
        _detailsRefresh?.Dispose();
        Session?.Dispose();
    }

    // ---- File menu ----

    [RelayCommand]
    private async Task NewWorkbookAsync()
    {
        if (!EndActiveEdit())
        {
            return;
        }

        while (true)
        {
            string? path = _dialogs.ChooseNewWorkbookPath(_defaultFolder, WorkbookDatabase.DefaultFileName);
            if (path is null)
            {
                return;
            }

            if (File.Exists(path))
            {
                _dialogs.ShowMessage(Strings.FileExistsTitle, string.Format(CultureInfo.CurrentCulture, Strings.FileExistsMessage, path));
                continue;
            }

            WorkbookCreateResult? created = null;
            string? importError = null;
            bool accepted = _dialogs.PromptNewPassword(
                new NewPasswordPrompt(Strings.NewWorkbook, path, AskCurrentPassword: false, OfferNoPassword: true, Strings.CreateWorkbook),
                async (_, password) =>
                {
                    (created, importError) = await Task.Run(() => CreateWithBundledSiso(path, password));
                    return created.Status == WorkbookCreateStatus.FileExists ? created.Detail : null;
                });
            if (!accepted || created is null)
            {
                return;
            }

            if (created.Status == WorkbookCreateStatus.FolderNotWritable)
            {
                string message = string.Format(CultureInfo.CurrentCulture, Strings.FolderReadOnlyMessage, created.Detail);
                if (_dialogs.Confirm(Strings.FolderReadOnlyTitle, message, Strings.ChooseAnotherFolder, isDanger: false))
                {
                    continue;
                }

                return;
            }

            Attach(created.Session!);
            if (importError is not null)
            {
                _dialogs.ShowMessage(
                    Strings.BundledSisoFailedTitle,
                    string.Format(CultureInfo.CurrentCulture, Strings.BundledSisoFailedMessage, importError));
            }

            return;
        }
    }

    [RelayCommand]
    private async Task OpenWorkbookAsync()
    {
        if (!EndActiveEdit())
        {
            return;
        }

        string? path = _dialogs.ChooseWorkbookToOpen(Session is null ? null : Path.GetDirectoryName(Session.Path));
        if (path is not null)
        {
            await OpenPathAsync(path);
        }
    }

    [RelayCommand(CanExecute = nameof(IsPasswordProtected))]
    private void ChangePassword()
    {
        WorkbookSession session = Session!;
        _dialogs.PromptNewPassword(
            new NewPasswordPrompt(Strings.ChangePassword, session.Path, AskCurrentPassword: true, OfferNoPassword: false, Strings.ChangePassword),
            (current, next) => Task.Run(() => TryChangePassword(() => session.ChangePassword(current!, next!))));
        OnPasswordProtectionChanged();
    }

    [RelayCommand(CanExecute = nameof(IsUnprotected))]
    private void AddPassword()
    {
        WorkbookSession session = Session!;
        _dialogs.PromptNewPassword(
            new NewPasswordPrompt(Strings.AddPassword, session.Path, AskCurrentPassword: false, OfferNoPassword: false, Strings.AddPassword),
            (_, next) => Task.Run(() => TryChangePassword(() =>
            {
                session.AddPassword(next!);
                return true;
            })));
        OnPasswordProtectionChanged();
    }

    [RelayCommand(CanExecute = nameof(IsPasswordProtected))]
    private void RemovePassword()
    {
        WorkbookSession session = Session!;
        string message = string.Format(CultureInfo.CurrentCulture, Strings.RemovePasswordMessage, Path.GetFileName(session.Path));
        _dialogs.PromptPassword(
            new PasswordPrompt(Strings.RemovePasswordTitle, session.Path, message, Strings.RemovePassword, IsDanger: true, AllowOpenAnother: false),
            password => Task.Run(() => TryChangePassword(() => session.RemovePassword(password))));
        OnPasswordProtectionChanged();
    }

    /// <summary>File › Import From SISO-REF-010 XML: shows the SISO Entity List and runs its import there.</summary>
    [RelayCommand(CanExecute = nameof(HasWorkbook))]
    private async Task ImportSisoXmlAsync()
    {
        if (!EndActiveEdit())
        {
            return;
        }

        ActivateTab(ReferenceTabs.Single(t => t.Kind == SheetKind.SisoEntityList));
        await ((SisoListSheetViewModel)ActiveSheet!).ImportXmlCommand.ExecuteAsync(null);
    }

    [RelayCommand(CanExecute = nameof(HasWorkbook))]
    private void CloseWorkbook()
    {
        if (!EndActiveEdit())
        {
            return;
        }

        Session?.Dispose();
        Session = null;
        SystemTabs.Clear();
        ReferenceTabs.Clear();
        ActiveSheet = null;
        ForgetKeptSheets();
        IsProblemsOpen = false;
        _ = RefreshProblemsAsync();
    }

    [RelayCommand]
    private void Exit()
    {
        if (EndActiveEdit()) // shutting down skips the window's Closing, where this happens otherwise
        {
            _dialogs.ExitApplication();
        }
    }

    // ---- Systems and tabs ----

    [RelayCommand(CanExecute = nameof(HasWorkbook))]
    private void AddSystem()
    {
        if (!EndActiveEdit())
        {
            return; // the tabs are rebuilt next: a cell that refused its value would lose it
        }

        Workbook workbook = Session!.Workbook;
        SimulationSystem? added = null;
        bool accepted = _dialogs.PromptText(Strings.NewSystem, Strings.SystemName, Strings.SystemNameHint, string.Empty, Strings.AddSystem, name =>
        {
            try
            {
                added = workbook.AddSystem(name);
                return null;
            }
            catch (DomainRuleException ex)
            {
                return ex.Message;
            }
        });
        if (accepted && added is not null)
        {
            SaveAndRefresh(activateSystemId: added.Id);
        }
    }

    internal void RenameSystem(SheetTabViewModel tab)
    {
        if (Session is not { } session || tab.SystemId is not long systemId || !EndActiveEdit())
        {
            return;
        }

        bool accepted = _dialogs.PromptText(Strings.RenameSystem, Strings.SystemName, Strings.SystemNameHint, tab.Title, Strings.Rename, name =>
        {
            try
            {
                session.Workbook.RenameSystem(systemId, name);
                return null;
            }
            catch (DomainRuleException ex)
            {
                return ex.Message;
            }
        });
        if (accepted)
        {
            SaveAndRefresh(activateSystemId: ActiveSheet?.SystemId);
        }
    }

    internal void DeleteSystem(SheetTabViewModel tab)
    {
        if (Session is not { } session || tab.SystemId is not long systemId || session.Workbook.FindSystem(systemId) is not { } system
            || !EndActiveEdit())
        {
            return;
        }

        Workbook workbook = session.Workbook;
        string message = string.Format(CultureInfo.CurrentCulture, Strings.DeleteSystemMessage, system.Name, CountText.Plural(system.Entities.Count, Strings.CountEntity, Strings.CountEntities))
            + Environment.NewLine + Environment.NewLine + Strings.CannotBeUndone;
        string title = string.Format(CultureInfo.CurrentCulture, Strings.DeleteSystemTitle, system.Name);
        if (!_dialogs.Confirm(title, message, Strings.DeleteSystem, isDanger: true))
        {
            return;
        }

        workbook.RemoveSystem(systemId);
        long? stillActive = ActiveSheet?.SystemId == systemId ? FirstSystemId(workbook) : ActiveSheet?.SystemId;
        SaveAndRefresh(activateSystemId: stillActive);
    }

    /// <summary>Moves the system's tab to <paramref name="target"/>, its position once moved; does nothing when it can't go there or is there already.</summary>
    internal void MoveSystem(SheetTabViewModel tab, int target)
    {
        int current = SystemTabs.IndexOf(tab);
        if (Session is not { } session || current < 0 || target == current || target < 0 || target >= SystemTabs.Count || !EndActiveEdit())
        {
            return;
        }

        session.Workbook.MoveSystem(tab.SystemId!.Value, target);
        SaveSystemOrder(session.Workbook);
    }

    internal void SortSystems(bool descending)
    {
        if (Session is not { } session || !EndActiveEdit())
        {
            return;
        }

        session.Workbook.SortSystems(descending);
        SaveSystemOrder(session.Workbook);
    }

    /// <summary>
    /// Saves the systems' new order and puts the tabs in it. The active sheet stays as it is, with its search and filters,
    /// unless it is SISO Mapping: that has a column per system, in tab order, so it starts afresh.
    /// </summary>
    private void SaveSystemOrder(Workbook workbook)
    {
        TrySave(() => Session!.SaveChanges());
        for (int i = 0; i < workbook.Systems.Count; i++)
        {
            SystemTabs.Move(SystemTabs.IndexOf(SystemTabs.Single(t => t.SystemId == workbook.Systems[i].Id)), i);
        }

        SheetTabViewModel mapping = ReferenceTabs.Single(t => t.Kind == SheetKind.SisoMapping);
        if (_keptSheets.Remove(mapping, out SheetViewModel? kept))
        {
            OpenSheets.Remove(kept);
        }

        if (mapping.IsActive)
        {
            ActivateTab(mapping);
        }
        else if (ActiveSheet is { } sheet)
        {
            sheet.OnSystemsReordered();
            sheet.MarkSynced();
        }

        ScheduleProblemsRefresh();
    }

    /// <summary>
    /// Applies a cell still being edited, as clicking another cell would. False when the cell refused its value: it keeps
    /// the cursor and shows why, and the action asked for (leave the sheet, close, import) should not go ahead and lose it.
    /// </summary>
    public bool EndActiveEdit() => ActiveSheet?.RequestEndEdit() != false;

    /// <summary>A click on a sheet tab: switches unless the current sheet has a cell that refused its value.</summary>
    internal void SelectTab(SheetTabViewModel tab)
    {
        if (EndActiveEdit())
        {
            ActivateTab(tab);
        }
    }

    internal void ActivateTab(SheetTabViewModel tab)
    {
        if (Session is not { } session)
        {
            return;
        }

        if (ActiveSheet is { } left)
        {
            left.RequestEndEdit(); // the sheet being left applies a cell still being edited, rather than dropping it
            left.IsActiveSheet = false;
        }

        foreach (SheetTabViewModel other in SystemTabs.Concat(ReferenceTabs))
        {
            other.IsActive = ReferenceEquals(other, tab);
        }

        SheetViewModel sheet = KeptOrNewSheet(tab, session.Workbook);
        sheet.IsActiveSheet = true;
        ActiveSheet = sheet;
    }

    /// <summary>
    /// The tab's sheet as it was left, caught up with what other sheets changed since; a new sheet on the first visit, or
    /// when the kept one cannot catch up (a system sheet, whose columns may have changed).
    /// </summary>
    private SheetViewModel KeptOrNewSheet(SheetTabViewModel tab, Workbook workbook)
    {
        if (_keptSheets.TryGetValue(tab, out SheetViewModel? kept))
        {
            if (kept.SyncedRevision == workbook.Revision)
            {
                return kept;
            }

            if (kept.TryCatchUp())
            {
                kept.MarkSynced();
                return kept;
            }

            OpenSheets.Remove(kept);
        }

        SheetViewModel sheet = tab.Kind switch
        {
            SheetKind.System => new SystemSheetViewModel(this, workbook.FindSystem(tab.SystemId!.Value)!),
            SheetKind.SisoMapping => new SisoMappingSheetViewModel(this),
            _ => new SisoListSheetViewModel(this),
        };
        sheet.MarkSynced();
        _keptSheets[tab] = sheet;
        OpenSheets.Add(sheet);
        return sheet;
    }

    /// <summary>Lets go of every kept sheet and its view (the tabs are being built again, or the workbook closed).</summary>
    private void ForgetKeptSheets()
    {
        _keptSheets.Clear();
        OpenSheets.Clear();
    }

    // ---- Details pane ----

    [RelayCommand(CanExecute = nameof(HasWorkbook))]
    private void ToggleDetails() => IsDetailsOpen = !IsDetailsOpen;

    /// <summary>The dark colour theme (View › Theme); the app applies it at once and it is remembered.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLightTheme))]
    public partial bool IsDarkTheme { get; set; }

    public bool IsLightTheme => !IsDarkTheme;

    [RelayCommand]
    private void UseLightTheme() => IsDarkTheme = false;

    [RelayCommand]
    private void UseDarkTheme() => IsDarkTheme = true;

    partial void OnIsDarkThemeChanged(bool value) => RememberPreference(() => _settings.RecordDarkTheme(value));

    /// <summary>
    /// Saves a preference (theme, details pane). The change itself has already happened, so a failed save only means
    /// it won't be remembered: the user is told so, and nothing else is undone.
    /// </summary>
    private void RememberPreference(Action save)
    {
        if (_restoringPreferences)
        {
            return;
        }

        try
        {
            save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowMessage(Strings.PreferenceNotSavedTitle, string.Format(CultureInfo.CurrentCulture, Strings.PreferenceNotSavedMessage, ex.Message));
        }
    }

    partial void OnIsDetailsOpenChanged(bool value)
    {
        ShowDetails();
        RememberPreference(() => _settings.RecordDetailsOpen(value));
    }

    partial void OnSessionChanged(WorkbookSession? value)
    {
        if (value is null)
        {
            Details.Show(null, null); // let go of the closed workbook
        }
    }

    partial void OnActiveSheetChanged(SheetViewModel? oldValue, SheetViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnActiveSheetPropertyChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnActiveSheetPropertyChanged;
        }

        ShowDetails();
    }

    private void OnActiveSheetPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SheetViewModel.CurrentSisoType))
        {
            ScheduleDetails();
        }
    }

    /// <summary>The pane follows the selected row; while it is closed nothing is worked out.</summary>
    private void ShowDetails()
    {
        _detailsRefresh?.Cancel();
        if (IsDetailsOpen)
        {
            Details.Show(Session?.Workbook, ActiveSheet?.CurrentSisoType, ActiveSheet?.CurrentSisoEntry, ActiveSheet?.HasCurrentRow == true, ActiveSheet?.IsCurrentRowUnmapped == true);
        }
    }

    /// <summary>Shows the selected row's type once the selection has rested for a moment (and after edits are applied).</summary>
    private void ScheduleDetails()
    {
        if (!IsDetailsOpen)
        {
            return;
        }

        _detailsRefresh?.Cancel();
        _detailsRefresh?.Dispose();
        _detailsRefresh = new CancellationTokenSource();
        _ = ShowDetailsAfterDelayAsync(_detailsRefresh.Token);
    }

    private async Task ShowDetailsAfterDelayAsync(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(s_detailsDelay, cancellation);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        ShowDetails();
    }

    /// <summary>Goes to the entry's row in the SISO Entity List (staying on it, with its search, when it is already open).</summary>
    public void RevealSisoEntry(SisoEntry entry)
    {
        if (!EndActiveEdit())
        {
            return;
        }

        if (ActiveSheet is not SisoListSheetViewModel)
        {
            ActivateTab(ReferenceTabs.Single(t => t.Kind == SheetKind.SisoEntityList));
        }

        ((SisoListSheetViewModel)ActiveSheet!).SelectEntry(entry);
    }

    /// <summary>Goes to the entity's row on its system's sheet (staying on it when it is already open).</summary>
    public void RevealEntity(long systemId, long entityId)
    {
        if (!EndActiveEdit())
        {
            return;
        }

        if (ActiveSheet is not SystemSheetViewModel { SystemId: var current } || current != systemId)
        {
            if (SystemTabs.FirstOrDefault(t => t.SystemId == systemId) is not { } tab)
            {
                return;
            }

            ActivateTab(tab);
        }

        ((SystemSheetViewModel)ActiveSheet!).SelectEntity(entityId);
    }

    public bool CopyText(string text)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            return true;
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            // Another program holds the clipboard; say so rather than pretend it was copied.
            Trace.TraceWarning("Copy to the clipboard failed: {0}", ex.Message);
            _dialogs.ShowMessage(Strings.CopyFailedTitle, Strings.CopyFailedMessage);
            return false;
        }
    }

    /// <summary>
    /// A workbook imported before field names were kept has none: they are read from the bundled SISO-REF-010 file
    /// (Kind, Domain and Country names change rarely) for this session, in the background.
    /// </summary>
    private async Task LoadBundledFieldNamesAsync(WorkbookSession session)
    {
        if (!session.Workbook.SisoFieldNames.IsEmpty || !_bundledSiso.Exists)
        {
            return;
        }

        SisoFieldNames names;
        try
        {
            names = await Task.Run(() =>
            {
                using Stream xml = _bundledSiso.Open();
                return SisoFieldNamesReader.Read(xml, _bundledSiso.FileName);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SisoImportException)
        {
            // Not worth an interruption: the pane then shows the numbers without names, as it does for a file without tables.
            return;
        }

        if (ReferenceEquals(Session, session) && session.Workbook.SisoFieldNames.IsEmpty)
        {
            session.Workbook.SetSisoFieldNames(names);
            if (ActiveSheet is { } sheet)
            {
                // The names label the groups too: a sheet that can catch up does, so a later commit's MarkSynced is true.
                if (sheet.TryCatchUp())
                {
                    sheet.MarkSynced();
                }
                else
                {
                    sheet.RefreshStatuses();
                }
            }

            ShowDetails();
        }
    }

    // ---- Problems panel ----

    [RelayCommand(CanExecute = nameof(HasWorkbook))]
    private void ToggleProblems() => IsProblemsOpen = !IsProblemsOpen;

    internal void GoToProblem(Problem problem)
    {
        SheetTabViewModel? tab = problem.Sheet == SheetKind.System
            ? SystemTabs.FirstOrDefault(t => t.SystemId == problem.SystemId)
            : ReferenceTabs.FirstOrDefault(t => t.Kind == problem.Sheet);
        if (tab is null || Session is null || !EndActiveEdit())
        {
            return;
        }

        ActivateTab(tab);
        ActiveSheet!.SelectCell(problem.RowIndex, problem.Column);
    }

    // ---- Sheet host ----

    Workbook ISheetHost.Workbook => Session!.Workbook;

    IDialogService ISheetHost.Dialogs => _dialogs;

    // Only the active sheet edits; it has applied its own edit to its rows, so it is up to date.
    bool ISheetHost.CommitChanges()
    {
        ActiveSheet?.MarkSynced();
        bool saved = TrySave(() => Session!.SaveChanges());
        ScheduleProblemsRefresh();
        ScheduleDetails(); // after the sheet has applied the edit to its rows
        return saved;
    }

    bool ISheetHost.CommitGroupStates() => TrySave(() => Session!.SaveGroupStates());

    bool ISheetHost.CommitSisoImport()
    {
        ActiveSheet?.MarkSynced();
        bool saved = TrySave(() => Session!.SaveSisoImport());
        OnPropertyChanged(nameof(SisoVersionText));
        ScheduleProblemsRefresh();
        ScheduleDetails();
        return saved;
    }

    Task<T> ISheetHost.RunBusyAsync<T>(string text, Func<T> work) => RunBusyAsync(text, work);

    // ---- Helpers ----

    private bool TrySave(Action save)
    {
        try
        {
            save();
            return true;
        }
        catch (WorkbookStorageException ex)
        {
            _dialogs.ShowMessage(Strings.SaveFailedTitle, ex.Message);
            return false;
        }
    }

    private async Task PromptPasswordAndOpenAsync(string path)
    {
        WorkbookSession? opened = null;
        var prompt = new PasswordPrompt(Strings.EnterPassword, path, string.Empty, Strings.Open, IsDanger: false, AllowOpenAnother: true);
        PasswordPromptResult outcome = _dialogs.PromptPassword(prompt, async password =>
        {
            WorkbookOpenResult result = await Task.Run(() => WorkbookDatabase.Open(path, password));
            opened = result.Session;
            return opened is null ? result.Detail : null;
        });

        if (outcome == PasswordPromptResult.Accepted && opened is not null)
        {
            Attach(opened);
        }
        else if (outcome == PasswordPromptResult.OpenAnother)
        {
            opened?.Dispose();
            await OpenWorkbookAsync();
        }
    }

    private (WorkbookCreateResult Result, string? ImportError) CreateWithBundledSiso(string path, string? password)
    {
        WorkbookCreateResult result = WorkbookDatabase.Create(path, password);
        if (result.Session is not { } session)
        {
            return (result, null);
        }

        try
        {
            using Stream xml = _bundledSiso.Open();
            SisoImportResult import = SisoRef010XmlImporter.Import(xml, _bundledSiso.FileName);
            session.Workbook.ReplaceImported(import.Entries, import.Version);
            session.Workbook.SetSisoFieldNames(import.FieldNames);
            session.SaveSisoImport();
            return (result, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SisoImportException or WorkbookStorageException)
        {
            return (result, ex.Message);
        }
    }

    private void Attach(WorkbookSession session)
    {
        ActiveSheet?.RequestEndEdit(); // into the workbook being closed, before it is
        Session?.Dispose();
        Session = session;
        try
        {
            _settings.RecordOpened(session.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowMessage(Strings.SaveFailedTitle, ex.Message);
        }

        RebuildTabs(activateSystemId: FirstSystemId(session.Workbook));
        _ = RefreshProblemsAsync();
        _ = LoadBundledFieldNamesAsync(session);
    }

    private void SaveAndRefresh(long? activateSystemId)
    {
        TrySave(() => Session!.SaveChanges());
        RebuildTabs(activateSystemId);
        ScheduleProblemsRefresh();
    }

    /// <summary>
    /// System tabs in order, then SISO Mapping and SISO Entity List; activates the given system, else the list. Every
    /// sheet starts afresh: a system was added, renamed or removed, or another workbook opened.
    /// </summary>
    private void RebuildTabs(long? activateSystemId)
    {
        Workbook workbook = Session!.Workbook;
        ForgetKeptSheets();
        SystemTabs.Clear();
        foreach (SimulationSystem system in workbook.Systems)
        {
            SystemTabs.Add(new SheetTabViewModel(this, SheetKind.System, system.Id, system.Name));
        }

        ReferenceTabs.Clear();
        ReferenceTabs.Add(new SheetTabViewModel(this, SheetKind.SisoMapping, null, Strings.SisoMapping));
        ReferenceTabs.Add(new SheetTabViewModel(this, SheetKind.SisoEntityList, null, Strings.SisoEntityList));

        SheetTabViewModel tab = SystemTabs.FirstOrDefault(t => t.SystemId == activateSystemId) ?? ReferenceTabs[1];
        ActivateTab(tab);
    }

    private void ScheduleProblemsRefresh()
    {
        _problemsRefresh?.Cancel();
        _problemsRefresh?.Dispose();
        _problemsRefresh = new CancellationTokenSource();
        _ = RefreshProblemsAfterDelayAsync(_problemsRefresh.Token);
    }

    private async Task RefreshProblemsAfterDelayAsync(CancellationToken cancellation)
    {
        try
        {
            await Task.Delay(s_problemsDelay, cancellation);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await RefreshProblemsAsync();
    }

    private async Task<T> RunBusyAsync<T>(string text, Func<T> work)
    {
        BusyText = text;
        IsBusy = true;
        try
        {
            return await Task.Run(work);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static long? FirstSystemId(Workbook workbook) => workbook.Systems.Count > 0 ? workbook.Systems[0].Id : null;

    private static string? TryChangePassword(Func<bool> change)
    {
        try
        {
            return change() ? null : Strings.WrongCurrentPassword;
        }
        catch (WorkbookStorageException ex)
        {
            return ex.Message;
        }
    }

    private void OnPasswordProtectionChanged()
    {
        OnPropertyChanged(nameof(IsPasswordProtected));
        OnPropertyChanged(nameof(IsUnprotected));
        ChangePasswordCommand.NotifyCanExecuteChanged();
        AddPasswordCommand.NotifyCanExecuteChanged();
        RemovePasswordCommand.NotifyCanExecuteChanged();
    }
}
