// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using RevisaNET.Models;

namespace RevisaNET.Services;

public enum AccumulationState { Idle, Running, Stopped }
public sealed record ApplicationTotal(string Key, string Name, long DownloadBytes, long UploadBytes, int ProcessCount);
public sealed record AccumulationReport(DateTimeOffset? StartedAt, DateTimeOffset? StoppedAt, TimeSpan Elapsed,
    IReadOnlyList<ApplicationTotal> Rows, long TotalDownloadBytes, long TotalUploadBytes,
    long LostEvents, string? Warning, bool Demo)
{
    public int RankingLimit { get; init; } = 30;
}

/// <summary>Stores application summaries, never packet histories or a UI-filtered/top-N subset.</summary>
public sealed class AccumulationSession(Func<int, string, ProcessIdentity> resolve, bool demo = false, int rankingLimit = 30)
{
    private sealed class Total(string key, string name)
    {
        public string Key { get; } = key;
        public string Name { get; } = name;
        public long Down;
        public long Up;
        public readonly HashSet<string> Instances = new(StringComparer.Ordinal);
    }
    private readonly int rankingLimit = rankingLimit > 0 ? rankingLimit : throw new ArgumentOutOfRangeException(nameof(rankingLimit));
    private readonly object gate = new();
    private readonly Dictionary<string, Total> applications = new(StringComparer.OrdinalIgnoreCase);
    private AccumulationState state;
    private DateTimeOffset? startedAt;
    private AccumulationReport? stoppedReport;
    private long previousLostEvents;
    private long lostEvents;
    private string? warning;
    public AccumulationState State { get { lock (gate) return state; } }

    public void Start(DateTimeOffset now, long lostEventsBaseline = 0)
    {
        lock (gate)
        {
            applications.Clear();
            startedAt = now;
            stoppedReport = null;
            previousLostEvents = Math.Max(0, lostEventsBaseline);
            lostEvents = 0;
            warning = null;
            state = AccumulationState.Running;
        }
    }

    public void Add(NetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        lock (gate)
        {
            if (state != AccumulationState.Running) return;
            foreach (var process in snapshot.Processes)
            {
                long down = process.IntervalDownloadBytes ?? EstimatedBytes(process.DownloadBytesPerSecond, snapshot.Interval);
                long up = process.IntervalUploadBytes ?? EstimatedBytes(process.UploadBytesPerSecond, snapshot.Interval);
                down = Math.Max(0, down);
                up = Math.Max(0, up);
                if (down == 0 && up == 0) continue;
                var identity = demo ? new ProcessIdentity($"demo:{process.ProcessId}", process.Name, $"demo:{process.ProcessId}")
                    : resolve(process.ProcessId, process.Name);
                if (!applications.TryGetValue(identity.Key, out var total))
                    applications[identity.Key] = total = new(identity.Key, identity.DisplayName);
                total.Down = checked(total.Down + down);
                total.Up = checked(total.Up + up);
                total.Instances.Add(identity.ProcessInstanceKey);
            }
            long currentLost = Math.Max(0, snapshot.LostEvents);
            // ETW exposes a cumulative counter. A reset starts a new counter rather than subtracting losses.
            lostEvents = checked(lostEvents + (currentLost >= previousLostEvents ? currentLost - previousLostEvents : currentLost));
            previousLostEvents = currentLost;
            if (!string.IsNullOrWhiteSpace(snapshot.Warning)) warning = snapshot.Warning;
        }
    }

    public AccumulationReport Snapshot(DateTimeOffset now)
    {
        lock (gate) return stoppedReport ?? CreateReport(now, null);
    }

    public AccumulationReport Stop(DateTimeOffset now)
    {
        lock (gate)
        {
            if (stoppedReport is not null) return stoppedReport;
            if (state == AccumulationState.Idle) return CreateReport(now, null);
            stoppedReport = CreateReport(now, now);
            state = AccumulationState.Stopped;
            return stoppedReport;
        }
    }

    private AccumulationReport CreateReport(DateTimeOffset now, DateTimeOffset? stoppedAt)
    {
        var rows = applications.Values.Select(x => new ApplicationTotal(x.Key, x.Name, x.Down, x.Up, x.Instances.Count))
            .OrderByDescending(x => x.DownloadBytes).ThenByDescending(x => x.UploadBytes)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Key, StringComparer.Ordinal).ToArray();
        var elapsed = startedAt is { } start && now > start ? now - start : TimeSpan.Zero;
        return new(startedAt, stoppedAt, elapsed, Array.AsReadOnly(rows), rows.Sum(x => x.DownloadBytes), rows.Sum(x => x.UploadBytes),
            lostEvents, warning, demo) { RankingLimit = rankingLimit };
    }

    private static long EstimatedBytes(double rate, TimeSpan interval)
    {
        if (!double.IsFinite(rate) || rate <= 0 || interval <= TimeSpan.Zero) return 0;
        return checked((long)Math.Round(rate * interval.TotalSeconds, MidpointRounding.AwayFromZero));
    }
}
