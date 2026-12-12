using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace SisoEntityMapper.App.Services;

/// <summary>
/// Switches the app between the light and dark colour themes: swaps the first merged dictionary (Themes/Light.xaml or
/// Themes/Dark.xaml; every brush is a DynamicResource, so open windows recolour at once) and matches each window's
/// title bar.
/// </summary>
public static class ThemeResources
{
    private const int UseImmersiveDarkMode = 20; // DWMWA_USE_IMMERSIVE_DARK_MODE, Windows 10 20H1 and later
    private static bool s_isDark;
    private static bool s_handlerAdded;

    public static void Apply(bool isDark)
    {
        Application app = Application.Current ?? throw new InvalidOperationException("The theme needs the WPF application.");
        if (!s_handlerAdded)
        {
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) => MatchTitleBar((Window)sender)));
            s_handlerAdded = true;
        }

        s_isDark = isDark;
        app.Resources.MergedDictionaries[0] = new ResourceDictionary
        {
            // The full pack address names this assembly, so it also resolves when another program hosts the app (tests).
            Source = new Uri($"pack://application:,,,/SisoEntityMapper;component/Themes/{(isDark ? "Dark" : "Light")}.xaml", UriKind.Absolute),
        };
        foreach (Window window in app.Windows)
        {
            MatchTitleBar(window);
        }
    }

    /// <summary>A dark title bar in the dark theme. Older Windows without the setting keep the default; nothing else changes.</summary>
    private static void MatchTitleBar(Window window)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        int value = s_isDark ? 1 : 0;
        _ = DwmSetWindowAttribute(handle, UseImmersiveDarkMode, ref value, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
