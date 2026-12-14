// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using RevisaNET.Services;
using RevisaNET.Localization;
using Spectre.Console;

namespace RevisaNET;

public static class InteractiveMenu
{
    private static readonly string[] menuKeys = ["menu.monitor", "menu.demo", "menu.inventory", "menu.process", "menu.settings", "menu.lists", "menu.help", "menu.language", "menu.about", "menu.export", "menu.exit"];
    public static async Task<int> RunAsync()
    {
        var options = new ApplicationOptions();
        using var fonts = new ConsoleFontController();
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new Rule("[bold cyan]RevisaNET[/]"));
            AnsiConsole.Write(new Panel(new Markup(T("menu.welcome") + "\n[grey]" +
                T(MonitorApplication.IsAdministrator() ? "menu.admin" : "menu.noAdmin") + "[/]"))
                .Border(BoxBorder.Rounded).BorderColor(Color.Cyan1));
            var selected = Choose(T("menu.choose"), menuKeys.Select(key => T(key)).ToArray());
            var choice = menuKeys[Array.FindIndex(menuKeys, key => T(key) == selected)];
            switch (choice)
            {
                case "menu.exit": return 0;
                case "menu.settings": options = Configure(options, fonts); break;
                case "menu.lists": await UpdateListsAsync(); break;
                case "menu.help": ShowHelp(); WaitForMenu(); break;
                case "menu.language": ChooseLanguage(); break;
                case "menu.about": ShowAbout(); WaitForMenu(); break;
                case "menu.export": await ExportLastAsync(); WaitForMenu(); break;
                case "menu.process":
                    var pid = SelectProcess();
                    if (pid is not null)
                    {
                        var action = Choose(T("menu.processView"), T("menu.processDetails"), T("menu.processLive"), T("common.back"));
                        if (action != T("common.back"))
                        {
                            AnsiConsole.Clear();
                            var result = await MonitorApplication.RunAsync(options with { ProcessId = pid, Inventory = action == T("menu.processDetails") }, true);
                            if (!result.ReturnedToMenu) WaitForMenu();
                        }
                    }
                    break;
                default:
                    AnsiConsole.Clear();
                    var session = await MonitorApplication.RunAsync(options with { Demo = choice == "menu.demo", Inventory = choice == "menu.inventory", ProcessId = null }, true);
                    if (!session.ReturnedToMenu) WaitForMenu();
                    break;
            }
        }
    }

    public static void ChooseLanguage()
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new Rule("[cyan]Idioma / Language[/]"));
        AnsiConsole.MarkupLine(T("language.scope"));
        var choice = Choose(T("language.title"), "Español", "English", T("common.back"));
        if (choice == "Español") I18n.SetLanguage("es");
        if (choice == "English") I18n.SetLanguage("en");
    }

    public static void ShowAbout()
    {
        AnsiConsole.Write(new Panel(new Markup(T("about.content", Markup.Escape(AppIdentity.Author), AppIdentity.GitHubUser,
                Link(AppIdentity.GitHubProfile), Markup.Escape(AppIdentity.Version), Link(AppIdentity.RepositoryUrl),
                AppIdentity.LicenseName, Link(AppIdentity.LicenseUrl))))
            .Header(T("about.title")).Border(BoxBorder.Rounded).BorderColor(Color.Cyan1));
    }

    private static string Link(string url) => $"[link={url}]{url}[/]";

    private static async Task ExportLastAsync()
    {
        AnsiConsole.Clear();
        if (MonitorApplication.LastAccumulation is { } accumulated)
        {
            var selection = Choose(T("acc.chooseExport"), T("acc.exportAccumulated"), T("acc.exportSample"), T("common.back"));
            if (selection == T("common.back")) return;
            if (selection == T("acc.exportAccumulated"))
            {
                await ExportDialogs.SaveAsync(path => TextReportExporter.ExportAccumulatedAsync(accumulated, path));
                return;
            }
        }
        if (MonitorApplication.LastReport is not { } report)
        {
            AnsiConsole.WriteLine(T("export.empty"));
            return;
        }
        AnsiConsole.WriteLine(T("export.explanation"));
        await ExportDialogs.SaveAsync(path => TextReportExporter.ExportAsync(report, path));
    }

    private static ApplicationOptions Configure(ApplicationOptions options, ConsoleFontController fonts)
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new Rule($"[cyan]{T("settings.title")}[/]"));
            var dns = T("settings.dns", T(options.Dns ? "settings.on" : "settings.off"));
            var duration = T("settings.duration", options.Samples is { } count ? count == 1 ? T("settings.countOne") : T("settings.count", count) : T("settings.continuous"));
            var density = T("display.profile", T(options.Dense ? "display.dense" : "display.readable"));
            var accumulation = T("settings.accumulation", options.AccumulationLimit);
            var grouping = T("settings.grouping", T(options.GroupByName ? "settings.on" : "settings.off"));
            var idle = T("settings.idle", T(options.ShowIdle ? "settings.on" : "settings.off"));
            var choice = Choose(T("settings.choose"), dns, duration, accumulation, density, grouping, idle, T("display.font"), T("common.back"));
            if (choice == T("common.back")) return options;
            if (choice == dns) options = options with { Dns = !options.Dns };
            else if (choice == grouping) options = options with { GroupByName = !options.GroupByName };
            else if (choice == idle) options = options with { ShowIdle = !options.ShowIdle };
            else if (choice == accumulation)
            {
                int limit = AnsiConsole.Prompt(new TextPrompt<int>(T("settings.accumulationPrompt"))
                    .DefaultValue(options.AccumulationLimit).ValidationErrorMessage(T("settings.invalidNumber"))
                    .Validate(value => value > 0 ? ValidationResult.Success() : ValidationResult.Error(T("settings.positive"))));
                options = options with { AccumulationLimit = limit };
            }
            else if (choice == density)
            {
                options = options with { Dense = !options.Dense };
                if (options.Dense) fonts.Restore();
                else if (!fonts.Apply(20)) { AnsiConsole.WriteLine(T("display.fontGuide")); WaitForMenu(); }
            }
            else if (choice == T("display.font"))
            {
                var size = Choose(T("display.font"), "16", "20", "24", T("display.restore"), T("common.back"));
                if (size == T("display.restore")) fonts.Restore();
                else if (int.TryParse(size, out int height) && !fonts.Apply(height))
                { AnsiConsole.WriteLine(T("display.fontGuide")); WaitForMenu(); }
            }
            else if (choice == duration)
            {
                int countValue = AnsiConsole.Prompt(new TextPrompt<int>(T("settings.samples"))
                    .DefaultValue(options.Samples ?? 0).ValidationErrorMessage(T("settings.invalidNumber"))
                    .Validate(value => value >= 0 ? ValidationResult.Success() : ValidationResult.Error(T("settings.nonNegative"))));
                options = options with { Samples = countValue == 0 ? null : countValue };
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
        var selected = AnsiConsole.Prompt(new SelectionPrompt<string>().Title(T("menu.chooseProgram"))
            .PageSize(12).MoreChoicesText(T("menu.more"))
            .AddChoices(choices.Concat([T("menu.pidManual"), T("common.back")])));
        if (selected == T("common.back")) return null;
        if (selected == T("menu.pidManual"))
            return AnsiConsole.Prompt(new TextPrompt<int>(T("menu.pid")).ValidationErrorMessage(T("settings.invalidNumber"))
                .Validate(value => value >= 0 ? ValidationResult.Success() : ValidationResult.Error(T("menu.pidError"))));
        return processes[Array.IndexOf(choices, selected)].Pid;
    }

    private static string Choose(string title, params string[] choices) => AnsiConsole.Prompt(new SelectionPrompt<string>()
        .Title(title).PageSize(10).MoreChoicesText(T("menu.more"))
        .HighlightStyle(new Style(Color.Cyan1)).AddChoices(choices));

    private static void WaitForMenu()
    {
        AnsiConsole.MarkupLine(T("menu.enter"));
        Console.ReadLine();
    }

    public static void ShowHelp() => AnsiConsole.Write(new Panel(new Markup(T("help.body") + "\n\n" + T("help.presentation") + "\n\n" + T("acc.help")))
        .Header(T("help.title")).Border(BoxBorder.Rounded).BorderColor(Color.Cyan1));

    private static async Task UpdateListsAsync()
    {
        AnsiConsole.Clear();
        var lists = new ThreatListService();
        AnsiConsole.Write(new Rule($"[cyan]{T("lists.title")}[/]"));
        AnsiConsole.WriteLine(T("lists.folder", lists.DirectoryPath));
        foreach (var item in lists.Status)
            AnsiConsole.WriteLine($"{item.Name}: {(item.Error is null ? T("lists.status", item.Entries, item.Updated) : item.Error)}");
        AnsiConsole.MarkupLine(T("lists.explanation"));
        if (Choose(T("lists.ask"), T("lists.download"), T("common.back")) == T("common.back")) return;
        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += cancel;
        try
        {
            var updates = await AnsiConsole.Status().StartAsync(T("lists.downloading"), _ => lists.UpdateAsync(stop.Token));
            foreach (var result in updates)
                AnsiConsole.Write(new Text($"{result.Name}: {result.Message}\n", new Style(result.Success ? Color.Green : Color.Red)));
        }
        catch (OperationCanceledException) { AnsiConsole.WriteLine(T("lists.cancelled")); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { AnsiConsole.Write(new Text(T("lists.failed", ex.Message) + "\n", new Style(Color.Red))); }
        finally { Console.CancelKeyPress -= cancel; }
        WaitForMenu();
    }
}
