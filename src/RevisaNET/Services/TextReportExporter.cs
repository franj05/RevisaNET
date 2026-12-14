// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Text;
using RevisaNET.Models;

namespace RevisaNET.Services;

public sealed record ExportSnapshot(NetworkSnapshot Snapshot, SessionStatistics Statistics, bool Demo, bool Inventory, int? ProcessId)
{
    public bool GroupByName { get; init; } = true;
    public bool ShowIdle { get; init; }
}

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
        await WriteNewAsync(await BuildAsync(report), path, token);
    }

    public static Task ExportAccumulatedAsync(AccumulationReport report, string path, CancellationToken token = default)
        => WriteNewAsync(BuildAccumulated(report), path, token);

    private static async Task WriteNewAsync(string text, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string temporary = Path.Combine(Path.GetDirectoryName(fullPath)!, ".RevisaNET-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await File.WriteAllTextAsync(temporary, text, new UTF8Encoding(true), token);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, fullPath, overwrite: false);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static string BuildAccumulated(AccumulationReport report)
    {
        var text = new StringBuilder();
        text.AppendLine(T("acc.exportTitle", AppIdentity.Version));
        text.AppendLine(T(report.Demo ? "export.demo" : "export.real"));
        text.AppendLine(T("acc.period", report.StartedAt?.ToString("O") ?? "—", report.StoppedAt?.ToString("O") ?? "—", report.Elapsed));
        text.AppendLine(T("acc.order"));
        text.AppendLine(T("export.totals", ConsoleRenderer.FormatBytes(report.TotalDownloadBytes), ConsoleRenderer.FormatBytes(report.TotalUploadBytes), report.Elapsed));
        text.AppendLine(T("export.lost", report.LostEvents));
        void WriteRows(string title, IEnumerable<ApplicationTotal> rows)
        {
            text.AppendLine(); text.AppendLine(title);
            text.AppendLine(string.Join('\t', T("acc.application"), T("acc.download"), T("acc.upload"), T("acc.total"), T("acc.processes"), T("acc.identity")));
            foreach (var row in rows)
                text.AppendLine(string.Join('\t', Clean(row.Name), row.DownloadBytes, row.UploadBytes,
                    row.DownloadBytes + row.UploadBytes, row.ProcessCount, Clean(row.Key)));
        }
        WriteRows(T("acc.title", report.RankingLimit), report.Rows.Take(report.RankingLimit));
        WriteRows(T("acc.allApplications", report.Rows.Count), report.Rows);
        if (report.Warning is not null) text.AppendLine(Clean(report.Warning));
        return text.ToString();
    }

    public static async Task<string> BuildAsync(ExportSnapshot report)
    {
        await using var checker = new SecurityCheckerService(resolveDns: false);
        var snapshot = report.Snapshot;
        var processes = ProcessView.Create(snapshot, report.GroupByName, report.ShowIdle, report.ProcessId);
        var text = new StringBuilder();
        text.AppendLine(T("export.title", AppIdentity.Version));
        text.AppendLine(T("export.timestamp", snapshot.Timestamp.ToString("O")));
        text.AppendLine(T(report.Demo ? "export.demo" : report.Inventory ? "export.inventory" : "export.real"));
        text.AppendLine(T("export.selection", report.ProcessId?.ToString() ?? T("export.all")));
        text.AppendLine(T("export.presentation", T(report.GroupByName && report.ProcessId is null ? "common.applications" : "common.processes"),
            T(report.ShowIdle ? "export.idleShown" : "export.idleHidden")));
        text.AppendLine();
        text.AppendLine(string.Join('\t', T("column.process"), "PID", T("column.download"), T("column.upload"), T("column.usage")));
        foreach (var process in processes)
        {
            text.AppendLine(string.Join('\t', Clean(process.Name), string.Join(",", process.ProcessIds), ConsoleRenderer.FormatRate(process.DownloadBytesPerSecond),
                ConsoleRenderer.FormatRate(process.UploadBytesPerSecond), process.Percent.ToString("0.0", RevisaNET.Localization.I18n.Culture) + "%"));
            foreach (var row in process.Connections)
            {
                var key = row.Connection.Key;
                var risk = report.Demo ? T("export.simulatedRisk") : checker.Get(key.RemoteAddress).Label;
                text.AppendLine("  " + string.Join('\t', $"PID {key.ProcessId}", new IPEndPoint(key.LocalAddress, key.LocalPort),
                    key.RemoteAddress is null ? T("common.noRemote") : new IPEndPoint(key.RemoteAddress, key.RemotePort).ToString(),
                    key.Protocol, ConsoleRenderer.FriendlyState(row.Connection.State), Clean(risk),
                    ConsoleRenderer.FormatRate(row.DownloadBytesPerSecond), ConsoleRenderer.FormatRate(row.UploadBytesPerSecond)));
            }
        }
        text.AppendLine();
        text.AppendLine(T("export.scope"));
        text.AppendLine(T("export.rates", ConsoleRenderer.FormatRate(snapshot.DownloadBytesPerSecond), ConsoleRenderer.FormatRate(snapshot.UploadBytesPerSecond)));
        text.AppendLine(T("export.totals", ConsoleRenderer.FormatBytes(report.Statistics.DownloadBytes), ConsoleRenderer.FormatBytes(report.Statistics.UploadBytes), report.Statistics.Elapsed));
        text.AppendLine(T("export.counts", processes.SelectMany(p => p.ProcessIds).Distinct().Count(), processes.Sum(p => p.Connections.Count)));
        text.AppendLine(T("export.lost", snapshot.LostEvents));
        if (snapshot.Warning is not null) text.AppendLine(Clean(snapshot.Warning));
        if (checker.Warning is { } warning && !report.Demo) text.AppendLine(Clean(warning));
        return text.ToString();
    }

    private static string Clean(string value) => value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Replace('\u001b', ' ');

}
