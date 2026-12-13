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
        var renderer = new ConsoleRenderer(security, false, true, null, dense: true);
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
    public void AccumulatedTopTenKeepsSummaryWithinTerminalWithLongNames(string language, int width, int height)
    {
        I18n.SetLanguage(language);
        var rows = Enumerable.Range(0, 15).Select(index => new ApplicationTotal($"exe:{index}",
            $"Aplicación-{index}-" + new string('x', 180), (100L - index) * 1234567, index * 456789L, 1000)).ToArray();
        var start = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        var report = new AccumulationReport(start, start.AddMinutes(3), TimeSpan.FromMinutes(3), Array.AsReadOnly(rows),
            rows.Sum(row => row.DownloadBytes), rows.Sum(row => row.UploadBytes), 0, null, false);
        string text = Render(AccumulationRenderer.Render(report), width);
        string[] lines = text.TrimEnd('\r', '\n').Replace("\r\n", "\n").Split('\n');
        Assert.True(lines.Length <= height, $"{lines.Length} líneas para altura {height}:\n{text}");
        Assert.Contains("Top 10", text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(10, Regex.Matches(text, @"(?m)^\s*(?:10|[1-9])\s+Aplicación-").Count);
        Assert.Contains(ConsoleRenderer.FormatBytes(report.TotalDownloadBytes), text);
        Assert.Contains(ConsoleRenderer.FormatBytes(report.TotalUploadBytes), text);
        Assert.Contains("15", text);
        Assert.DoesNotContain("acc.", text);
    }

    [Fact]
    public async Task LastDensePageReportsTheNumberOfRowsActuallyShown()
    {
        I18n.SetLanguage("es");
        var snapshot = ManyListeners();
        await using var security = new SecurityCheckerService(resolveDns: false);
        var renderer = new ConsoleRenderer(security, false, true, null, dense: true);
        Render(renderer.Render(snapshot, maxHeight: 24), 80);
        renderer.ChangePage(int.MaxValue);
        string lastPage = Render(renderer.Render(snapshot, maxHeight: 24), 80);
        int visible = Regex.Matches(lastPage, @"\[8\d{3}\]").Count;
        Assert.True(visible > 0 && visible < 7, lastPage);
        Assert.Contains($"{visible} de 100 procesos", lastPage);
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
