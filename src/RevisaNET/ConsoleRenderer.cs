// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace RevisaNET;

public sealed class ConsoleRenderer(SecurityCheckerService security, bool demo, bool showAll, int? detailPid, bool dense = false,
    bool groupByName = true, bool showIdle = false)
{
    public int Page { get; private set; }
    private int lastPage;
    public void ChangePage(int delta) => Page = (int)Math.Clamp((long)Page + delta, 0, lastPage);

    public IRenderable Render(NetworkSnapshot snapshot, SessionStatistics? statistics = null, bool paused = false, int? maxHeight = null)
        => new ResponsiveDashboard(width => dense && detailPid is null
            ? BuildDense(snapshot, statistics, paused, width, maxHeight) : Build(snapshot, statistics, paused, width, maxHeight));

    private IRenderable BuildDense(NetworkSnapshot snapshot, SessionStatistics? statistics, bool paused, int width, int? maxHeight)
    {
        var processes = ProcessView.Create(snapshot, groupByName, showIdle, detailPid);
        bool wide = width >= 120;
        int nameWidth = wide ? Math.Clamp(width / 4 - 4, 20, 44) : 20;
        var table = new Table().Border(TableBorder.Simple).Expand()
            .AddColumn(new TableColumn(T("column.process")).Width(nameWidth).Padding(0, 0).NoWrap())
            .AddColumn(new TableColumn(T("column.download")).RightAligned().Width(11).Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("column.upload")).RightAligned().Width(11).Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("column.usage")).Width(wide ? 15 : 11).Padding(0, 1).NoWrap());
        if (wide) table.AddColumn(new TableColumn(T("column.destination")).Width(Math.Clamp(width / 4, 20, 48)).Padding(0, 0).NoWrap());
        table.AddColumn(new TableColumn(T("column.security")).Width(wide ? 20 : 16).Padding(0, 0).NoWrap());
        int available = Math.Max(1, ((maxHeight ?? AvailableHeight()) - 17
            - (snapshot.Warning is null ? 0 : 2) - (snapshot.LostEvents > 0 ? 1 : 0)));
        bool paginate = maxHeight is not null || !Console.IsOutputRedirected;
        int pages = paginate ? Math.Max(1, (int)Math.Ceiling(processes.Count / (double)available)) : 1;
        lastPage = pages - 1;
        Page = Math.Clamp(Page, 0, lastPage);
        var selected = paginate ? processes.Skip(Page * available).Take(available) : processes;
        foreach (var process in selected)
        {
            var connections = process.Connections.Select(c => (Row: c, Risk: Result(c.Connection.Key.RemoteAddress)))
                .OrderByDescending(x => Rank(x.Risk.Status)).ToArray();
            if (connections.Length == 0) continue;
            var primary = connections[0];
            var cells = new List<IRenderable>
            {
                new Text(Clip(process.Name, Math.Max(5, nameWidth - DensePid(process).Length - 1)) + " " + DensePid(process)),
                new Text(FormatRate(process.DownloadBytesPerSecond)), new Text(FormatRate(process.UploadBytesPerSecond)),
                UsageBar(process.Percent, wide ? 8 : 4)
            };
            if (wide) cells.Add(new Text(Clip(primary.Row.Connection.Key.RemoteAddress?.ToString() ?? T("common.localPort"), Math.Clamp(width / 4, 20, 48))));
            cells.Add(new Text(Clip(CompactLabel(primary.Risk), wide ? 20 : 16), new Style(primary.Risk.Status == SecurityStatus.Suspicious ? Color.Red
                : primary.Risk.Status == SecurityStatus.Local ? Color.Cyan1 : Color.Silver)));
            table.AddRow(cells.ToArray());
        }
        var rows = new List<IRenderable>
        {
            new Rule(demo ? T("dashboard.demoTitle") : "RevisaNET"),
            new Markup(T(paused ? "dashboard.paused" : "dashboard.live")), table,
            new Text(T("dashboard.page", Page + 1, pages, Math.Min(available, Math.Max(0, processes.Count - Page * available)), processes.Count, T(groupByName ? "common.applications" : "common.processes"))),
            Statistics(snapshot, statistics, width < 110)
        };
        if (snapshot.Warning is not null) rows.Add(new Text(snapshot.Warning, new Style(Color.Yellow)));
        if (snapshot.LostEvents > 0) rows.Add(new Text(T("dashboard.lost", snapshot.LostEvents), new Style(Color.Red)));
        rows.Add(new Text(T("dashboard.disclaimerCompact"), new Style(Color.Grey)));
        rows.Add(new Markup(pages > 1 ? T("dashboard.controlsPages") : T("dashboard.controls")));
        return new Rows(rows);
    }

    private IRenderable Build(NetworkSnapshot snapshot, SessionStatistics? statistics, bool paused, int width, int? maxHeight)
    {
        bool compact = width < 110;
        var processes = ProcessView.Create(snapshot, groupByName, showIdle, detailPid);
        var leader = processes.FirstOrDefault(x => x.DownloadBytesPerSecond + x.UploadBytesPerSecond > 0);
        var rows = new List<IRenderable>
        {
            new Rule(demo ? T("dashboard.demoTitle") : "[cyan bold]RevisaNET[/]") { Justification = Justify.Left },
            new Markup($"{T(paused ? "dashboard.paused" : "dashboard.live")} · " +
                $"{Markup.Escape(Clip(leader?.Name ?? T("dashboard.noTraffic"), compact ? 24 : 55))}" + (detailPid is null ? "" : $" · PID {detailPid}"))
        };
        int nameWidth = width >= 160 ? 28 : compact ? 18 : 16;
        int destinationWidth = width >= 160 ? 28 : 18;
        int protocolWidth = width >= 160 ? 24 : 16;
        var table = new Table().Border(TableBorder.Simple).BorderColor(Color.Grey).Expand()
            .AddColumn(new TableColumn(T("column.process")).Width(nameWidth).Padding(0, 1))
            .AddColumn(new TableColumn(T("column.usage")).Width(compact ? 11 : width >= 160 ? 12 : 8))
            .AddColumn(new TableColumn(T("column.download")).RightAligned().Width(9))
            .AddColumn(new TableColumn(T("column.upload")).RightAligned().Width(9));
        if (!compact) table.AddColumn(new TableColumn(T("column.destination")).Width(destinationWidth))
            .AddColumn(new TableColumn(T("column.port")).Width(protocolWidth));
        table.AddColumn(new TableColumn(T("column.security")).Width(18));
        var selected = processes.ToArray();
        int height = maxHeight ?? AvailableHeight();
        int reserved = 16 + (snapshot.LostEvents > 0 ? 1 : 0) + (snapshot.Warning is not null ? 2 : 0);
        bool paginate = maxHeight is not null || !Console.IsOutputRedirected;
        int rowHeight = detailPid is not null ? compact ? 7 : 6 : compact ? 2 : 3;
        int processLimit = Math.Max(1, (height - reserved) / rowHeight);
        int totalRows = detailPid is not null ? selected.Sum(x => x.Connections.Count) : selected.Length;
        int pageCount = paginate ? Math.Max(1, (int)Math.Ceiling(totalRows / (double)processLimit)) : 1;
        lastPage = pageCount - 1;
        Page = Math.Clamp(Page, 0, lastPage);
        var displayed = detailPid is not null ? selected : paginate ? selected.Skip(Page * processLimit).Take(processLimit).ToArray()
            : showAll ? selected : selected.Take(processLimit).ToArray();
        int detailIndex = 0;
        foreach (var process in displayed)
        {
            var checks = process.Connections.Select(c => (Connection: c, Result: Result(c.Connection.Key.RemoteAddress))).ToArray();
            if (detailPid is not null)
            {
                foreach (var item in checks)
                {
                    int index = detailIndex++;
                    if (paginate && (index < Page * processLimit || index >= (Page + 1) * processLimit)) continue;
                    double total = snapshot.DownloadBytesPerSecond + snapshot.UploadBytesPerSecond;
                    AddRow(table, process, item.Connection, item.Result,
                        total == 0 ? 0 : 100 * (item.Connection.DownloadBytesPerSecond + item.Connection.UploadBytesPerSecond) / total,
                        item.Connection.DownloadBytesPerSecond, item.Connection.UploadBytesPerSecond, false, compact, nameWidth, destinationWidth, protocolWidth);
                }
            }
            else if (checks.Length > 0)
            {
                var primary = checks.OrderByDescending(x => Rank(x.Result.Status)).First();
                AddRow(table, process, primary.Connection, primary.Result, process.Percent,
                    process.DownloadBytesPerSecond, process.UploadBytesPerSecond, true, compact, nameWidth, destinationWidth, protocolWidth);
            }
        }
        rows.Add(table);
        if (displayed.Length == 0)
            rows.Add(new Text(detailPid is null ? T("dashboard.noConnections") : T("dashboard.pidEmpty", detailPid), new Style(Color.Yellow)));
        if (paginate && totalRows > 0)
            rows.Add(new Text(T("dashboard.page", Page + 1, pageCount, Math.Min(processLimit, totalRows - Page * processLimit), totalRows, T(detailPid is not null ? "common.connections" : groupByName ? "common.applications" : "common.processes")), new Style(Color.Silver)));
        else if (displayed.Length < selected.Length)
            rows.Add(new Text(T("dashboard.showing", displayed.Length, selected.Length), new Style(Color.Silver)));
        rows.Add(Statistics(snapshot, statistics, compact));
        if (snapshot.LostEvents > 0)
            rows.Add(new Text(T("dashboard.lost", snapshot.LostEvents), new Style(Color.Red)));
        if (snapshot.Warning is not null) rows.Add(new Text(snapshot.Warning, new Style(Color.Yellow)));
        rows.Add(new Text(compact ? T("dashboard.disclaimerCompact") : T("dashboard.disclaimer"), new Style(Color.Silver)));
        rows.Add(new Markup(pageCount > 1
            ? T("dashboard.controlsPages")
            : T("dashboard.controls")));
        return new Rows(rows);
    }

    private static IRenderable Statistics(NetworkSnapshot snapshot, SessionStatistics? statistics, bool compact)
    {
        var connections = snapshot.Processes.SelectMany(p => p.Connections).ToArray();
        int tcp = connections.Count(x => x.Connection.Key.Protocol == "TCP");
        int udp = connections.Count(x => x.Connection.Key.Protocol == "UDP");
        int listening = connections.Count(x => x.Connection.State == "LISTENING");
        int established = connections.Count(x => x.Connection.State == "ESTABLISHED");
        int active = snapshot.Processes.Count(x => x.DownloadBytesPerSecond + x.UploadBytesPerSecond > 0);
        string totals = statistics is null ? T("dashboard.noTotals")
            : T("dashboard.totals", FormatBytes(statistics.DownloadBytes), FormatBytes(statistics.UploadBytes), T(compact ? "common.time" : "common.observedTime"), FormatDuration(statistics.Elapsed));
        string rates = T("dashboard.rates", FormatRate(snapshot.DownloadBytesPerSecond), FormatRate(snapshot.UploadBytesPerSecond));
        string counts = T("dashboard.counts", connections.Length, tcp, udp, established, listening, snapshot.Processes.Count, active);
        return new Panel(new Markup($"{rates}\n{totals}\n{counts}"))
            .Header(T("dashboard.statistics"))
            .Border(BoxBorder.Rounded).BorderColor(Color.Cyan1).Expand();
    }

    private void AddRow(Table table, ProcessView process, ConnectionSnapshot connection, SecurityResult result,
        double percent, double down, double up, bool aggregate, bool compact, int nameWidth, int destinationWidth, int protocolWidth)
    {
        var key = connection.Connection.Key;
        const int barLength = 6;
        int blocks = (int)Math.Round(Math.Clamp(percent, 0, 100) * barLength / 100);
        string bar = $"[cyan]{new string('█', blocks)}[/][grey]{new string('░', barLength - blocks)}[/]\n{percent.ToString("0.0", Culture)}%";
        string destination = key.RemoteAddress is null ? T("common.localPort") : result.Domain is null
            ? key.RemoteAddress.ToString() : $"{result.Domain}\n{key.RemoteAddress}";
        if (result.Source is not null) destination = $"{key.RemoteAddress}\n{result.Source}";
        if (aggregate && process.Connections.Count > 1) destination += "\n" + T("dashboard.moreConnections", process.Connections.Count - 1);
        string protocol = Protocol(key.RemoteAddress is null ? key.LocalPort : key.RemotePort, key.Protocol);
        if (aggregate)
        {
            destination = string.Join('\n', destination.Split('\n').Take(2).Select(x => Clip(x, destinationWidth)));
            protocol = Clip(protocol, protocolWidth);
        }
        else
        {
            destination = key.RemoteAddress is null ? T("common.localPort") : result.Source is not null
                ? $"{key.RemoteAddress}\n{result.Source}" : $"{Clip(result.Domain ?? "", destinationWidth)}\n{key.RemoteAddress}";
            protocol += $"\nLocal: {new IPEndPoint(key.LocalAddress, key.LocalPort)}";
        }
        string color = result.Status switch { SecurityStatus.Suspicious => "red", SecurityStatus.Local => "cyan", SecurityStatus.NotListed => "silver", _ => "silver" };
        string label = CompactLabel(result);
        var state = new Markup($"{Markup.Escape(ShortState(connection.Connection.State))}\n[{color}]{Markup.Escape(label)}[/]");
        var processCell = aggregate ? new Text($"{Clip(process.Name, nameWidth)}\n{Clip(process.PidLabel, nameWidth)}")
            : compact ? new Text($"{Clip(process.Name, nameWidth)}\n{process.PidLabel}\n{(key.RemoteAddress is null ? T("common.localPort") : new IPEndPoint(key.RemoteAddress, key.RemotePort).ToString())}\n{key.Protocol} · local:{key.LocalPort}")
            : new Text($"{Clip(process.Name, nameWidth)}\n{process.PidLabel}");
        var cells = new List<IRenderable> { processCell, new Markup(bar), new Text(FormatRate(down)), new Text(FormatRate(up)) };
        if (!compact)
        {
            cells.Add(new Text(destination, result.Status == SecurityStatus.Suspicious ? new Style(Color.Red) : Style.Plain));
            cells.Add(new Text(protocol));
        }
        cells.Add(state);
        table.AddRow(cells.ToArray());
    }

    private SecurityResult Result(IPAddress? address)
    {
        if (!demo) return security.Get(address);
        if (address?.ToString() == "203.0.113.66") return new(T("risk.exampleDomain"), SecurityStatus.Suspicious, T("risk.simulatedDanger"));
        if (address is null) return new(null, SecurityStatus.Special, T("common.noRemote"));
        return new(T("risk.exampleService"), SecurityStatus.NotListed, T("risk.simulatedNotListed"));
    }
    private static int Rank(SecurityStatus status) => status switch { SecurityStatus.Suspicious => 3, _ => 0 };
    private static string DensePid(ProcessView process) => process.ProcessIds.Count == 1
        ? $"[{process.ProcessIds[0]}]" : $"[{process.ProcessIds.Count} PIDs]";
    private static string CompactLabel(SecurityResult result) => result.Status switch
    {
        SecurityStatus.Suspicious => result.Label == T("risk.simulatedDanger") ? T("risk.simulatedAlert") : T("risk.dangerous"),
        
        SecurityStatus.Local => T("risk.local"),
        SecurityStatus.NotListed => result.Label == T("risk.simulatedNotListed") ? T("risk.simulated") : T("risk.notListedShort"),
        SecurityStatus.Special => T("common.noRemote"),
        _ => T("risk.unverified")
    };
    private static string Clip(string value, int length) => value.Length > length ? value[..Math.Max(0, length - 1)] + "…" : value;
    private static int AvailableHeight()
    {
        try { return Console.IsOutputRedirected ? 48 : Math.Max(20, Console.WindowHeight); }
        catch (IOException) { return 24; }
    }
    public static string Protocol(int port, string protocol) => $"{port} ({protocol}{(port == 80 && protocol == "TCP" ? "/" + T("protocol.http") : port == 443 ? "/" + T(protocol == "UDP" ? "protocol.quic" : "protocol.https") : "")})";
    public static string FormatRate(double bytes) => $"{FormatBytes(bytes)}/s";
    public static Markup UsageBar(double percent, int length = 6)
    {
        length = Math.Max(1, length);
        double value = double.IsFinite(percent) ? Math.Clamp(percent, 0, 100) : 0;
        int filled = value > 0 ? Math.Max(1, (int)Math.Round(value * length / 100)) : 0;
        return new Markup($"[cyan]{new string('█', filled)}[/][grey]{new string('░', length - filled)}[/] {value.ToString("0.0", Culture)}%");
    }
    public static string FormatBytes(double bytes) => bytes >= 1024 * 1024 * 1024 ? (bytes / (1024 * 1024 * 1024)).ToString("0.00", Culture) + " GB"
        : bytes >= 1024 * 1024 ? (bytes / (1024 * 1024)).ToString("0.00", Culture) + " MB" : (bytes / 1024).ToString("0.0", Culture) + " KB";
    private static string FormatDuration(TimeSpan value) => $"{(int)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}";
    private static string ShortState(string state) => state switch
    {
        "ESTABLISHED" => T("state.connected"), "LISTENING" => T("state.listening"), "SYN_SENT" or "SYN_RECEIVED" => T("state.connecting"),
        "TIME_WAIT" => T("state.waiting"), "UDP_ABIERTO" => T("state.udpOpen"), "DATAGRAMA" => T("state.udpActive"), "TRAFICO" => T("state.tcpActive"),
        "CLOSED" => T("state.closed"), _ => T("state.closing")
    };
    public static string FriendlyState(string state) => state is "UDP_ABIERTO" or "DATAGRAMA" or "TRAFICO"
        ? ShortState(state) : $"{ShortState(state)} ({state})";

    private sealed class ResponsiveDashboard(Func<int, IRenderable> create) : IRenderable
    {
        public Measurement Measure(RenderOptions options, int maxWidth) => create(maxWidth).Measure(options, maxWidth);
        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => create(maxWidth).Render(options, maxWidth);
    }
}
