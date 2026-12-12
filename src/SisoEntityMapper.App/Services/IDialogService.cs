namespace SisoEntityMapper.App.Services;

/// <summary>
/// Every dialog the shell shows. Passwords never come back from these methods: the dialog hands each one straight
/// to the <c>attempt</c> callback (which opens or changes the workbook) and then clears its password box.
/// An attempt returns null on success (the dialog closes) or the error to show (the dialog stays open).
/// </summary>
public interface IDialogService
{
    string? ChooseNewWorkbookPath(string initialFolder, string fileName);

    string? ChooseWorkbookToOpen(string? initialFolder);

    /// <summary>An Open dialog for an existing file; <paramref name="filter"/> uses the "Name|*.ext" format.</summary>
    string? ChooseFileToOpen(string title, string filter);

    /// <summary>A Save dialog that asks before overwriting.</summary>
    string? ChooseFileToSave(string title, string filter, string fileName);

    PasswordPromptResult PromptPassword(PasswordPrompt prompt, Func<string, Task<string?>> attempt);

    /// <summary>The attempt gets (current password or null, new password or null for "No Password").</summary>
    bool PromptNewPassword(NewPasswordPrompt prompt, Func<string?, string?, Task<string?>> attempt);

    /// <summary>Asks for a name; <paramref name="apply"/> returns null when it was accepted, else the error to show.</summary>
    bool PromptText(string title, string label, string hint, string initialText, string confirmText, Func<string, string?> apply);

    bool Confirm(string title, string message, string confirmText, bool isDanger);

    /// <summary>The Export dialog of a system sheet; true when the user chose Export (the choices are in the view model).</summary>
    bool ShowExport(ViewModels.ExportDialogViewModel dialog);

    /// <summary>The Export Mapping dialog; true when the user chose Export.</summary>
    bool ShowMappingExport(ViewModels.MappingExportDialogViewModel dialog);

    void ShowMessage(string title, string message);

    void ExitApplication();
}
