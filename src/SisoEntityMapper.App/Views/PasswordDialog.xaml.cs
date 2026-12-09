using System.IO;
using System.Windows;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.Services;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Enter Password (open) or Remove Password (red confirmation). Code-behind by design: a PasswordBox cannot be
/// bound, so its text goes straight to the attempt callback and the box is cleared at once.
/// </summary>
public partial class PasswordDialog : Window
{
    private readonly Func<string, Task<string?>> _attempt;

    public PasswordDialog(PasswordPrompt prompt, Func<string, Task<string?>> attempt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        _attempt = attempt;
        InitializeComponent();
        Title = prompt.Title;
        TitleText.Text = prompt.Title;
        MessageText.Text = prompt.Message;
        MessageText.Visibility = prompt.Message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        FileNameText.Text = Path.GetFileName(prompt.FilePath);
        FilePathText.Text = prompt.FilePath;
        PasswordLabel.Content = prompt.IsDanger ? Strings.CurrentPassword : Strings.Password;
        ConfirmButton.Content = prompt.ConfirmText;
        ConfirmButton.Style = (Style)FindResource(prompt.IsDanger ? "DangerButton" : "PrimaryButton");
        ConfirmButton.IsDefault = !prompt.IsDanger;
        OpenAnotherButton.Visibility = prompt.AllowOpenAnother ? Visibility.Visible : Visibility.Collapsed;
    }

    public PasswordPromptResult Result { get; private set; } = PasswordPromptResult.Cancelled;

    private async void OnConfirm(object sender, RoutedEventArgs e)
    {
        string password = PasswordInput.Password;
        PasswordInput.Clear();
        SetBusy(true);
        string? error = await _attempt(password);
        SetBusy(false);
        if (error is null)
        {
            Result = PasswordPromptResult.Accepted;
            DialogResult = true;
            return;
        }

        ErrorText.Text = error;
        ErrorText.Visibility = Visibility.Visible;
        PasswordInput.Focus();
    }

    private void OnOpenAnother(object sender, RoutedEventArgs e)
    {
        PasswordInput.Clear();
        Result = PasswordPromptResult.OpenAnother;
        DialogResult = false;
    }

    private void SetBusy(bool busy)
    {
        IsEnabled = !busy;
        BusyText.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }
}
