using System.Windows;

namespace SisoEntityMapper.App.Views;

/// <summary>Third-Party Notices: the licence texts embedded in the exe, shown read-only.</summary>
public partial class NoticesDialog : Window
{
    public NoticesDialog(string notices)
    {
        ArgumentNullException.ThrowIfNull(notices);
        InitializeComponent();
        NoticesText.Text = notices;
    }
}
