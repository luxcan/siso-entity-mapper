using System.Windows;
using SisoEntityMapper.App.Resources;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// A message (OK only) or a confirmation. A dangerous confirmation has a red button and Cancel as the default,
/// so Enter never deletes anything by accident.
/// </summary>
public partial class MessageDialog : Window
{
    public MessageDialog(string title, string message, string? confirmText, bool isDanger)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        MessageScroller.MaxHeight = Math.Clamp(SystemParameters.WorkArea.Height - 260, 120, 420);
        if (confirmText is null)
        {
            ConfirmButton.Content = Strings.Ok;
            ConfirmButton.Style = (Style)FindResource("PrimaryButton");
            ConfirmButton.IsDefault = true;
            CancelButton.Visibility = Visibility.Collapsed;
            return;
        }

        ConfirmButton.Content = confirmText;
        ConfirmButton.Style = (Style)FindResource(isDanger ? "DangerButton" : "PrimaryButton");
        ConfirmButton.IsDefault = !isDanger;
        if (isDanger)
        {
            CancelButton.IsDefault = true;
            CancelButton.Style = (Style)FindResource("PrimaryButton");
            Loaded += (_, _) => CancelButton.Focus();
        }
    }

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
