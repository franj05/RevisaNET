// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;

namespace RevisaNET.Models;

public sealed record FlowKey(int ProcessId, string Protocol, IPAddress LocalAddress, int LocalPort,
    IPAddress? RemoteAddress, int RemotePort);

public sealed record ConnectionInfo(FlowKey Key, string State);
public sealed record TrafficSample(FlowKey Key, long DownloadBytes, long UploadBytes);
public sealed record ConnectionSnapshot(ConnectionInfo Connection, double DownloadBytesPerSecond, double UploadBytesPerSecond);
public sealed record ProcessSnapshot(int ProcessId, string Name, double DownloadBytesPerSecond,
    double UploadBytesPerSecond, double Percent, IReadOnlyList<ConnectionSnapshot> Connections)
{
    public long? IntervalDownloadBytes { get; init; }
    public long? IntervalUploadBytes { get; init; }
}

public sealed record NetworkSnapshot(DateTimeOffset Timestamp, double DownloadBytesPerSecond,
    double UploadBytesPerSecond, IReadOnlyList<ProcessSnapshot> Processes, long LostEvents = 0, string? Warning = null)
{
    // Preserve the exact monotonic sampling interval for session byte totals.
    public TimeSpan Interval { get; init; } = TimeSpan.FromSeconds(1);

    public static NetworkSnapshot Create(IEnumerable<TrafficSample> traffic, IEnumerable<ConnectionInfo> connections,
        TimeSpan elapsed, Func<int, string> processName, long lostEvents = 0, string? warning = null)
    {
        if (elapsed <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(elapsed));
        var intervalTraffic = traffic.ToArray();
        var byteTotals = intervalTraffic.GroupBy(x => x.Key.ProcessId).ToDictionary(g => g.Key,
            g => (Down: g.Sum(x => Math.Max(0, x.DownloadBytes)), Up: g.Sum(x => Math.Max(0, x.UploadBytes))));
        var rates = intervalTraffic.GroupBy(x => x.Key).ToDictionary(g => g.Key,
            g => (Down: g.Sum(x => Math.Max(0, x.DownloadBytes)) / elapsed.TotalSeconds,
                  Up: g.Sum(x => Math.Max(0, x.UploadBytes)) / elapsed.TotalSeconds));
        var all = connections.GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.First());
        foreach (var key in rates.Keys)
            all.TryAdd(key, new ConnectionInfo(key, key.Protocol == "UDP" ? "DATAGRAMA" : "TRAFICO"));
        double down = rates.Values.Sum(x => x.Down), up = rates.Values.Sum(x => x.Up);
        var processes = all.Values.GroupBy(x => x.Key.ProcessId).Select(g =>
        {
            var rows = g.Select(c =>
            {
                rates.TryGetValue(c.Key, out var rate);
                return new ConnectionSnapshot(c, rate.Down, rate.Up);
            }).OrderByDescending(x => x.DownloadBytesPerSecond).ThenByDescending(x => x.UploadBytesPerSecond).ToArray();
            var received = rows.Sum(x => x.DownloadBytesPerSecond);
            var sent = rows.Sum(x => x.UploadBytesPerSecond);
            return new ProcessSnapshot(g.Key, processName(g.Key), received, sent,
                down + up == 0 ? 0 : 100 * (received + sent) / (down + up), rows)
            {
                IntervalDownloadBytes = byteTotals.TryGetValue(g.Key, out var bytes) ? bytes.Down : 0,
                IntervalUploadBytes = byteTotals.TryGetValue(g.Key, out bytes) ? bytes.Up : 0
            };
        }).OrderByDescending(x => x.DownloadBytesPerSecond).ThenByDescending(x => x.UploadBytesPerSecond)
          .ThenBy(x => x.ProcessId).ToArray();
        return new NetworkSnapshot(DateTimeOffset.Now, down, up, processes, lostEvents, warning) { Interval = elapsed };
    }
}
