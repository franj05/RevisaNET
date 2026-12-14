// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET.Tests;

public sealed class RendererTests
{
    [Fact]
    public async Task RealLocalListMatchIsLabeledDangerousWithoutProviderOrDns()
    {
        var key = new FlowKey(50, "TCP", IPAddress.Loopback, 50000, IPAddress.Parse("193.47.62.152"), 443);
        var snapshot = NetworkSnapshot.Create([new TrafficSample(key, 1024, 512)], [], TimeSpan.FromSeconds(1), _ => "Proceso de prueba");
        await using var checker = new SecurityCheckerService(resolveDns: false);
        var renderer = new ConsoleRenderer(checker, false, true, null);
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = 240;
        console.Write(renderer.Render(snapshot));
        Assert.Contains("IP PELIGROSA", output.ToString());
        Assert.Contains(checker.Get(key.RemoteAddress).Source!, output.ToString());
    }

    [Theory]
    [InlineData(80)]
    [InlineData(120)]
    [InlineData(160)]
    public async Task StatisticsFollowProcessListAtEverySupportedWidth(int width)
    {
        var snapshot = DemoData.Create(0);
        var statistics = new SessionStatistics();
        statistics.Add(snapshot);
        await using var service = new SecurityCheckerService(null, false);
        var renderer = new ConsoleRenderer(service, true, true, null);
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = width;
        console.Write(renderer.Render(snapshot, statistics));
        var text = output.ToString();
        Assert.True(text.IndexOf("Estadísticas", StringComparison.Ordinal) > text.IndexOf("PID 4400", StringComparison.Ordinal));
        Assert.Contains("Bajada total:", text);
        Assert.Contains("Subida total:", text);
        Assert.Contains("Descargado:", text);
        Assert.Contains("Subido:", text);
        Assert.Contains("Conexiones: 4", text);
        Assert.Contains("TCP: 3", text);
        Assert.Contains("UDP: 1", text);
        Assert.Contains("Establecidas: 2", text);
        Assert.Contains("En escucha: 1", text);
        Assert.DoesNotContain("--details", text);
        Assert.DoesNotContain("--all", text);
        Assert.All(text.Split(Environment.NewLine), line => Assert.True(line.Length <= width, $"Línea excede {width}: {line}"));
    }

    [Fact]
    public async Task DetailViewKeepsStatisticsForWholeComputerAndLabelsFrozenCapture()
    {
        var snapshot = DemoData.Create(0);
        var statistics = new SessionStatistics();
        statistics.Add(snapshot);
        await using var service = new SecurityCheckerService(null, false);
        var renderer = new ConsoleRenderer(service, true, true, 4300);
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = 160;
        console.Write(renderer.Render(snapshot, statistics, paused: true));
        var text = output.ToString();
        Assert.Contains("PID 4300", text);
        Assert.DoesNotContain("PID 4100", text);
        Assert.Contains("Conexiones: 4", text);
        Assert.Contains("VISTA CONGELADA", text);
        Assert.Contains("la captura continúa", text);
    }

    [Theory]
    [InlineData(80)]
    [InlineData(120)]
    [InlineData(160)]
    public async Task ShortTerminalKeepsLeaderAndFooterVisible(int width)
    {
        var demo = DemoData.Create(0);
        var processes = Enumerable.Range(0, 20).Select(i => demo.Processes[0] with
        {
            ProcessId = 5000 + i,
            Name = "Aplicación de consumo prolongado " + i
        }).ToArray();
        var snapshot = demo with { Processes = processes };
        var statistics = new SessionStatistics();
        statistics.Add(snapshot);
        await using var service = new SecurityCheckerService(null, false);
        var renderer = new ConsoleRenderer(service, true, false, null, groupByName: false);
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = width;
        console.Write(renderer.Render(snapshot, statistics, paused: true, maxHeight: 24));
        var text = output.ToString();
        Assert.Contains("VISTA CONGELADA", text);
        Assert.Contains("PID 5000", text);
        Assert.Contains("Estadísticas", text);
        Assert.Contains("de 20 procesos", text);
        Assert.Contains("Menú / detalles", text);
        Assert.True(text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length <= 24, text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AllProcessesAndDetailedConnectionsArePagedInShortTerminal(bool detail)
    {
        var initial = DemoData.Create(0);
        var template = initial.Processes[0];
        var connections = Enumerable.Range(0, 12).Select(i => template.Connections[0] with
        {
            Connection = template.Connections[0].Connection with
            {
                Key = template.Connections[0].Connection.Key with { RemotePort = 6000 + i }
            }
        }).ToArray();
        var snapshot = initial with { Processes = detail
            ? [template with { Connections = connections }]
            : Enumerable.Range(0, 12).Select(i => template with { ProcessId = 5000 + i }).ToArray() };
        await using var service = new SecurityCheckerService(null, false);
        var renderer = new ConsoleRenderer(service, true, true, detail ? template.ProcessId : null, groupByName: false);
        string Project()
        {
            using var output = new StringWriter();
            var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
            console.Profile.Width = 80;
            console.Write(renderer.Render(snapshot, new SessionStatistics(), maxHeight: 24));
            return output.ToString();
        }
        var first = Project();
        Assert.Contains("Página 1/", first);
        Assert.Contains("Siguiente", first);
        Assert.True(first.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length <= 24, first);
        if (detail) Assert.Contains("6000", first);
        else Assert.Contains("PID 5000", first);
        renderer.ChangePage(1);
        var second = Project();
        Assert.Contains("Página 2/", second);
        if (detail) { Assert.Contains("6001", second); Assert.DoesNotContain("6000", second); }
        else { Assert.Contains("PID 5004", second); Assert.DoesNotContain("PID 5000", second); }
        renderer.ChangePage(-100);
        Assert.Equal(0, renderer.Page);
        renderer.ChangePage(100);
        Assert.InRange(renderer.Page, 1, 11);
        _ = Project();
    }

    [Fact]
    public async Task ProcessNamesArePrintedAsLiteralTextAndAlertIsExplicitlySimulated()
    {
        var key = new FlowKey(1, "TCP", IPAddress.Loopback, 50000, IPAddress.Parse("203.0.113.66"), 443);
        var snapshot = NetworkSnapshot.Create([new TrafficSample(key, 2048, 0)], [], TimeSpan.FromSeconds(1),
            _ => "[red]app[/] [broken]");
        await using var service = new SecurityCheckerService(null, false);
        var renderer = new ConsoleRenderer(service, true, true, null);
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = 240;
        console.Write(renderer.Render(snapshot));
        var text = output.ToString();
        Assert.Contains("[red]app[/] [broken]", text);
        Assert.Contains("SIMULADA", text);
        Assert.Contains("ALERTA", text);
    }
}
