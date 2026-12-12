// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Text;
using RevisaNET.Models;

namespace RevisaNET.Services;

public sealed record ExportSnapshot(NetworkSnapshot Snapshot, SessionStatistics Statistics, bool Demo, bool Inventory, int? ProcessId);

/// <summary>Full UTF-8 report, independent of terminal size, clipping, ANSI and pagination.</summary>
public static class TextReportExporter
{
    public static string DefaultPath()
    {
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(documents)) documents = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(documents, "RevisaNET", "exports", $"RevisaNET-{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
    }

    public static async Task ExportAsync(ExportSnapshot report, string path, CancellationToken token = default)
    {
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string text = await BuildAsync(report);
        await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(true));
        await writer.WriteAsync(text.AsMemory(), token);
    }

    public static async Task<string> BuildAsync(ExportSnapshot report)
    {
        await using var checker = new SecurityCheckerService(resolveDns: false);
        var snapshot = report.Snapshot;
        var processes = snapshot.Processes.Where(p => report.ProcessId is null || p.ProcessId == report.ProcessId).ToArray();
        var text = new StringBuilder();
        text.AppendLine(T("export.title", AppIdentity.Version));
        text.AppendLine(T("export.timestamp", snapshot.Timestamp.ToString("O")));
        text.AppendLine(T(report.Demo ? "export.demo" : report.Inventory ? "export.inventory" : "export.real"));
        text.AppendLine(T("export.selection", report.ProcessId?.ToString() ?? T("export.all")));
        text.AppendLine();
        text.AppendLine(string.Join('\t', T("column.process"), "PID", T("column.download"), T("column.upload"), T("column.usage")));
        foreach (var process in processes)
        {
            text.AppendLine(string.Join('\t', Clean(process.Name), process.ProcessId, ConsoleRenderer.FormatRate(process.DownloadBytesPerSecond),
                ConsoleRenderer.FormatRate(process.UploadBytesPerSecond), process.Percent.ToString("0.0", RevisaNET.Localization.I18n.Culture) + "%"));
            foreach (var row in process.Connections)
            {
                var key = row.Connection.Key;
                var risk = report.Demo ? T("export.simulatedRisk") : checker.Get(key.RemoteAddress).Label;
                text.AppendLine("  " + string.Join('\t', new IPEndPoint(key.LocalAddress, key.LocalPort),
                    key.RemoteAddress is null ? T("common.noRemote") : new IPEndPoint(key.RemoteAddress, key.RemotePort).ToString(),
                    key.Protocol, ConsoleRenderer.FriendlyState(row.Connection.State), Clean(risk),
                    ConsoleRenderer.FormatRate(row.DownloadBytesPerSecond), ConsoleRenderer.FormatRate(row.UploadBytesPerSecond)));
            }
        }
        text.AppendLine();
        text.AppendLine(T("export.scope"));
        text.AppendLine(T("export.rates", ConsoleRenderer.FormatRate(snapshot.DownloadBytesPerSecond), ConsoleRenderer.FormatRate(snapshot.UploadBytesPerSecond)));
        text.AppendLine(T("export.totals", ConsoleRenderer.FormatBytes(report.Statistics.DownloadBytes), ConsoleRenderer.FormatBytes(report.Statistics.UploadBytes), report.Statistics.Elapsed));
        text.AppendLine(T("export.counts", processes.Length, processes.Sum(p => p.Connections.Count)));
        text.AppendLine(T("export.lost", snapshot.LostEvents));
        if (snapshot.Warning is not null) text.AppendLine(Clean(snapshot.Warning));
        if (checker.Warning is { } warning && !report.Demo) text.AppendLine(Clean(warning));
        return text.ToString();
    }

    private static string Clean(string value) => value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Replace('\u001b', ' ');

}
