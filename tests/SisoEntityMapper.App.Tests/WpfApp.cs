using System.Windows.Threading;

namespace SisoEntityMapper.App.Tests;

/// <summary>
/// The app (styles and resources) on one STA thread for every test that needs real WPF: a process allows only one
/// Application. Tests run their WPF work on that thread with <see cref="Run"/>.
/// </summary>
public sealed class WpfApp : IDisposable
{
    private readonly Thread _thread;
    private readonly Dispatcher _dispatcher;

    public WpfApp()
    {
        Dispatcher? dispatcher = null;
        Exception? failure = null;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            try
            {
                var app = new App { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown }; // tests close their windows
                app.InitializeComponent();
                RemoveStartup(app);
                dispatcher = Dispatcher.CurrentDispatcher;
            }
            catch (Exception ex)
            {
                failure = ex;
            }

            ready.Set();
            if (failure is null)
            {
                Dispatcher.Run();
            }
        })
        {
            IsBackground = true,
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
        _dispatcher = dispatcher ?? throw new InvalidOperationException("The app did not start.", failure);
    }

    /// <summary>Runs <paramref name="work"/> on the app's thread; its exceptions are rethrown here.</summary>
    public void Run(Action work) => _dispatcher.Invoke(work);

    /// <summary>
    /// On the app's thread: lets queued work down to Background priority run (layout, the grid's deferred commits), as
    /// the message loop would. Runs a nested frame that ends after that work, since a test is itself a dispatcher call.
    /// </summary>
    public static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    /// <summary>
    /// Takes off the app's own startup, which WPF runs as soon as the dispatcher does: it would open the last workbook of
    /// whoever runs the tests, and upgrade that file to the version being tested.
    /// </summary>
    private static void RemoveStartup(App app) =>
        app.Startup -= (System.Windows.StartupEventHandler)Delegate.CreateDelegate(typeof(System.Windows.StartupEventHandler), app, "OnStartup");

    public void Dispose()
    {
        _dispatcher.InvokeShutdown();
        _thread.Join();
    }
}

[CollectionDefinition(Name)]
public sealed class WpfTestGroup : ICollectionFixture<WpfApp>
{
    public const string Name = "WPF";
}
