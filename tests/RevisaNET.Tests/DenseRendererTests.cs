// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Text.RegularExpressions;
using RevisaNET.Localization;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET.Tests;

public sealed class DenseRendererTests
{
    [Theory]
    [InlineData("es", 80, 24)]
    [InlineData("en", 80, 24)]
    [InlineData("es", 120, 40)]
    [InlineData("en", 120, 40)]
    [InlineData("es", 160, 45)]
    [InlineData("en", 160, 45)]
    [InlineData("es", 200, 60)]
    [InlineData("en", 200, 60)]
    public async Task DenseListenerRowsKeepFirstProcessAndStatisticsWithinTerminal(string language, int width, int height)
    {
        I18n.SetLanguage(language);
        var snapshot = ManyListeners();
        var statistics = new SessionStatistics();
        statistics.Add(snapshot);
        await using var security = new SecurityCheckerService(resolveDns: false);
        var renderer = new ConsoleRenderer(security, false, true, null, dense: true, groupByName: false);
        string text = Render(renderer.Render(snapshot, statistics, maxHeight: height), width);
        Assert.Contains("[8000]", text);
        Assert.Contains(language == "es" ? "Estadísticas" : "statistics", text);
        Assert.Contains(language == "es" ? "Menú" : "Menu", text);
        string[] lines = text.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n');
        Assert.True(lines.Length <= height, $"{lines.Length} líneas para altura {height}:\n{text}");
        Assert.All(lines, line => Assert.True(line.Length <= width, $"Línea excede {width}: {line}"));
        if (height > 24) Assert.True(Regex.Matches(text, @"\[8\d{3}\]").Count > 10, text);
    }

    [Theory]
    [InlineData("es", 80, 24)]
    [InlineData("en", 80, 24)]
    [InlineData("es", 120, 40)]
    [InlineData("en", 120, 40)]
    [InlineData("es", 160, 45)]
    [InlineData("en", 160, 45)]
    [InlineData("es", 200, 60)]
    [InlineData("en", 200, 60)]
    public void AccumulatedTopThirtyPagesKeepSummaryWithinTerminalWithLongNames(string language, int width, int height)
    {
        I18n.SetLanguage(language);
        var rows = Enumerable.Range(0, 45).Select(index => new ApplicationTotal($"exe:{index}",
            $"Aplicación-{index}-" + new string('x', 180), (100L - index) * 1234567, index * 456789L, 1000)).ToArray();
        var start = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        var report = new AccumulationReport(start, start.AddMinutes(3), TimeSpan.FromMinutes(3), Array.AsReadOnly(rows),
            rows.Sum(row => row.DownloadBytes), rows.Sum(row => row.UploadBytes), 0, null, false);
        var ranks = new List<int>();
        int pageCount = AccumulationRenderer.GetPageCount(report, width, height);
        for (int page = 0; page < pageCount; page++)
        {
            string text = Render(AccumulationRenderer.Render(report, page: page, maxHeight: height), width);
            string[] lines = text.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n');
            Assert.True(lines.Length <= height, $"{lines.Length} líneas para altura {height}:\n{text}");
            Assert.All(lines, line => Assert.True(line.Length <= width, line));
            Assert.Contains("Top 30", text, StringComparison.OrdinalIgnoreCase);
            ranks.AddRange(Regex.Matches(text, @"(?m)^\s*(\d+)\s+Aplicación-").Select(match => int.Parse(match.Groups[1].Value)));
            Assert.Contains(ConsoleRenderer.FormatBytes(report.TotalDownloadBytes), text);
            Assert.Contains(ConsoleRenderer.FormatBytes(report.TotalUploadBytes), text);
            Assert.Contains("45", text);
            Assert.Contains('█', text);
            Assert.Contains('%', text);
            Assert.DoesNotContain("acc.", text);
        }
        Assert.Equal(Enumerable.Range(1, 30), ranks);
    }

    [Theory]
    [InlineData("es", 80, 24)]
    [InlineData("en", 80, 24)]
    [InlineData("es", 120, 40)]
    [InlineData("en", 120, 40)]
    [InlineData("es", 160, 45)]
    [InlineData("en", 160, 45)]
    [InlineData("es", 200, 60)]
    [InlineData("en", 200, 60)]
    public async Task DenseUsageBarKeepsOneHundredPercentAndPidVisible(string language, int width, int height)
    {
        I18n.SetLanguage(language);
        var key = new FlowKey(42, "TCP", IPAddress.Loopback, 40000, IPAddress.Parse("1.1.1.1"), 443);
        var snapshot = NetworkSnapshot.Create([new(key, 4096, 512)], [], TimeSpan.FromSeconds(1), _ => "Programa consumidor");
        await using var security = new SecurityCheckerService(resolveDns: false);
        var renderer = new ConsoleRenderer(security, false, true, null, dense: true, groupByName: false);
        string text = Render(renderer.Render(snapshot, maxHeight: height), width);
        Assert.Contains("[42]", text);
        Assert.Contains(100.0.ToString("0.0", I18n.Culture) + "%", text);
        Assert.Contains("████", text);
        Assert.True(text.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n').Length <= height, text);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public void AccumulatedWarningsAndLastPageStayVisibleAtEightyByTwentyFour(string language)
    {
        I18n.SetLanguage(language);
        var rows = Enumerable.Range(0, 35).Select(index => new ApplicationTotal($"app:{index}", $"Aplicación-{index}", 1000 - index, 5, 1)).ToArray();
        var report = new AccumulationReport(DateTimeOffset.UtcNow.AddMinutes(-1), null, TimeSpan.FromMinutes(1),
            rows, rows.Sum(x => x.DownloadBytes), rows.Sum(x => x.UploadBytes), 2, new string('x', 200), false);
        int pages = AccumulationRenderer.GetPageCount(report, 80, 24);
        string first = Render(AccumulationRenderer.Render(report, page: 0, maxHeight: 24), 80);
        string last = Render(AccumulationRenderer.Render(report, page: int.MaxValue, maxHeight: 24), 80);
        Assert.Contains("Aplicación-0", first);
        Assert.Contains("30", last);
        Assert.Contains(language == "es" ? $"Página {pages}/{pages}" : $"Page {pages}/{pages}", last);
        Assert.DoesNotContain("Aplicación-30", last);
        Assert.True(first.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n').Length <= 24, first);
        Assert.True(last.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n').Length <= 24, last);
    }

    [Fact]
    public async Task LastDensePageReportsTheNumberOfRowsActuallyShown()
    {
        I18n.SetLanguage("es");
        var snapshot = ManyListeners();
        await using var security = new SecurityCheckerService(resolveDns: false);
        var renderer = new ConsoleRenderer(security, false, true, null, dense: true, groupByName: false);
        Render(renderer.Render(snapshot, maxHeight: 24), 80);
        renderer.ChangePage(int.MaxValue);
        string lastPage = Render(renderer.Render(snapshot, maxHeight: 24), 80);
        int visible = Regex.Matches(lastPage, @"\[8\d{3}\]").Count;
        Assert.True(visible > 0 && visible < 7, lastPage);
        Assert.Contains($"{visible} de 100 procesos", lastPage);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(50)]
    [InlineData(100)]
    public void ConfiguredRankingLimitControlsEveryPageAndExportWithoutDroppingTotals(int limit)
    {
        I18n.SetLanguage("es");
        var session = new AccumulationSession((pid, name) => new($"pid:{pid}", name, $"pid:{pid}"), rankingLimit: limit);
        var start = DateTimeOffset.UtcNow;
        session.Start(start);
        session.Add(new NetworkSnapshot(start, 0, 0, Enumerable.Range(1, 60).Select(i =>
            new ProcessSnapshot(i, $"UniqueApp{i:000}END", 0, 0, 0, []) { IntervalDownloadBytes = 100 - i, IntervalUploadBytes = 1 }).ToArray()));
        var report = session.Stop(start.AddSeconds(1));
        Assert.Equal(limit, report.RankingLimit);
        Assert.Equal(60, report.Rows.Count);
        int visible = Math.Min(limit, 60);
        int pages = AccumulationRenderer.GetPageCount(report, 120, 24);
        var names = new List<string>();
        for (int page = 0; page < pages; page++)
        {
            string text = Render(AccumulationRenderer.Render(report, page: page, maxHeight: 24), 120);
            Assert.Contains($"TOP {limit}", text);
            names.AddRange(Regex.Matches(text, @"UniqueApp\d{3}END").Select(m => m.Value));
            Assert.Contains(ConsoleRenderer.FormatBytes(report.TotalDownloadBytes), text);
        }
        Assert.Equal(report.Rows.Take(visible).Select(r => r.Name), names);
        string exported = TextReportExporter.BuildAccumulated(report);
        Assert.Contains($"TOP {limit}", exported);
        Assert.Equal(2, Regex.Matches(exported, report.Rows[visible - 1].Name).Count);
        if (visible < 60) Assert.Single(Regex.Matches(exported, report.Rows[visible].Name));
        Assert.Contains(report.Rows.Last().Name, exported);
    }

    private static NetworkSnapshot ManyListeners()
    {
        var sockets = Enumerable.Range(0, 100).Select(index => new ConnectionInfo(
            new FlowKey(8000 + index, "TCP", IPAddress.Any, 40000 + index, null, 0), "LISTENING"));
        return NetworkSnapshot.Create([], sockets, TimeSpan.FromSeconds(1), pid => $"Programa-{pid}-" + new string('x', 100));
    }

    private static string Render(Spectre.Console.Rendering.IRenderable renderable, int width)
    {
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = width;
        console.Write(renderable);
        return output.ToString();
    }
}
