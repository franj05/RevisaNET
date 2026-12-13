// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using RevisaNET.Services;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace RevisaNET;

public static class AccumulationRenderer
{
    public static IRenderable Render(AccumulationReport report, bool paused = false, int page = 0, int? maxHeight = null)
        => new Responsive(width => Build(report, paused, width, page, maxHeight ?? AvailableHeight()));

    public static int GetPageCount(AccumulationReport report, int width, int height)
        => Math.Max(1, (int)Math.Ceiling(Math.Min(report.RankingLimit, report.Rows.Count) / (double)PageSize(report, width, height)));

    private static int PageSize(AccumulationReport report, int width, int height)
        => Math.Clamp(height - (width < 110 ? 14 : 12) - (report.LostEvents > 0 ? 1 : 0)
            - (report.Warning is null ? 0 : 1), 1, report.RankingLimit);

    private static int AvailableHeight()
    {
        try { return Console.IsOutputRedirected ? 48 : Math.Max(20, Console.WindowHeight); }
        catch (IOException) { return 24; }
    }

    private static IRenderable Build(AccumulationReport report, bool paused, int width, int page, int height)
    {
        int nameWidth = Math.Clamp(width - 66, 10, 55);
        string Clip(string value, int length) => value.Length > length ? value[..(length - 1)] + "…" : value;
        var table = new Table().Border(TableBorder.Simple).Expand()
            .AddColumn(new TableColumn("#").Width(2).Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("acc.application")).Width(nameWidth).Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("acc.download")).RightAligned().Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("acc.upload")).RightAligned().Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("acc.total")).RightAligned().Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("column.usage")).Width(width < 110 ? 11 : 15).Padding(0, 1).NoWrap())
            .AddColumn(new TableColumn(T("acc.processes")).Padding(0, 0).NoWrap());
        int pageSize = PageSize(report, width, height);
        int pageCount = GetPageCount(report, width, height);
        int currentPage = Math.Clamp(page, 0, pageCount - 1);
        int rank = currentPage * pageSize;
        foreach (var app in report.Rows.Take(report.RankingLimit).Skip(rank).Take(pageSize))
        {
            double percent = report.TotalDownloadBytes + report.TotalUploadBytes == 0 ? 0
                : 100.0 * (app.DownloadBytes + app.UploadBytes) / (report.TotalDownloadBytes + report.TotalUploadBytes);
            table.AddRow(new Text((++rank).ToString()), new Text(Clip(app.Name, nameWidth)),
                new Text(ConsoleRenderer.FormatBytes(app.DownloadBytes)), new Text(ConsoleRenderer.FormatBytes(app.UploadBytes)),
                new Text(ConsoleRenderer.FormatBytes(app.DownloadBytes + app.UploadBytes)), ConsoleRenderer.UsageBar(percent, width < 110 ? 4 : 8),
                new Text(app.ProcessCount.ToString()));
        }
        var rows = new List<IRenderable>
        {
            new Rule(T("acc.title", report.RankingLimit)),
            new Text(T(paused ? "acc.frozen" : report.StoppedAt is null ? "acc.running" : "acc.stopped") + (report.Demo ? " · " + T("acc.demo") : ""), new Style(Color.Cyan1)),
            table,
            new Text(T("acc.page", currentPage + 1, pageCount, Math.Min(report.RankingLimit, report.Rows.Count)), new Style(Color.Grey)),
            new Text(T("acc.summary", ConsoleRenderer.FormatBytes(report.TotalDownloadBytes), ConsoleRenderer.FormatBytes(report.TotalUploadBytes), report.Elapsed.ToString("c"), report.Rows.Count)),
            new Text(T("acc.share"), new Style(Color.Grey)),
            new Text(T(report.StoppedAt is null ? "acc.controlsRunning" : "acc.controls") + (pageCount > 1 ? " · " + T("acc.pageControls") : ""), new Style(Color.Cyan1))
        };
        if (report.Rows.Count == 0) rows.Insert(3, new Text(T("acc.empty")));
        if (report.LostEvents > 0) rows.Add(new Text(T("dashboard.lost", report.LostEvents), new Style(Color.Red)));
        if (report.Warning is not null) rows.Add(new Text(Clip(report.Warning.Replace('\n', ' '), width), new Style(Color.Yellow)));
        return new Rows(rows);
    }

    private sealed class Responsive(Func<int, IRenderable> render) : IRenderable
    {
        public Measurement Measure(RenderOptions options, int maxWidth) => render(maxWidth).Measure(options, maxWidth);
        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => render(maxWidth).Render(options, maxWidth);
    }
}
