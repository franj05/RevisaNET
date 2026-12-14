// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Security.Principal;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET;

public sealed record SessionResult(int ExitCode, bool ReturnedToMenu = false);

public static class MonitorApplication
{
    public static ExportSnapshot? LastReport { get; private set; }
    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static Task<SessionResult> RunAsync(ApplicationOptions options, bool fromMenu)
        => LiveMonitor.RunAsync(options, fromMenu);

    public static AccumulationReport? LastAccumulation { get; private set; }
    internal static void Remember(MonitoringFrame frame, ApplicationOptions options)
    {
        LastReport = new(frame.Snapshot, frame.Statistics.Copy(), options.Demo, false, options.ProcessId)
            { GroupByName = options.GroupByName, ShowIdle = options.ShowIdle };
        if (frame.State == AccumulationState.Stopped && frame.Accumulation.StartedAt is not null)
            LastAccumulation = frame.Accumulation;
    }

    internal static async Task<int> InventoryAsync(ApplicationOptions options, ProcessInspector inspector, CancellationToken token)
    {
        var result = new ConnectionTableReader().Read();
        var connections = result.Connections.Where(x => options.ProcessId is null || x.Key.ProcessId == options.ProcessId)
            .OrderBy(x => x.Key.ProcessId).ThenBy(x => x.Key.LocalPort).ToArray();
        LastReport = new(NetworkSnapshot.Create([], connections, TimeSpan.FromSeconds(1), inspector.GetName, warning: result.Warning),
            new SessionStatistics(), false, true, options.ProcessId) { GroupByName = options.GroupByName, ShowIdle = options.ShowIdle };
        var visible = connections.Where(c => options.ShowIdle || ProcessView.IsVisible(new(c, 0, 0))).ToArray();
        AnsiConsole.Write(new Rule($"[cyan]{T("inventory.title")}[/]"));
        await using var security = new SecurityCheckerService(resolveDns: false);
        var table = new Table().Border(TableBorder.Rounded).Expand().BorderColor(Color.Grey)
            .AddColumn(T("inventory.program")).AddColumn(T("inventory.local")).AddColumn(T("inventory.destination")).AddColumn(T("inventory.type")).AddColumn(T("inventory.state")).AddColumn(T("inventory.security"));
        foreach (var row in visible)
        {
            var key = row.Key;
            var risk = security.Get(key.RemoteAddress);
            var riskStyle = new Style(risk.Status == SecurityStatus.Suspicious ? Color.Red : Color.Silver);
            table.AddRow(new Text($"{inspector.GetName(key.ProcessId)} · {key.ProcessId}"), new Text(new IPEndPoint(key.LocalAddress, key.LocalPort).ToString()),
                new Text(key.RemoteAddress is null ? T("common.noRemote") : new IPEndPoint(key.RemoteAddress, key.RemotePort).ToString(), riskStyle),
                new Text(key.Protocol), new Text(ConsoleRenderer.FriendlyState(row.State)), new Text(risk.Label, riskStyle));
        }
        AnsiConsole.Write(table);
        AnsiConsole.WriteLine(T("inventory.visible", visible.Length, connections.Length));
        AnsiConsole.Write(new Panel(new Text(T("inventory.totals", connections.Length, connections.Count(x => x.Key.Protocol == "TCP"), connections.Count(x => x.Key.Protocol == "UDP"),
            connections.Select(x => x.Key.ProcessId).Distinct().Count(), connections.Count(x => x.State == "LISTENING"), connections.Count(x => x.State == "ESTABLISHED"))))
            .Header(T("inventory.statistics")).Border(BoxBorder.Rounded).BorderColor(Color.Cyan1));
        if (visible.Length == 0) AnsiConsole.MarkupLine(T("inventory.empty"));
        if (result.Warning is not null) AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(result.Warning)}[/]");
        if (security.Warning is { } warning) AnsiConsole.Write(new Text(warning, new Style(Color.Yellow)));
        if (options.ProcessId is { } pid) await PrintDetailsAsync(inspector, pid, token);
        return result.Warning is null ? 0 : 1;
    }

    internal static async Task PrintDetailsAsync(ProcessInspector inspector, int pid, CancellationToken token)
    {
        AnsiConsole.Write(new Rule($"[cyan]{T("process.title", pid)}[/]"));
        AnsiConsole.MarkupLine(T("process.modules"));
        foreach (string module in inspector.GetModules(pid)) AnsiConsole.WriteLine(module);
        AnsiConsole.MarkupLine(T("process.services"));
        foreach (string service in await inspector.GetServicesAsync(pid, token)) AnsiConsole.WriteLine(service);
    }
}
