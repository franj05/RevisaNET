using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET;

public static class InteractiveMenu
{
    private const string Monitor = "1  Monitorear consumo en tiempo real";
    private const string Demo = "2  Probar con datos de demostración";
    private const string Inventory = "3  Consultar conexiones y puertos";
    private const string Process = "4  Explorar un proceso";
    private const string Settings = "5  Ajustes";
    private const string Lists = "6  Actualizar listas de IP peligrosas";
    private const string Help = "7  Ayuda: entender la pantalla";
    private const string Exit = "8  Salir";

    public static async Task<int> RunAsync()
    {
        var options = new ApplicationOptions();
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new Rule("[bold cyan]REVISA NET[/]"));
            AnsiConsole.Write(new Panel(new Markup("[bold]Descubre qué programas usan tu conexión.[/]\n" +
                "Elige una opción con [cyan]↑ ↓[/] y confirma con [cyan]Enter[/].\n" +
                $"[grey]{(MonitorApplication.IsAdministrator() ? "Administrador · captura disponible" : "Sin elevación · demostración e inventario disponibles")}[/]"))
                .Border(BoxBorder.Rounded).BorderColor(Color.Cyan1));
            var choice = Choose("[bold]¿Qué quieres hacer?[/]", Monitor, Demo, Inventory, Process, Settings, Lists, Help, Exit);
            switch (choice)
            {
                case Exit: return 0;
                case Settings: options = Configure(options); break;
                case Lists: await UpdateListsAsync(); break;
                case Help: ShowHelp(); WaitForMenu(); break;
                case Process:
                    var pid = SelectProcess();
                    if (pid is not null)
                    {
                        var action = Choose("[bold]Vista del proceso[/]", "Conexiones, módulos y servicios", "Medir su consumo en vivo", "Volver al menú");
                        if (action != "Volver al menú")
                        {
                            AnsiConsole.Clear();
                            var result = await MonitorApplication.RunAsync(options with { ProcessId = pid, Inventory = action == "Conexiones, módulos y servicios" }, true);
                            if (!result.ReturnedToMenu) WaitForMenu();
                        }
                    }
                    break;
                default:
                    AnsiConsole.Clear();
                    var session = await MonitorApplication.RunAsync(options with { Demo = choice == Demo, Inventory = choice == Inventory, ProcessId = null }, true);
                    if (!session.ReturnedToMenu) WaitForMenu();
                    break;
            }
        }
    }

    private static ApplicationOptions Configure(ApplicationOptions options)
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new Rule("[cyan]AJUSTES DE LA SESIÓN[/]"));
            var dns = $"Nombres de destinos (DNS): {(options.Dns ? "activados" : "desactivados")}";
            var duration = $"Duración: {(options.Samples is { } sampleCount ? $"{sampleCount} {(sampleCount == 1 ? "muestra" : "muestras")}" : "hasta volver al menú")}";
            var choice = Choose("[bold]Selecciona un ajuste[/]", dns, duration, "Volver al menú");
            if (choice == "Volver al menú") return options;
            if (choice == dns) options = options with { Dns = !options.Dns };
            else if (choice == duration)
            {
                int count = AnsiConsole.Prompt(new TextPrompt<int>("Número de muestras [grey](0 = continuo, aproximadamente una por segundo)[/]:")
                    .DefaultValue(options.Samples ?? 0).Validate(value => value >= 0 ? ValidationResult.Success() : ValidationResult.Error("Escribe cero o un número positivo.")));
                options = options with { Samples = count == 0 ? null : count };
            }
        }
    }

    private static int? SelectProcess()
    {
        var result = new ConnectionTableReader().Read();
        var inspector = new ProcessInspector();
        var processes = result.Connections.Select(x => x.Key.ProcessId).Distinct()
            .Select(pid => (Pid: pid, Name: inspector.GetName(pid))).OrderBy(x => x.Name).ToArray();
        if (result.Warning is not null) AnsiConsole.Write(new Text(result.Warning, new Style(Color.Yellow)));
        var choices = processes.Select(x => $"{Markup.Escape(x.Name)} · PID {x.Pid}").ToArray();
        var selected = AnsiConsole.Prompt(new SelectionPrompt<string>().Title("[bold]Elige un programa[/]")
            .PageSize(12).MoreChoicesText("[grey]Usa las flechas para ver más programas[/]")
            .AddChoices(choices.Concat(["Introducir PID manualmente", "Volver al menú"])));
        if (selected == "Volver al menú") return null;
        if (selected == "Introducir PID manualmente")
            return AnsiConsole.Prompt(new TextPrompt<int>("PID del proceso:").Validate(value => value >= 0 ? ValidationResult.Success() : ValidationResult.Error("El PID debe ser cero o mayor.")));
        return processes[Array.IndexOf(choices, selected)].Pid;
    }

    private static string Choose(string title, params string[] choices) => AnsiConsole.Prompt(new SelectionPrompt<string>()
        .Title(title).PageSize(10).HighlightStyle(new Style(Color.Cyan1)).AddChoices(choices));

    private static void WaitForMenu()
    {
        AnsiConsole.MarkupLine("\n[grey]Pulsa Enter para volver al menú.[/]");
        Console.ReadLine();
    }

    public static void ShowHelp()
    {
        AnsiConsole.Write(new Panel(new Markup("[bold cyan]Tu conexión, explicada[/]\n\n" +
            "[bold]Bajada[/]: datos que recibe un programa. El listado se ordena primero por bajada y después por subida.\n" +
            "[bold]Subida[/]: datos que envía. La barra representa su parte del tráfico observado, incluida la red local.\n" +
            "[bold]Estadísticas al pie[/]: velocidad actual, bytes acumulados desde que entraste a la sesión, conexiones y procesos.\n" +
            "[bold red]IP PELIGROSA[/]: destino incluido en FireHOL o IPsum, también dentro de sus rangos CIDR.\n" +
            "No incluida en listas no garantiza seguridad. La consulta es local y no envía destinos a servicios web.\n" +
            "Actualiza los archivos desde la opción de listas del menú; solo esa acción descarga las fuentes.\n\n" +
            "[cyan]M / Q / Esc[/] vuelve al menú y termina la captura. [cyan]P[/] congela la pantalla: la captura y los totales siguen activos.\n" +
            "[cyan]N / B[/] avanza o retrocede una página en la vista de todos los procesos o de sus conexiones.\n" +
            "Los acumulados se reinician al comenzar otra sesión. La demostración tiene datos ficticios y no consulta internet.\n" +
            "[grey]Para medir tráfico real abre RevisaNET.exe como Administrador. No necesitas escribir argumentos.[/]"))
            .Header("Ayuda").Border(BoxBorder.Rounded).BorderColor(Color.Cyan1));
    }

    private static async Task UpdateListsAsync()
    {
        AnsiConsole.Clear();
        var lists = new ThreatListService();
        AnsiConsole.Write(new Rule("[cyan]LISTAS LOCALES DE IP PELIGROSAS[/]"));
        AnsiConsole.WriteLine($"Carpeta: {lists.DirectoryPath}");
        foreach (var item in lists.Status)
            AnsiConsole.WriteLine($"{item.Name}: {(item.Error is null ? $"{item.Entries:N0} entradas · archivo {item.Updated:yyyy-MM-dd HH:mm} UTC" : item.Error)}");
        AnsiConsole.MarkupLine("[grey]Se descargan las dos listas completas; tus IP destino no se envían.\nUna descarga inválida conserva el archivo anterior. Ctrl+C cancela.[/]");
        if (Choose("¿Actualizar ahora?", "Descargar y actualizar", "Volver al menú") == "Volver al menú") return;
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += cancel;
        try
        {
            var updates = await AnsiConsole.Status().StartAsync("Descargando y validando listas…", _ => lists.UpdateAsync(stop.Token));
            foreach (var result in updates)
                AnsiConsole.Write(new Text($"{result.Name}: {result.Message}\n", new Style(result.Success ? Color.Green : Color.Red)));
        }
        catch (OperationCanceledException) { AnsiConsole.WriteLine("Actualización cancelada. Se conservan los archivos ya guardados y las listas anteriores restantes."); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { AnsiConsole.Write(new Text($"No se pudo actualizar: {ex.Message}\n", new Style(Color.Red))); }
        finally { Console.CancelKeyPress -= cancel; }
        WaitForMenu();
    }
}
