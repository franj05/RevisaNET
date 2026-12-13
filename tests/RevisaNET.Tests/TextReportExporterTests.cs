// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using RevisaNET.Localization;
using RevisaNET.Models;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class TextReportExporterTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "RevisaNET-export-tests-" + Guid.NewGuid().ToString("N"));

    public TextReportExporterTests() => Directory.CreateDirectory(directory);

    [Fact]
    public async Task CurrentReportIncludesEveryProcessAndFullUnicodeNamesWithoutAnsi()
    {
        I18n.SetLanguage("es");
        var report = CurrentReport();
        string text = await TextReportExporter.BuildAsync(report);
        foreach (var process in report.Snapshot.Processes) Assert.Contains(process.Name, text);
        Assert.Contains("PID", text);
        Assert.Contains("203.0.113.50:1024", text);
        Assert.DoesNotContain('\u001b', text);
        Assert.Contains("fin-del-nombre-ñ", text);
    }

    [Fact]
    public async Task CurrentExportUsesUtf8AndNeverOverwritesAnExistingFile()
    {
        var report = CurrentReport();
        string path = Path.Combine(directory, "procesos-ñ.txt");
        await TextReportExporter.ExportAsync(report, path);
        byte[] original = await File.ReadAllBytesAsync(path);
        Assert.True(original.Length > 3);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, original.Take(3).ToArray());
        Assert.Contains("fin-del-nombre-ñ", Encoding.UTF8.GetString(original));
        await Assert.ThrowsAnyAsync<IOException>(() => TextReportExporter.ExportAsync(report, path));
        Assert.Equal(original, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task CurrentReportRespectsSelectedPidButKeepsItsFullConnectionDetails()
    {
        var all = CurrentReport();
        int pid = all.Snapshot.Processes.Last().ProcessId;
        var selected = all with { ProcessId = pid };
        string text = await TextReportExporter.BuildAsync(selected);
        Assert.Contains(all.Snapshot.Processes.Last().Name, text);
        Assert.DoesNotContain(all.Snapshot.Processes.First().Name, text);
        Assert.Contains("203.0.113.50:1024", text);
        Assert.Contains("ESTABLISHED", text);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public void AccumulatedReportIncludesTopThirtyAndAllRemainingUntruncatedNames(string language)
    {
        I18n.SetLanguage(language);
        var report = AccumulatedReport();
        string text = TextReportExporter.BuildAccumulated(report);
        foreach (var app in report.Rows) Assert.Contains(app.Name, text);
        Assert.Contains(report.Rows.Last().Name, text);
        Assert.Equal(2, Regex.Matches(text, Regex.Escape(report.Rows.First().Name)).Count);
        Assert.Equal(2, Regex.Matches(text, Regex.Escape(report.Rows[29].Name)).Count);
        Assert.Single(Regex.Matches(text, Regex.Escape(report.Rows[30].Name)));
        Assert.Single(Regex.Matches(text, Regex.Escape(report.Rows.Last().Name)));
        Assert.DoesNotContain('\u001b', text);
        Assert.Contains("fin-del-nombre-ñ", text);
        Assert.DoesNotContain("acc.", text);
        Assert.DoesNotContain("export.", text);
    }

    [Fact]
    public async Task AccumulatedExportNeverOverwritesAndWritesTheCompleteUtf8Report()
    {
        var report = AccumulatedReport();
        string path = Path.Combine(directory, "acumulado.txt");
        await TextReportExporter.ExportAccumulatedAsync(report, path);
        byte[] original = await File.ReadAllBytesAsync(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, original.Take(3).ToArray());
        Assert.Contains(report.Rows.Last().Name, Encoding.UTF8.GetString(original));
        await Assert.ThrowsAnyAsync<IOException>(() => TextReportExporter.ExportAccumulatedAsync(report, path));
        Assert.Equal(original, await File.ReadAllBytesAsync(path));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelledExportDoesNotLeavePartialOrTemporaryFiles(bool accumulated)
    {
        string path = Path.Combine(directory, "cancelado.txt");
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => accumulated
            ? TextReportExporter.ExportAccumulatedAsync(AccumulatedReport(), path, stop.Token)
            : TextReportExporter.ExportAsync(CurrentReport(), path, stop.Token));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFiles(directory));
    }

    [Fact]
    public void AccumulatedExportPreservesIntegerBytesBeyondDoublePrecision()
    {
        var source = AccumulatedReport();
        var row = new ApplicationTotal("exe:exact", "Exact bytes", 9_007_199_254_740_993, 1, 1);
        var report = source with
        {
            Rows = Array.AsReadOnly(new[] { row }),
            TotalDownloadBytes = row.DownloadBytes,
            TotalUploadBytes = row.UploadBytes
        };
        Assert.Contains("\t9007199254740993\t1\t9007199254740994\t", TextReportExporter.BuildAccumulated(report));
    }

    private static ExportSnapshot CurrentReport()
    {
        var keys = Enumerable.Range(0, 35).Select(index => new FlowKey(7000 + index, "TCP", IPAddress.Parse("192.168.1.5"),
            40000 + index, IPAddress.Parse("203.0.113.50"), 1024)).ToArray();
        var snapshot = NetworkSnapshot.Create(keys.Select((key, index) => new TrafficSample(key, (100 - index) * 1024, index * 512)),
            keys.Select(key => new ConnectionInfo(key, "ESTABLISHED")), TimeSpan.FromSeconds(1.7), Name);
        var statistics = new SessionStatistics();
        statistics.Add(snapshot);
        return new(snapshot, statistics, true, false, null);
    }

    private static AccumulationReport AccumulatedReport()
    {
        var rows = Enumerable.Range(0, 35).Select(index => new ApplicationTotal($"exe:C:\\Apps\\{index}\\tool.exe", Name(7000 + index),
            (100L - index) * 1024, index * 512L, 2)).ToArray();
        var start = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        return new(start, start.AddMinutes(2), TimeSpan.FromMinutes(2), Array.AsReadOnly(rows), rows.Sum(row => row.DownloadBytes),
            rows.Sum(row => row.UploadBytes), 3, null, true);
    }

    private static string Name(int pid) => $"Aplicación-{pid}-" + new string('x', 240) + "-fin-del-nombre-ñ";

    public void Dispose()
    {
        string resolved = Path.GetFullPath(directory);
        string allowedPrefix = Path.Combine(Path.GetTempPath(), "RevisaNET-export-tests-");
        if (resolved.StartsWith(allowedPrefix, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
            Directory.Delete(resolved, true);
    }
}
