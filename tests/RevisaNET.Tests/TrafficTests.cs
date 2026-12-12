// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Models;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class TrafficTests
{
    private static FlowKey Flow(int pid, int port = 443) => new(pid, "TCP", IPAddress.Loopback, 50000,
        IPAddress.Parse("1.1.1.1"), port);

    [Fact]
    public void SamplingUsesElapsedTimeAndDownloadThenUploadOrdering()
    {
        var snapshot = NetworkSnapshot.Create(new[]
        {
            new TrafficSample(Flow(1), 100, 100000),
            new TrafficSample(Flow(2), 200, 0),
            new TrafficSample(Flow(3), 200, 20)
        }, new[] { new ConnectionInfo(Flow(4), "LISTENING") }, TimeSpan.FromSeconds(2), p => $"PID {p}");

        Assert.Equal(new[] { 3, 2, 1, 4 }, snapshot.Processes.Select(p => p.ProcessId));
        Assert.Equal(250d, snapshot.DownloadBytesPerSecond);
        Assert.Equal(50010d, snapshot.UploadBytesPerSecond);
        Assert.Equal(100d, snapshot.Processes.Sum(p => p.Percent), 8);
        Assert.Equal(0d, snapshot.Processes.Single(p => p.ProcessId == 4).Percent);
    }

    [Fact]
    public async Task ConcurrentDrainsNeverLoseOrRepeatBytes()
    {
        var accumulator = new TrafficAccumulator();
        const int producers = 6, events = 20000;
        var jobs = Enumerable.Range(0, producers).Select(p => Task.Run(() =>
        {
            for (int i = 0; i < events; i++) accumulator.Add(Flow(p), 13, i % 2 == 0);
        })).ToArray();
        long down = 0, up = 0;
        void Drain()
        {
            foreach (var sample in accumulator.Drain())
            { down += sample.DownloadBytes; up += sample.UploadBytes; }
        }
        while (jobs.Any(t => !t.IsCompleted)) { Drain(); await Task.Yield(); }
        await Task.WhenAll(jobs);
        Drain();
        Assert.Equal(producers * events / 2 * 13L, down);
        Assert.Equal(producers * events / 2 * 13L, up);
        Assert.Empty(accumulator.Drain());
    }

    [Fact]
    public void ZeroTrafficAndDuplicateConnectionsProduceOneIdleRow()
    {
        var connection = new ConnectionInfo(Flow(8), "ESTABLISHED");
        var snapshot = NetworkSnapshot.Create([], [connection, connection], TimeSpan.FromSeconds(1), _ => "idle");
        var process = Assert.Single(snapshot.Processes);
        Assert.Single(process.Connections);
        Assert.Equal(0d, process.Percent);
        Assert.Equal(0d, snapshot.DownloadBytesPerSecond);
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkSnapshot.Create([], [], TimeSpan.Zero, _ => ""));
    }
}
