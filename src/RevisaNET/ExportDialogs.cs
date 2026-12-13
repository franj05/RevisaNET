// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET;

public static class ExportDialogs
{
    public static async Task AccumulatedAsync(AccumulationReport report, CancellationToken token = default)
    {
        var choice = await AnsiConsole.PromptAsync(new SelectionPrompt<string>().Title(T("acc.exportAsk"))
            .AddChoices(T("acc.export"), T("acc.continue")), token);
        if (choice != T("acc.export")) return;
        await SaveAsync(path => TextReportExporter.ExportAccumulatedAsync(report, path, token), token);
        await AnsiConsole.PromptAsync(new TextPrompt<string>(T("acc.resumePrompt")).AllowEmpty(), token);
    }

    public static async Task SaveAsync(Func<string, Task> export, CancellationToken token = default)
    {
        string path = await AnsiConsole.PromptAsync(new TextPrompt<string>(T("export.path")).DefaultValue(TextReportExporter.DefaultPath()), token);
        try
        {
            await export(path);
            AnsiConsole.Write(new Text(T("export.saved", Path.GetFullPath(path)), new Style(Color.Green)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { AnsiConsole.Write(new Text(T("export.failed", ex.Message), new Style(Color.Red))); }
    }
}
