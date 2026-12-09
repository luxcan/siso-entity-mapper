using System.Windows;

namespace SisoEntityMapper.App.Views;

/// <summary>Asks for one line of text (a system name). The apply callback returns an error to show, or null to close.</summary>
public partial class TextPromptDialog : Window
{
    private readonly Func<string, string?> _apply;

    public TextPromptDialog(string title, string label, string hint, string initialText, string confirmText, Func<string, string?> apply)
    {
        _apply = apply;
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        InputLabel.Content = label;
        HintText.Text = hint;
        Input.Text = initialText;
        Input.SelectAll();
        ConfirmButton.Content = confirmText;
    }

    private void OnConfirm(object sender, RoutedEventArgs e)
    {
        string? error = _apply(Input.Text);
        if (error is null)
        {
            DialogResult = true;
            return;
        }

        ErrorText.Text = error;
        ErrorText.Visibility = Visibility.Visible;
        Input.Focus();
        Input.SelectAll();
    }
}
