using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using SisoEntityMapper.App.Resources;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;

namespace SisoEntityMapper.App.Views;

/// <summary>
/// Help › About, as in PDF Tool: names the build and says where a newer one is published. The app never goes online:
/// every link and the releases button hand an address to the browser, and Copy Link puts it on the clipboard.
/// </summary>
public partial class AboutDialog : Window
{
    /// <summary>How long Copy Link confirms itself before offering the copy again.</summary>
    private readonly DispatcherTimer _copyConfirmation = new() { Interval = TimeSpan.FromSeconds(2) };

    public AboutDialog()
    {
        InitializeComponent();
        DataContext = AboutInfo.Current;
        AppIcon.Source = LoadLargestIconFrame();
        AddHandler(Hyperlink.RequestNavigateEvent, new RequestNavigateEventHandler(OnLinkRequested)); // every link in the window
        _copyConfirmation.Tick += OnCopyConfirmationElapsed;
    }

    private static AboutInfo About => AboutInfo.Current;

    // An Image given the .ico itself shows its first frame, the 16-pixel one, stretched and blurry.
    private static BitmapFrame LoadLargestIconFrame()
    {
        var icon = new Uri("pack://application:,,,/SisoEntityMapper;component/Assets/AppIcon.ico");
        return BitmapDecoder.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.MaxBy(frame => frame.PixelWidth)!;
    }

    protected override void OnClosed(EventArgs e)
    {
        _copyConfirmation.Stop();
        base.OnClosed(e);
    }

    private void OnLinkRequested(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        Open(e.Uri.AbsoluteUri);
    }

    private void OnReleasesRequested(object sender, RoutedEventArgs e) => Open(About.ReleasesUrl);

    // The licence texts are inside the exe (the release is one file), so they are shown here rather than opened.
    private void OnNoticesRequested(object sender, RoutedEventArgs e)
    {
        string notices;
        try
        {
            notices = ThirdPartyNotices.Read();
        }
        catch (FileNotFoundException ex)
        {
            ShowOpenFailed(ex.FileName ?? ThirdPartyNotices.NoticesResource, ex.Message);
            return;
        }

        new NoticesDialog(notices) { Owner = this }.ShowDialog();
    }

    // For a computer where this window is open but a browser is not: the address on the clipboard.
    private void OnCopyLinkRequested(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(About.ReleasesUrl);
            CopyLinkButton.Content = Strings.AboutCopied;
        }
        catch (ExternalException)
        {
            CopyLinkButton.Content = Strings.AboutCopyFailed; // another program holds the clipboard
        }

        _copyConfirmation.Stop();
        _copyConfirmation.Start();
    }

    private void OnCopyConfirmationElapsed(object? sender, EventArgs e)
    {
        _copyConfirmation.Stop();
        CopyLinkButton.Content = Strings.AboutCopyLink;
    }

    // UseShellExecute hands the address to the browser (or the file to its program) rather than running it.
    private void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            ShowOpenFailed(target, ex.Message);
        }
    }

    private void ShowOpenFailed(string what, string reason)
    {
        string message = string.Format(CultureInfo.CurrentCulture, Strings.OpenFailedMessage, what, reason);
        new MessageDialog(Strings.OpenFailedTitle, message, confirmText: null, isDanger: false) { Owner = this }.ShowDialog();
    }
}
