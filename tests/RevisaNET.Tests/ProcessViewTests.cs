// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Models;
using RevisaNET.Services;
using Spectre.Console;

namespace RevisaNET.Tests;

public sealed class ProcessViewTests
{
    [Fact]
    public void GroupedExecutablesSumRatesAndRetainRealPidsWithoutChangingCapture()
    {
        var snapshot = Capture();
        var grouped = ProcessView.Create(snapshot);
        Assert.Equal(2, grouped.Count);
        Assert.Equal("chrome", grouped[0].Name);
        Assert.Equal(new[] { 10, 11 }, grouped[0].ProcessIds);
        Assert.Equal(8192, grouped[0].DownloadBytesPerSecond);
        Assert.Equal(3072, grouped[0].UploadBytesPerSecond);
        Assert.Equal(snapshot.Processes.Where(p => p.ProcessId is 10 or 11).Sum(p => p.Percent), grouped[0].Percent);
        Assert.Equal(new[] { 10, 11 }, grouped[0].Connections.Select(c => c.Connection.Key.ProcessId).Order());
        Assert.Equal(3, snapshot.Processes.Count);
        Assert.Equal(3, ProcessView.Create(snapshot, groupByName: false).Count);
        Assert.Equal(new[] { 11 }, Assert.Single(ProcessView.Create(snapshot, detailPid: 11)).ProcessIds);
    }

    [Fact]
    public void IdleFilterKeepsEstablishedListenersAndAnyConnectionWithTraffic()
    {
        var rows = new[] { "TIME_WAIT", "UDP_ABIERTO", "ESTABLISHED", "LISTENING", "TIME_WAIT", "UDP_ABIERTO" }
            .Select((state, i) => new ConnectionInfo(new FlowKey(100 + i, state == "UDP_ABIERTO" ? "UDP" : "TCP",
                IPAddress.Loopback, 40000 + i, null, 0), state)).ToArray();
        var snapshot = NetworkSnapshot.Create(rows.Skip(4).Select(c => new TrafficSample(c.Key, 1, 0)), rows,
            TimeSpan.FromSeconds(1), pid => $"process-{pid}");
        Assert.Equal(new[] { 102, 103, 104, 105 }, ProcessView.Create(snapshot).SelectMany(p => p.ProcessIds).Order());
        Assert.Equal(6, ProcessView.Create(snapshot, showIdle: true).Count);
        Assert.Empty(ProcessView.Create(snapshot, detailPid: 100));
        Assert.Single(ProcessView.Create(snapshot, showIdle: true, detailPid: 100));
        Assert.Equal(6, snapshot.Processes.Count);
    }

    [Fact]
    public async Task ExportGroupsProcessesAndLabelsEveryConnectionPidWhileKeepingComputerTotals()
    {
        var snapshot = Capture();
        var stats = new SessionStatistics();
        stats.Add(snapshot);
        var report = new ExportSnapshot(snapshot, stats, true, false, null);
        var text = await TextReportExporter.BuildAsync(report);
        Assert.Contains("chrome\t10,11\t8,0 KB/s\t3,0 KB/s", text);
        Assert.Contains("PID 10\t", text);
        Assert.Contains("PID 11\t", text);
        Assert.Contains("Procesos exportados: 3", text);
        var expanded = await TextReportExporter.BuildAsync(report with { GroupByName = false });
        Assert.Contains("chrome\t10\t", expanded);
        Assert.Contains("CHROME\t11\t", expanded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GroupedDashboardKeepsAlertFromLowerTrafficPid(bool dense)
    {
        var clean = new FlowKey(10, "TCP", IPAddress.Loopback, 40100, IPAddress.Parse("1.1.1.1"), 443);
        var danger = clean with { ProcessId = 11, RemoteAddress = IPAddress.Parse("203.0.113.66") };
        var snapshot = NetworkSnapshot.Create([new(clean, 8192, 0), new(danger, 1, 0)], [],
            TimeSpan.FromSeconds(1), _ => "chrome");
        await using var checker = new SecurityCheckerService(resolveDns: false);
        using var output = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(output), Ansi = AnsiSupport.No });
        console.Profile.Width = 160;
        console.Write(new ConsoleRenderer(checker, true, true, null, dense).Render(snapshot));
        var text = output.ToString();
        Assert.Contains("ALERTA", text);
        Assert.Contains("203.0.113.66", text);
        Assert.Contains(dense ? "[2 PIDs]" : "PIDs 10, 11", text);
        Assert.Single(ProcessView.Create(snapshot));
        Assert.Contains("Procesos: 2", text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InventoryExportAppliesOptionalIdleFilterWithoutChangingCapture(bool showIdle)
    {
        var key = new FlowKey(10, "TCP", IPAddress.Loopback, 40100, IPAddress.Parse("1.1.1.1"), 59999);
        var snapshot = NetworkSnapshot.Create([], [new(key, "TIME_WAIT"), new(key with { RemotePort = 443 }, "ESTABLISHED")],
            TimeSpan.FromSeconds(1), _ => "chrome");
        var report = new ExportSnapshot(snapshot, new SessionStatistics(), true, true, null) { ShowIdle = showIdle };
        var text = await TextReportExporter.BuildAsync(report);
        Assert.Equal(showIdle, text.Contains("59999"));
        Assert.Contains($"Conexiones exportadas: {(showIdle ? 2 : 1)}", text);
        Assert.Equal(2, snapshot.Processes.Single().Connections.Count);
    }

    private static NetworkSnapshot Capture()
    {
        RevisaNET.Localization.I18n.SetLanguage("es");
        var keys = new[] { 10, 11, 12 }.Select(pid => new FlowKey(pid, "TCP", IPAddress.Loopback,
            40000 + pid, IPAddress.Parse("1.1.1.1"), 443)).ToArray();
        return NetworkSnapshot.Create([new(keys[0], 4096, 1024), new(keys[1], 4096, 2048), new(keys[2], 6144, 0)],
            keys.Select(k => new ConnectionInfo(k, "ESTABLISHED")), TimeSpan.FromSeconds(1),
            pid => pid == 10 ? "chrome" : pid == 11 ? "CHROME" : "downloader");
    }
}
