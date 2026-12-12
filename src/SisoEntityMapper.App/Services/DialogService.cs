using System.IO;
using System.Windows;
using Microsoft.Win32;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.Views;

namespace SisoEntityMapper.App.Services;

/// <summary>The WPF dialogs, each owned by the main window.</summary>
public sealed class DialogService : IDialogService
{
    public string? ChooseNewWorkbookPath(string initialFolder, string fileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = Strings.NewWorkbook,
            Filter = Strings.WorkbookFileFilter,
            DefaultExt = ".db",
            AddExtension = true,
            OverwritePrompt = false,
            InitialDirectory = initialFolder,
            FileName = fileName,
        };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string? ChooseWorkbookToOpen(string? initialFolder)
    {
        var dialog = new OpenFileDialog
        {
            Title = Strings.StartOpenWorkbook,
            Filter = Strings.WorkbookFileFilter,
            CheckFileExists = true,
            InitialDirectory = initialFolder is not null && Directory.Exists(initialFolder) ? initialFolder : string.Empty,
        };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string? ChooseFileToOpen(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public string? ChooseFileToSave(string title, string filter, string fileName)
    {
        var dialog = new SaveFileDialog { Title = title, Filter = filter, FileName = fileName, AddExtension = true, OverwritePrompt = true };
        return dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
    }

    public PasswordPromptResult PromptPassword(PasswordPrompt prompt, Func<string, Task<string?>> attempt)
    {
        var dialog = new PasswordDialog(prompt, attempt) { Owner = Owner };
        dialog.ShowDialog();
        return dialog.Result;
    }

    public bool PromptNewPassword(NewPasswordPrompt prompt, Func<string?, string?, Task<string?>> attempt) =>
        new NewPasswordDialog(prompt, attempt) { Owner = Owner }.ShowDialog() == true;

    public bool PromptText(string title, string label, string hint, string initialText, string confirmText, Func<string, string?> apply) =>
        new TextPromptDialog(title, label, hint, initialText, confirmText, apply) { Owner = Owner }.ShowDialog() == true;

    public bool Confirm(string title, string message, string confirmText, bool isDanger) =>
        new MessageDialog(title, message, confirmText, isDanger) { Owner = Owner }.ShowDialog() == true;

    public bool ShowExport(ViewModels.ExportDialogViewModel dialog) =>
        new ExportDialog(dialog) { Owner = Owner }.ShowDialog() == true;

    public bool ShowMappingExport(ViewModels.MappingExportDialogViewModel dialog) =>
        new MappingExportDialog(dialog) { Owner = Owner }.ShowDialog() == true;

    public void ShowMessage(string title, string message) =>
        new MessageDialog(title, message, confirmText: null, isDanger: false) { Owner = Owner }.ShowDialog();

    public void ExitApplication() => Application.Current.Shutdown();

    private static Window? Owner => Application.Current.MainWindow is { IsLoaded: true } window ? window : null;
}
