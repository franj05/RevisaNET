// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using RevisaNET.Services;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace RevisaNET;

public static class AccumulationRenderer
{
    public static IRenderable Render(AccumulationReport report, bool paused = false)
        => new Responsive(width => Build(report, paused, width));

    private static IRenderable Build(AccumulationReport report, bool paused, int width)
    {
        int nameWidth = Math.Clamp(width - 58, 10, 55);
        string Clip(string value, int length) => value.Length > length ? value[..(length - 1)] + "…" : value;
        var table = new Table().Border(TableBorder.Simple).Expand()
            .AddColumn("#").AddColumn(new TableColumn(T("acc.application")).Width(nameWidth))
            .AddColumn(new TableColumn(T("acc.download")).RightAligned())
            .AddColumn(new TableColumn(T("acc.upload")).RightAligned())
            .AddColumn(new TableColumn(T("acc.total")).RightAligned())
            .AddColumn("%").AddColumn(T("acc.processes"));
        int rank = 0;
        foreach (var app in report.Rows.Take(10))
        {
            double percent = report.TotalDownloadBytes + report.TotalUploadBytes == 0 ? 0
                : 100.0 * (app.DownloadBytes + app.UploadBytes) / (report.TotalDownloadBytes + report.TotalUploadBytes);
            table.AddRow(new Text((++rank).ToString()), new Text(Clip(app.Name, nameWidth)),
                new Text(ConsoleRenderer.FormatBytes(app.DownloadBytes)), new Text(ConsoleRenderer.FormatBytes(app.UploadBytes)),
                new Text(ConsoleRenderer.FormatBytes(app.DownloadBytes + app.UploadBytes)), new Text(percent.ToString("0.0", RevisaNET.Localization.I18n.Culture)),
                new Text(app.ProcessCount.ToString()));
        }
        var rows = new List<IRenderable>
        {
            new Rule(T("acc.title")),
            new Text(T(paused ? "acc.frozen" : report.StoppedAt is null ? "acc.running" : "acc.stopped") + (report.Demo ? " · " + T("acc.demo") : ""), new Style(Color.Cyan1)),
            table,
            new Text(T("acc.summary", ConsoleRenderer.FormatBytes(report.TotalDownloadBytes), ConsoleRenderer.FormatBytes(report.TotalUploadBytes), report.Elapsed.ToString("c"), report.Rows.Count)),
            new Text(T("acc.share"), new Style(Color.Grey)),
            new Text(T(report.StoppedAt is null ? "acc.controlsRunning" : "acc.controls"), new Style(Color.Cyan1))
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
