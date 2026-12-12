using SisoEntityMapper.App.Services;

namespace SisoEntityMapper.App.Tests;

/// <summary>Scripted answers for each dialog; records what was shown.</summary>
internal sealed class FakeDialogService : IDialogService
{
    public Queue<string?> NewWorkbookPaths { get; } = new();

    public Queue<string?> OpenPaths { get; } = new();

    /// <summary>Files chosen in Open dialogs (CSV, XML), in order.</summary>
    public Queue<string?> FilesToOpen { get; } = new();

    /// <summary>Files chosen in Save dialogs (CSV exports), in order.</summary>
    public Queue<string?> FilesToSave { get; } = new();

    /// <summary>Passwords typed into the password dialog, in order; the dialog closes once one is accepted.</summary>
    public Queue<string> Passwords { get; } = new();

    /// <summary>(current, new) typed into the set-password dialog, in order.</summary>
    public Queue<(string? Current, string? New)> NewPasswords { get; } = new();

    /// <summary>Names typed into the text prompt, in order; the prompt closes once one is accepted.</summary>
    public Queue<string> Texts { get; } = new();

    /// <summary>(fields, name) typed into Add Custom Entity, in order; the dialog closes once one is accepted.</summary>
    public Queue<(string[] Fields, string Name)> CustomEntities { get; } = new();

    /// <summary>The fields each Add Custom Entity dialog started with.</summary>
    public List<IReadOnlyList<string>> CustomEntityStarts { get; } = [];

    public List<string> CustomEntityErrors { get; } = [];

    public Queue<bool> Confirmations { get; } = new();

    public List<string> PasswordPromptTitles { get; } = [];

    public List<string> PasswordErrors { get; } = [];

    public List<string> TextErrors { get; } = [];

    public List<(string Title, string Message)> Messages { get; } = [];

    public List<(string Title, string Message, bool IsDanger)> ConfirmRequests { get; } = [];

    public string? ChooseNewWorkbookPath(string initialFolder, string fileName) => NewWorkbookPaths.Dequeue();

    public string? ChooseWorkbookToOpen(string? initialFolder) => OpenPaths.Dequeue();

    public string? ChooseFileToOpen(string title, string filter) => FilesToOpen.Dequeue();

    public string? ChooseFileToSave(string title, string filter, string fileName) => FilesToSave.Dequeue();

    public PasswordPromptResult PromptPassword(PasswordPrompt prompt, Func<string, Task<string?>> attempt)
    {
        PasswordPromptTitles.Add(prompt.Title);
        while (Passwords.TryDequeue(out string? password))
        {
            string? error = attempt(password).GetAwaiter().GetResult();
            if (error is null)
            {
                return PasswordPromptResult.Accepted;
            }

            PasswordErrors.Add(error);
        }

        return PasswordPromptResult.Cancelled;
    }

    public bool PromptNewPassword(NewPasswordPrompt prompt, Func<string?, string?, Task<string?>> attempt)
    {
        while (NewPasswords.TryDequeue(out (string? Current, string? New) typed))
        {
            string? error = attempt(typed.Current, typed.New).GetAwaiter().GetResult();
            if (error is null)
            {
                return true;
            }

            PasswordErrors.Add(error);
        }

        return false;
    }

    public bool PromptText(string title, string label, string hint, string initialText, string confirmText, Func<string, string?> apply)
    {
        while (Texts.TryDequeue(out string? text))
        {
            string? error = apply(text);
            if (error is null)
            {
                return true;
            }

            TextErrors.Add(error);
        }

        return false;
    }

    public bool PromptCustomEntity(IReadOnlyList<string> initialFields, string hint, Func<IReadOnlyList<string>, string, string?> apply)
    {
        CustomEntityStarts.Add(initialFields);
        while (CustomEntities.TryDequeue(out (string[] Fields, string Name) typed))
        {
            string? error = apply(typed.Fields, typed.Name);
            if (error is null)
            {
                return true;
            }

            CustomEntityErrors.Add(error);
        }

        return false;
    }

    public bool Confirm(string title, string message, string confirmText, bool isDanger)
    {
        ConfirmRequests.Add((title, message, isDanger));
        return Confirmations.Dequeue();
    }

    public void ShowMessage(string title, string message) => Messages.Add((title, message));

    public void ExitApplication()
    {
    }
}
