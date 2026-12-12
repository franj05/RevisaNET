using System.Net;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace RevisaNET;

public sealed class ConsoleRenderer(SecurityCheckerService security, bool demo, bool showAll, int? detailPid)
{
    public int Page { get; private set; }
    private int lastPage;
    public void ChangePage(int delta) => Page = (int)Math.Clamp((long)Page + delta, 0, lastPage);

    public IRenderable Render(NetworkSnapshot snapshot, SessionStatistics? statistics = null, bool paused = false, int? maxHeight = null)
        => new ResponsiveDashboard(width => Build(snapshot, statistics, paused, width, maxHeight));

    private IRenderable Build(NetworkSnapshot snapshot, SessionStatistics? statistics, bool paused, int width, int? maxHeight)
    {
        bool compact = width < 110;
        var leader = snapshot.Processes.FirstOrDefault(x => x.DownloadBytesPerSecond + x.UploadBytesPerSecond > 0);
        var rows = new List<IRenderable>
        {
            new Rule(demo ? "[yellow bold]RevisaNET · DEMOSTRACIÓN[/]" : "[cyan bold]RevisaNET · Monitor de red[/]") { Justification = Justify.Left },
            new Markup($"{(paused ? "[yellow bold]VISTA CONGELADA[/] · la captura continúa" : "[green]EN VIVO[/]")} · " +
                $"{Markup.Escape(Clip(leader?.Name ?? "Sin tráfico", compact ? 24 : 55))}" + (detailPid is null ? "" : $" · PID {detailPid}"))
        };
        int nameWidth = width >= 160 ? 28 : compact ? 18 : 16;
        int destinationWidth = width >= 160 ? 28 : 18;
        int protocolWidth = width >= 160 ? 24 : 16;
        var table = new Table().Border(TableBorder.Simple).BorderColor(Color.Grey).Expand()
            .AddColumn(new TableColumn("Proceso / PID").Width(nameWidth).Padding(0, 1))
            .AddColumn(new TableColumn("Consumo").Width(compact ? 11 : width >= 160 ? 12 : 8))
            .AddColumn(new TableColumn("Bajada ↓").RightAligned().Width(9))
            .AddColumn(new TableColumn("Subida ↑").RightAligned().Width(9));
        if (!compact) table.AddColumn(new TableColumn("Destino / dominio").Width(destinationWidth))
            .AddColumn(new TableColumn("Puerto / protocolo").Width(protocolWidth));
        table.AddColumn(new TableColumn("Estado / seguridad").Width(18));
        var selected = snapshot.Processes.Where(x => detailPid is null || x.ProcessId == detailPid).ToArray();
        int height = maxHeight ?? AvailableHeight();
        int reserved = 16 + (snapshot.LostEvents > 0 ? 1 : 0) + (snapshot.Warning is not null ? 2 : 0);
        bool paginate = maxHeight is not null || !Console.IsOutputRedirected;
        int rowHeight = detailPid is not null ? compact ? 7 : 6 : compact ? 2 : 3;
        int processLimit = Math.Clamp((height - reserved) / rowHeight, 1, compact ? 6 : 10);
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
            rows.Add(new Text(detailPid is null ? "No hay conexiones observadas todavía." : $"PID {detailPid}: sin conexiones observadas.", new Style(Color.Yellow)));
        if (paginate && totalRows > 0)
            rows.Add(new Text($"Página {Page + 1}/{pageCount} · {Math.Min(processLimit, totalRows - Page * processLimit)} de {totalRows} {(detailPid is null ? "procesos" : "conexiones")}", new Style(Color.Silver)));
        else if (displayed.Length < selected.Length)
            rows.Add(new Text($"Mostrando {displayed.Length} de {selected.Length} procesos · amplía la vista desde el menú.", new Style(Color.Silver)));
        rows.Add(Statistics(snapshot, statistics, compact));
        if (snapshot.LostEvents > 0)
            rows.Add(new Text($"Atención: ETW perdió {snapshot.LostEvents} eventos; el consumo puede estar subestimado.", new Style(Color.Red)));
        if (snapshot.Warning is not null) rows.Add(new Text(snapshot.Warning, new Style(Color.Yellow)));
        rows.Add(new Text(compact ? "% del tráfico observado, incluida red local. Seguridad no garantizada." : "Consumo %: tráfico observado, incluida red local · HTTP/HTTPS por puerto · Seguridad no garantizada.", new Style(Color.Silver)));
        rows.Add(new Markup(pageCount > 1
            ? "[cyan bold]N[/] Siguiente · [cyan bold]B[/] Anterior · [cyan bold]M[/] Menú / detalles · [cyan bold]P[/] Congelar · [cyan bold]Q[/] Volver"
            : "[cyan bold]M[/] Menú / detalles  ·  [cyan bold]P[/] Congelar vista  ·  [cyan bold]Q[/] Volver"));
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
        string totals = statistics is null ? "Acumulados: disponibles al iniciar una sesión"
            : $"Descargado: [cyan bold]{FormatBytes(statistics.DownloadBytes)}[/]   Subido: [cyan bold]{FormatBytes(statistics.UploadBytes)}[/]   {(compact ? "Tiempo" : "Tiempo observado")}: {FormatDuration(statistics.Elapsed)}";
        string rates = $"Bajada total: [cyan bold]{FormatRate(snapshot.DownloadBytesPerSecond)}[/]   Subida total: [cyan bold]{FormatRate(snapshot.UploadBytesPerSecond)}[/]";
        string counts = $"Conexiones: [bold]{connections.Length}[/]  ·  TCP: {tcp}  ·  UDP: {udp}\n" +
            $"Establecidas: {established}  ·  En escucha: {listening}  ·  Procesos: {snapshot.Processes.Count} ({active} activos)";
        return new Panel(new Markup($"{rates}\n{totals}\n{counts}"))
            .Header("[cyan bold] Estadísticas del equipo · sesión actual [/]")
            .Border(BoxBorder.Rounded).BorderColor(Color.Cyan1).Expand();
    }

    private void AddRow(Table table, ProcessSnapshot process, ConnectionSnapshot connection, SecurityResult result,
        double percent, double down, double up, bool aggregate, bool compact, int nameWidth, int destinationWidth, int protocolWidth)
    {
        var key = connection.Connection.Key;
        const int barLength = 6;
        int blocks = (int)Math.Round(Math.Clamp(percent, 0, 100) * barLength / 100);
        string bar = $"[cyan]{new string('█', blocks)}[/][grey]{new string('░', barLength - blocks)}[/]\n{percent:0.0}%";
        string destination = key.RemoteAddress is null ? "Puerto local" : result.Domain is null
            ? key.RemoteAddress.ToString() : $"{result.Domain}\n{key.RemoteAddress}";
        if (result.Source is not null) destination = $"{key.RemoteAddress}\n{result.Source}";
        if (aggregate && process.Connections.Count > 1) destination += $"\n+{process.Connections.Count - 1} conexiones";
        string protocol = Protocol(key.RemoteAddress is null ? key.LocalPort : key.RemotePort, key.Protocol);
        if (aggregate)
        {
            destination = string.Join('\n', destination.Split('\n').Take(2).Select(x => Clip(x, destinationWidth)));
            protocol = Clip(protocol, protocolWidth);
        }
        else
        {
            destination = key.RemoteAddress is null ? "Puerto local" : result.Source is not null
                ? $"{key.RemoteAddress}\n{result.Source}" : $"{Clip(result.Domain ?? "", destinationWidth)}\n{key.RemoteAddress}";
            protocol += $"\nLocal: {new IPEndPoint(key.LocalAddress, key.LocalPort)}";
        }
        string color = result.Status switch { SecurityStatus.Suspicious => "red", SecurityStatus.Local => "cyan", SecurityStatus.NotListed => "silver", _ => "silver" };
        string label = CompactLabel(result);
        var state = new Markup($"{Markup.Escape(ShortState(connection.Connection.State))}\n[{color}]{Markup.Escape(label)}[/]");
        var processCell = aggregate ? new Text($"{Clip(process.Name, nameWidth)}\nPID {process.ProcessId}")
            : compact ? new Text($"{Clip(process.Name, nameWidth)}\nPID {process.ProcessId}\n{(key.RemoteAddress is null ? "Puerto local" : new IPEndPoint(key.RemoteAddress, key.RemotePort).ToString())}\n{key.Protocol} · local:{key.LocalPort}")
            : new Text($"{Clip(process.Name, nameWidth)}\nPID {process.ProcessId}");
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
        if (address?.ToString() == "203.0.113.66") return new("ejemplo.invalid (ficticio)", SecurityStatus.Suspicious, "IP PELIGROSA SIMULADA");
        if (address is null) return new(null, SecurityStatus.Special, "Sin destino remoto");
        return new("servicio de ejemplo (ficticio)", SecurityStatus.NotListed, "No incluida SIMULADO");
    }
    private static int Rank(SecurityStatus status) => status switch { SecurityStatus.Suspicious => 3, _ => 0 };
    private static string CompactLabel(SecurityResult result) => result.Status switch
    {
        SecurityStatus.Suspicious => result.Label.Contains("SIMULADA", StringComparison.Ordinal) ? "¡ALERTA! SIMULADA" : "IP PELIGROSA",
        
        SecurityStatus.Local => "Red local",
        SecurityStatus.NotListed => result.Label.Contains("SIMULADO", StringComparison.Ordinal) ? "SIMULADO" : "No listada",
        SecurityStatus.Special => "Sin destino remoto",
        _ => "Sin verificar"
    };
    private static string Clip(string value, int length) => value.Length > length ? value[..Math.Max(0, length - 1)] + "…" : value;
    private static int AvailableHeight()
    {
        try { return Console.IsOutputRedirected ? 48 : Math.Max(20, Console.WindowHeight); }
        catch (IOException) { return 24; }
    }
    public static string Protocol(int port, string protocol) => $"{port} ({protocol}{(port == 80 && protocol == "TCP" ? "/HTTP probable" : port == 443 ? protocol == "UDP" ? "/QUIC probable" : "/HTTPS probable" : "")})";
    public static string FormatRate(double bytes) => $"{FormatBytes(bytes)}/s";
    public static string FormatBytes(double bytes) => bytes >= 1024 * 1024 * 1024 ? $"{bytes / (1024 * 1024 * 1024):0.00} GB"
        : bytes >= 1024 * 1024 ? $"{bytes / (1024 * 1024):0.00} MB" : $"{bytes / 1024:0.0} KB";
    private static string FormatDuration(TimeSpan value) => $"{(int)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}";
    private static string ShortState(string state) => state switch
    {
        "ESTABLISHED" => "Conectado", "LISTENING" => "En escucha", "SYN_SENT" or "SYN_RECEIVED" => "Conectando…",
        "TIME_WAIT" => "Cerrado / espera", "UDP_ABIERTO" => "UDP abierto", "DATAGRAMA" => "UDP activo", "TRAFICO" => "TCP activo",
        "CLOSED" => "Cerrado", _ => "Cerrando"
    };
    public static string FriendlyState(string state) => $"{ShortState(state)} ({state})";

    private sealed class ResponsiveDashboard(Func<int, IRenderable> create) : IRenderable
    {
        public Measurement Measure(RenderOptions options, int maxWidth) => create(maxWidth).Measure(options, maxWidth);
        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => create(maxWidth).Render(options, maxWidth);
    }
}
