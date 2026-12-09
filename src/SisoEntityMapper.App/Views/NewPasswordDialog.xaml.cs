using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.Infrastructure.Storage;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// New Workbook (with or without a password), Add Password and Change Password. Code-behind by design:
/// PasswordBox text goes straight to the attempt callback and every box is cleared at once.
/// </summary>
public partial class NewPasswordDialog : Window
{
    private readonly NewPasswordPrompt _prompt;
    private readonly Func<string?, string?, Task<string?>> _attempt;

    public NewPasswordDialog(NewPasswordPrompt prompt, Func<string?, string?, Task<string?>> attempt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        _prompt = prompt;
        _attempt = attempt;
        InitializeComponent();
        Title = prompt.Title;
        TitleText.Text = prompt.Title;
        FileNameText.Text = Path.GetFileName(prompt.FilePath);
        FilePathText.Text = prompt.FilePath;
        ProtectionGroup.Visibility = prompt.OfferNoPassword ? Visibility.Visible : Visibility.Collapsed;
        CurrentPanel.Visibility = prompt.AskCurrentPassword ? Visibility.Visible : Visibility.Collapsed;
        NewLabel.Content = prompt.AskCurrentPassword ? Strings.NewPassword : Strings.Password;
        ConfirmLabel.Content = prompt.AskCurrentPassword ? Strings.ConfirmNewPassword : Strings.ConfirmPassword;
        WarningText.Text = prompt.AskCurrentPassword ? Strings.RekeyNote : Strings.LostPasswordWarning;
        ConfirmButton.Content = prompt.ConfirmText;
        Loaded += (_, _) => (prompt.AskCurrentPassword ? CurrentInput : NewInput).Focus();
        UpdateHints();
    }

    private bool Protect => ProtectOption.IsChecked == true;

    private void OnProtectionChanged(object sender, RoutedEventArgs e)
    {
        if (PasswordFields is not null)
        {
            PasswordFields.Visibility = Protect ? Visibility.Visible : Visibility.Collapsed;
            UpdateHints();
        }
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e) => UpdateHints();

    private void UpdateHints()
    {
        bool longEnough = PasswordPolicy.IsAcceptable(NewInput.Password);
        bool matches = NewInput.Password == ConfirmInput.Password;
        LengthHint.Text = string.Format(CultureInfo.CurrentCulture, Strings.AtLeastCharacters, PasswordPolicy.MinimumLength);
        LengthHint.Foreground = longEnough ? (Brush)FindResource("OkTextBrush") : (Brush)FindResource("SecondaryTextBrush");
        MatchHint.Text = ConfirmInput.Password.Length == 0 ? string.Empty : matches ? Strings.PasswordsMatch : Strings.PasswordsDoNotMatch;
        MatchHint.Foreground = matches ? (Brush)FindResource("OkTextBrush") : (Brush)FindResource("ErrorTextBrush");
        ConfirmButton.IsEnabled = !Protect || (longEnough && matches && (!_prompt.AskCurrentPassword || CurrentInput.Password.Length > 0));
    }

    private async void OnConfirm(object sender, RoutedEventArgs e)
    {
        string? current = _prompt.AskCurrentPassword ? CurrentInput.Password : null;
        string? password = Protect ? NewInput.Password : null;
        CurrentInput.Clear();
        NewInput.Clear();
        ConfirmInput.Clear();
        IsEnabled = false;
        BusyText.Visibility = Visibility.Visible;
        string? error = await _attempt(current, password);
        IsEnabled = true;
        BusyText.Visibility = Visibility.Collapsed;
        if (error is null)
        {
            DialogResult = true;
            return;
        }

        ErrorText.Text = error;
        ErrorText.Visibility = Visibility.Visible;
        UpdateHints();
    }
}
