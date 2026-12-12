using System.Net;
using System.Security.Principal;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET;

public sealed record SessionResult(int ExitCode, bool ReturnedToMenu = false);

public static class MonitorApplication
{
    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static async Task<SessionResult> RunAsync(ApplicationOptions options, bool fromMenu)
    {
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += cancel;
        var inspector = new ProcessInspector();
        try
        {
            if (options.Inventory) return new(await InventoryAsync(options, inspector, stop.Token));
            if (!options.Demo && !IsAdministrator())
            {
                AnsiConsole.MarkupLine("[yellow]Para medir tráfico, abre RevisaNET.exe como Administrador.[/]\nPuedes consultar puertos o probar la demostración desde el menú sin esos permisos.");
                return new(1);
            }
            await using var security = new SecurityCheckerService(resolveDns: !options.Demo && options.Dns);
            using var monitor = options.Demo ? null : new NetworkMonitorService(inspector);
            var renderer = new ConsoleRenderer(security, options.Demo, options.ShowAll, options.ProcessId);
            var statistics = new SessionStatistics();
            if (options.ProcessId is { } livePid && !options.Demo && options.Samples != 1)
                await PrintDetailsAsync(inspector, livePid, stop.Token);
            bool paused = false;
            bool returnedToMenu = false;
            NetworkSnapshot? frozen = null;
            NetworkSnapshot? latest = null;
            int tick = 0;
            bool keyboard = !Console.IsInputRedirected && !Console.IsOutputRedirected;

            async Task LoopAsync(LiveDisplayContext? display)
            {
                var nextSample = System.Diagnostics.Stopwatch.StartNew();
                while (!stop.IsCancellationRequested && (options.Samples is null || tick < options.Samples))
                {
                    await Task.Delay(100, stop.Token);
                    if (keyboard)
                    {
                        while (Console.KeyAvailable)
                        {
                            var key = Console.ReadKey(true).Key;
                            if (key is ConsoleKey.M or ConsoleKey.Q or ConsoleKey.Escape) { returnedToMenu = fromMenu; stop.Cancel(); break; }
                            if (key == ConsoleKey.P)
                            {
                                paused = !paused;
                                if (!paused) frozen = latest ?? frozen;
                                if (frozen is not null && display is not null)
                                { display.UpdateTarget(renderer.Render(frozen, statistics, paused)); display.Refresh(); }
                            }
                            if (key is ConsoleKey.N or ConsoleKey.B)
                            {
                                renderer.ChangePage(key == ConsoleKey.N ? 1 : -1);
                                if (frozen is not null && display is not null)
                                { display.UpdateTarget(renderer.Render(frozen, statistics, paused)); display.Refresh(); }
                            }
                        }
                    }
                    if (stop.IsCancellationRequested) break;
                    if (nextSample.Elapsed < TimeSpan.FromSeconds(1)) continue;
                    nextSample.Restart();
                    if (monitor?.CaptureFailure is { } failure) throw new InvalidOperationException($"Se interrumpió ETW: {failure}");
                    var snapshot = options.Demo ? DemoData.Create(tick) : monitor!.Sample();
                    if (!options.Demo && security.Warning is { } listWarning)
                        snapshot = snapshot with { Warning = string.Join(" · ", new[] { snapshot.Warning, listWarning }.OfType<string>()) };
                    latest = snapshot;
                    statistics.Add(snapshot);
                    tick++;
                    if (paused && frozen is not null) continue;
                    frozen = snapshot;
                    var renderable = renderer.Render(snapshot, statistics, paused);
                    if (display is null) AnsiConsole.Write(renderable);
                    else { display.UpdateTarget(renderable); display.Refresh(); }
                }
            }

            if (Console.IsOutputRedirected || options.Samples == 1) await LoopAsync(null);
            else await AnsiConsole.Live(new Text("Preparando la sesión… M: menú · P: congelar vista")).AutoClear(false).StartAsync(ctx => LoopAsync(ctx));
            if (options.ProcessId is { } pid && !options.Demo && options.Samples == 1 && !stop.IsCancellationRequested)
                await PrintDetailsAsync(inspector, pid, stop.Token);
            return new(0, returnedToMenu);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { return new(0, fromMenu); }
        catch (Exception ex)
        { AnsiConsole.MarkupLine($"[red]No se pudo completar la consulta: {Markup.Escape(ex.Message)}[/]"); return new(1); }
        finally { Console.CancelKeyPress -= cancel; }
    }

    private static async Task<int> InventoryAsync(ApplicationOptions options, ProcessInspector inspector, CancellationToken token)
    {
        var result = new ConnectionTableReader().Read();
        var connections = result.Connections.Where(x => options.ProcessId is null || x.Key.ProcessId == options.ProcessId)
            .OrderBy(x => x.Key.ProcessId).ThenBy(x => x.Key.LocalPort).ToArray();
        AnsiConsole.Write(new Rule("[cyan]CONEXIONES Y PUERTOS[/]"));
        await using var security = new SecurityCheckerService(resolveDns: false);
        var table = new Table().Border(TableBorder.Rounded).Expand().BorderColor(Color.Grey)
            .AddColumn("Programa / PID").AddColumn("Dirección local").AddColumn("Destino").AddColumn("Tipo").AddColumn("Estado").AddColumn("Seguridad local");
        foreach (var row in connections)
        {
            var key = row.Key;
            var risk = security.Get(key.RemoteAddress);
            var riskStyle = new Style(risk.Status == SecurityStatus.Suspicious ? Color.Red : Color.Silver);
            table.AddRow(new Text($"{inspector.GetName(key.ProcessId)} · {key.ProcessId}"), new Text(new IPEndPoint(key.LocalAddress, key.LocalPort).ToString()),
                new Text(key.RemoteAddress is null ? "Sin destino remoto" : new IPEndPoint(key.RemoteAddress, key.RemotePort).ToString(), riskStyle),
                new Text(key.Protocol), new Text(ConsoleRenderer.FriendlyState(row.State)), new Text(risk.Label, riskStyle));
        }
        AnsiConsole.Write(table);
        AnsiConsole.Write(new Panel(new Text($"Total: {connections.Length} conexiones / puertos  ·  TCP: {connections.Count(x => x.Key.Protocol == "TCP")}  ·  UDP: {connections.Count(x => x.Key.Protocol == "UDP")}\n" +
            $"Programas: {connections.Select(x => x.Key.ProcessId).Distinct().Count()}  ·  En escucha: {connections.Count(x => x.State == "LISTENING")}  ·  Establecidas: {connections.Count(x => x.State == "ESTABLISHED")}"))
            .Header("Estadísticas del inventario").Border(BoxBorder.Rounded).BorderColor(Color.Cyan1));
        if (connections.Length == 0) AnsiConsole.MarkupLine("[grey]No hay conexiones para esta selección.[/]");
        if (result.Warning is not null) AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(result.Warning)}[/]");
        if (security.Warning is { } warning) AnsiConsole.Write(new Text(warning, new Style(Color.Yellow)));
        if (options.ProcessId is { } pid) await PrintDetailsAsync(inspector, pid, token);
        return result.Warning is null ? 0 : 1;
    }

    private static async Task PrintDetailsAsync(ProcessInspector inspector, int pid, CancellationToken token)
    {
        AnsiConsole.Write(new Rule($"[cyan]DETALLE DEL PROCESO {pid}[/]"));
        AnsiConsole.MarkupLine("[bold]Módulos cargados[/] [grey](no se atribuyen bytes a cada DLL)[/]");
        foreach (string module in inspector.GetModules(pid)) AnsiConsole.WriteLine(module);
        AnsiConsole.MarkupLine("[bold]Servicios alojados[/]");
        foreach (string service in await inspector.GetServicesAsync(pid, token)) AnsiConsole.WriteLine(service);
    }
}
