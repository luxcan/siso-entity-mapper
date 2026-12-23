using System.Diagnostics;
using System.Windows.Threading;
using SisoEntityMapper.App.Services;
using SisoEntityMapper.App.ViewModels;
using SisoEntityMapper.Infrastructure.Settings;
using SisoEntityMapper.Infrastructure.Storage;
using Xunit.Abstractions;

namespace SisoEntityMapper.App.Tests;

// Profiling harness (skipped in normal runs): opens a COPY of the user's workbook in the real main window and times each stage.
[Collection(WpfTestGroup.Name)]
public class LoadProfile(WpfApp app, ITestOutputHelper output)
{
    /// <summary>The workbook to profile (a copy is opened, never the file itself): set SISO_PROFILE_DB.</summary>
    private static string Source => Environment.GetEnvironmentVariable("SISO_PROFILE_DB") ?? string.Empty;

    [Fact(Skip = "Profiling harness: remove Skip, set SISO_PROFILE_DB to a workbook, run in Release; results in %TEMP%.")]
    public void Profile() => app.Run(() =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "siso-profile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string copy = Path.Combine(folder, "Profile.db");
        File.Copy(Source, copy);
        var log = new List<string>();
        void Note(string what, long ms) { log.Add($"{what,-48} {ms,7} ms   {GC.GetTotalMemory(false) / 1_048_576,5} MB"); }
        var watch = Stopwatch.StartNew();

        // 1. Database only (decrypt + load), twice: cold then warm.
        for (int i = 0; i < 2; i++)
        {
            watch.Restart();
            WorkbookOpenResult raw = WorkbookDatabase.Open(copy);
            Note($"db open+load #{i + 1} ({raw.Status})", watch.ElapsedMilliseconds);
            if (raw.Session is { } s)
            {
                log.Add($"   systems {s.Workbook.Systems.Count}, entities {s.Workbook.Systems.Sum(x => x.Entities.Count)}, siso list {s.Workbook.SisoList.Count}, custom cols {s.Workbook.Systems.Sum(x => x.CustomColumns.Count)}");
                s.Dispose();
            }
        }

        // 2. The real shell and window, as App.OnStartup builds them.
        var settings = new AppSettingsStore(Path.Combine(folder, "settings.json"));
        using var shell = new MainViewModel(new FakeDialogService(), settings, BundledSisoList.Embedded(), folder);
        var window = new MainWindow { DataContext = shell, Left = -10000, Top = -10000, Width = 1400, Height = 850, ShowActivated = false, ShowInTaskbar = false };
        watch.Restart();
        window.Show();
        WpfApp.Pump();
        Note("empty window shown", watch.ElapsedMilliseconds);

        watch.Restart();
        Task open = shell.OpenPathAsync(copy);
        while (!open.IsCompleted)
        {
            WpfApp.Pump();
        }

        open.GetAwaiter().GetResult();
        Note("OpenPathAsync done (db + first tab VM)", watch.ElapsedMilliseconds);
        watch.Restart();
        WpfApp.Pump();
        Note("first tab drawn", watch.ElapsedMilliseconds);
        log.Add($"   active: {shell.ActiveSheet?.GetType().Name}");
        log.Add("   UI stalls in the 8 s after opening: " + Stalls(8));

        // 3. Each tab: view model built (ActivateTab) then drawn, twice.
        List<SheetTabViewModel> tabs = [.. shell.SystemTabs, .. shell.ReferenceTabs];
        for (int round = 1; round <= 2; round++)
        {
            foreach (SheetTabViewModel tab in tabs)
            {
                watch.Restart();
                shell.ActivateTab(tab);
                long built = watch.ElapsedMilliseconds;
                watch.Restart();
                WpfApp.Pump();
                Note($"r{round} {tab.Title,-22} vm {built,5} ms, draw", watch.ElapsedMilliseconds);
            }
        }

        log.Add("   UI stalls in the 4 s after the switches: " + Stalls(4));
        window.Close();
        output.WriteLine(string.Join(Environment.NewLine, log));
        File.WriteAllLines(Path.Combine(Path.GetTempPath(), "siso-profile.txt"), log);
        try { Directory.Delete(folder, true); } catch (IOException) { }
    });

    /// <summary>Pings the UI thread every 50 ms for a while and lists any ping that waited over 100 ms.</summary>
    private static string Stalls(int seconds)
    {
        var stalls = new List<long>();
        var end = Stopwatch.StartNew();
        while (end.Elapsed < TimeSpan.FromSeconds(seconds))
        {
            var ping = Stopwatch.StartNew();
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Input, () => frame.Continue = false);
            Dispatcher.PushFrame(frame);
            if (ping.ElapsedMilliseconds > 100)
            {
                stalls.Add(ping.ElapsedMilliseconds);
            }

            Thread.Sleep(50);
        }

        return stalls.Count == 0 ? "none" : string.Join(", ", stalls) + " ms";
    }
}
