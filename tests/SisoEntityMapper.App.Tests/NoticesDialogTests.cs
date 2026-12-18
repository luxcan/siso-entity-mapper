using System.Windows;
using System.Windows.Controls;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.Views;

namespace SisoEntityMapper.App.Tests;

/// <summary>Third-Party Notices in a real window: the text fills it from the top, not one centred line.</summary>
[Collection(WpfTestGroup.Name)]
public class NoticesDialogTests(WpfApp app)
{
    [Fact]
    public void TheNoticesFillTheWindow() => app.Run(() =>
    {
        var dialog = new NoticesDialog(ThirdPartyNotices.Read()) { Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        dialog.Show();
        WpfApp.Pump();
        var text = (TextBox)dialog.FindName("NoticesText");

        Assert.True(text.ActualHeight > dialog.ActualHeight / 2, $"The notices box is {text.ActualHeight} px high in a {dialog.ActualHeight} px window.");
        Assert.Equal(VerticalAlignment.Top, text.VerticalContentAlignment);
        dialog.Close();
    });
}
