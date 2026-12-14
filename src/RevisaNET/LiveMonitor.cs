// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Diagnostics;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace RevisaNET;

public static class LiveMonitor
{
    public static async Task<SessionResult> RunAsync(ApplicationOptions options, bool fromMenu)
    {
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += cancel;
        try
        {
            var inspector = new ProcessInspector();
            if (options.Inventory) return new(await MonitorApplication.InventoryAsync(options, inspector, stop.Token));
            if (!options.Demo && !MonitorApplication.IsAdministrator())
            { AnsiConsole.MarkupLine(T("monitor.admin")); return new(1); }
            await using var security = new SecurityCheckerService(resolveDns: !options.Demo && options.Dns);
            using var monitor = options.Demo ? null : new NetworkMonitorService(inspector);
            var renderer = new ConsoleRenderer(security, options.Demo, options.ShowAll, options.ProcessId, options.Dense,
                options.GroupByName, options.ShowIdle);
            if (options.ProcessId is { } pid && !options.Demo && options.Samples != 1)
                await MonitorApplication.PrintDetailsAsync(inspector, pid, stop.Token);
            var identity = new ProcessIdentityResolver();
            var accumulation = new AccumulationSession(identity.Resolve, options.Demo, options.AccumulationLimit);
            var demoClock = Stopwatch.StartNew();
            int tick = 0;
            NetworkSnapshot Sample()
            {
                if (monitor?.CaptureFailure is { } failure) throw new InvalidOperationException(T("monitor.interrupted", failure));
                NetworkSnapshot snapshot;
                if (options.Demo)
                {
                    var elapsed = demoClock.Elapsed;
                    demoClock.Restart();
                    snapshot = DemoData.Create(tick++) with { Interval = elapsed };
                    snapshot = snapshot with { Processes = snapshot.Processes.Select(p => p with
                    {
                        IntervalDownloadBytes = (long)Math.Round(p.DownloadBytesPerSecond * elapsed.TotalSeconds),
                        IntervalUploadBytes = (long)Math.Round(p.UploadBytesPerSecond * elapsed.TotalSeconds)
                    }).ToArray() };
                }
                else snapshot = monitor!.Sample();
                if (!options.Demo && security.Warning is { } warning)
                    snapshot = snapshot with { Warning = string.Join(" · ", new[] { snapshot.Warning, warning }.OfType<string>()) };
                return snapshot;
            }
            var sampling = new MonitoringSession(Sample, accumulation, options.Samples);
            bool leave = false, paused = false, accumulatedView = false;
            int accumulatedPage = 0;
            bool keyboard = !Console.IsInputRedirected && !Console.IsOutputRedirected;
            MonitoringFrame? frozen = null;
            AccumulationReport? exportPending = null;
            IRenderable View(MonitoringFrame frame)
            {
                if (accumulatedView && keyboard)
                    accumulatedPage = Math.Clamp(accumulatedPage, 0,
                        AccumulationRenderer.GetPageCount(frame.Accumulation, AnsiConsole.Profile.Width, Console.WindowHeight) - 1);
                var main = accumulatedView && frame.Accumulation.StartedAt is not null
                    ? AccumulationRenderer.Render(frame.Accumulation, paused, accumulatedPage, keyboard ? Console.WindowHeight : null)
                    : renderer.Render(frame.Snapshot, frame.Statistics, paused,
                        keyboard ? Math.Max(12, Console.WindowHeight - (options.ProcessId is null ? 1 : 0)) : null);
                return options.ProcessId is null && !accumulatedView
                    ? new Rows(main, new Text(T(frame.State == AccumulationState.Running ? "acc.runningToolbar"
                        : frame.State == AccumulationState.Stopped ? "acc.stoppedToolbar" : "acc.toolbar"), new Style(Color.Cyan1))) : main;
            }
            try
            {
                async Task DisplayAsync(LiveDisplayContext? display)
                {
                    long drawn = -1;
                    bool redraw = true;
                    while (!leave && !stop.IsCancellationRequested)
                    {
                        if (sampling.Current is { } latest)
                        {
                            MonitorApplication.Remember(latest, options);
                            if (!paused || frozen is null) frozen = latest;
                            if (frozen is not null && (redraw || (!paused && drawn != latest.Sequence)))
                            {
                                var view = View(frozen);
                                if (display is null) AnsiConsole.Write(view);
                                else { display.UpdateTarget(view); display.Refresh(); }
                                drawn = latest.Sequence; redraw = false;
                            }
                        }
                        if (sampling.Completion.IsCompleted) { await sampling.Completion; return; }
                        if (keyboard)
                        {
                            while (Console.KeyAvailable)
                            {
                                var key = Console.ReadKey(true).Key;
                                if (key is ConsoleKey.M or ConsoleKey.Q or ConsoleKey.Escape) { leave = true; return; }
                                if (key == ConsoleKey.P) { paused = !paused; redraw = true; }
                                if (key is ConsoleKey.N or ConsoleKey.B)
                                {
                                    int delta = key == ConsoleKey.N ? 1 : -1;
                                    if (accumulatedView && frozen is not null)
                                        accumulatedPage = Math.Clamp(accumulatedPage + delta, 0,
                                            AccumulationRenderer.GetPageCount(frozen.Accumulation, AnsiConsole.Profile.Width, Console.WindowHeight) - 1);
                                    else renderer.ChangePage(delta);
                                    redraw = true;
                                }
                                if (key == ConsoleKey.V && sampling.Current?.Accumulation.StartedAt is not null)
                                { accumulatedView = !accumulatedView; redraw = true; }
                                if (key == ConsoleKey.A && options.ProcessId is null && sampling.Current?.State != AccumulationState.Running)
                                {
                                    await sampling.StartAccumulationAsync();
                                    accumulatedView = true; accumulatedPage = 0; paused = false; redraw = true;
                                }
                                if (key == ConsoleKey.S && options.ProcessId is null && sampling.Current?.State == AccumulationState.Running)
                                {
                                    await sampling.StopAccumulationAsync();
                                    var stopped = sampling.Current!;
                                    MonitorApplication.Remember(stopped, options);
                                    exportPending = stopped.Accumulation;
                                    return;
                                }
                            }
                        }
                        await Task.Delay(50, stop.Token);
                    }
                }
                do
                {
                    if (Console.IsOutputRedirected || options.Samples == 1) await DisplayAsync(null);
                    else await AnsiConsole.Live(new Text(T("monitor.starting"))).AutoClear(false).StartAsync(DisplayAsync);
                    if (exportPending is { } report)
                    {
                        exportPending = null;
                        AnsiConsole.Clear();
                        AnsiConsole.Write(AccumulationRenderer.Render(report, maxHeight: keyboard ? Console.WindowHeight : null));
                        await ExportDialogs.AccumulatedAsync(report, stop.Token); // Sampler continues while prompts are open.
                        AnsiConsole.Clear();
                        accumulatedView = false; paused = false; frozen = null;
                    }
                } while (!leave && !stop.IsCancellationRequested && !sampling.Completion.IsCompleted);
            }
            finally
            {
                await sampling.DisposeAsync();
                if (sampling.Current is { } final) MonitorApplication.Remember(final, options);
            }
            if (options.ProcessId is { } detail && !options.Demo && options.Samples == 1 && !stop.IsCancellationRequested)
                await MonitorApplication.PrintDetailsAsync(inspector, detail, stop.Token);
            return new(0, fromMenu && (leave || stop.IsCancellationRequested));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return new(0, fromMenu); }
        catch (Exception ex)
        { AnsiConsole.Write(new Text(T("monitor.failed", ex.Message), new Style(Color.Red))); return new(1); }
        finally { Console.CancelKeyPress -= cancel; }
    }
}
