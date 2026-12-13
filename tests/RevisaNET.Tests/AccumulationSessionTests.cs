// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Diagnostics;
using RevisaNET.Models;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class AccumulationSessionTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
    private static ProcessSnapshot Process(int pid, string name, long down, long up) => new(pid, name, 0, 0, 0, [])
    { IntervalDownloadBytes = down, IntervalUploadBytes = up };
    private static NetworkSnapshot Frame(params ProcessSnapshot[] rows) => new(Start, 0, 0, rows);
    private static ProcessIdentity PerPid(int pid, string name) => new($"pid:{pid}", name, $"pid:{pid}");

    [Fact]
    public void IdleAndStoppedSamplesDoNotAccumulateAndStopIsIdempotent()
    {
        var session = new AccumulationSession(PerPid);
        session.Add(Frame(Process(1, "app", 100, 30)));
        Assert.Equal(AccumulationState.Idle, session.State);
        Assert.Empty(session.Stop(Start).Rows);
        session.Start(Start);
        session.Add(Frame(Process(1, "app", 100, 30)));
        var report = session.Stop(Start.AddSeconds(3));
        session.Add(Frame(Process(2, "other", 999, 999)));
        Assert.Same(report, session.Stop(Start.AddHours(2)));
        Assert.Equal(AccumulationState.Stopped, session.State);
        Assert.Equal(TimeSpan.FromSeconds(3), report.Elapsed);
        Assert.Equal(100, report.TotalDownloadBytes);
        Assert.Equal(30, report.TotalUploadBytes);
    }

    [Fact]
    public void AccumulatesExactIntegersAndKeepsClosedApplicationsAndUnfilteredRows()
    {
        var session = new AccumulationSession(PerPid);
        session.Start(Start);
        const long beyondDoublePrecision = 9_007_199_254_740_993;
        session.Add(Frame(Process(1, "closed", beyondDoublePrecision, 20), Process(2, "idle", 0, 0)));
        session.Add(Frame(Process(3, "current", 50, 300)));
        var report = session.Snapshot(Start.AddSeconds(2));
        Assert.Equal(new[] { "closed", "current" }, report.Rows.Select(x => x.Name));
        Assert.Equal(beyondDoublePrecision + 50, report.TotalDownloadBytes);
        Assert.Equal(320, report.TotalUploadBytes);
        Assert.Equal(beyondDoublePrecision, report.Rows[0].DownloadBytes);
    }

    [Fact]
    public void GroupsMultiplePidsByExecutableAndCountsProcessInstancesOnlyOnce()
    {
        var session = new AccumulationSession((pid, _) => new(pid == 1 ? @"exe:C:\App.exe" : @"EXE:c:\app.EXE", "Application", $"instance:{pid}"));
        session.Start(Start);
        session.Add(Frame(Process(1, "a", 100, 20), Process(2, "a", 200, 30)));
        session.Add(Frame(Process(1, "a", 40, 2)));
        var row = Assert.Single(session.Snapshot(Start.AddSeconds(2)).Rows);
        Assert.Equal(340, row.DownloadBytes);
        Assert.Equal(52, row.UploadBytes);
        Assert.Equal(2, row.ProcessCount);
    }

    [Fact]
    public void ManualSnapshotsUseTheirOwnIntervalsAndExactZeroDoesNotFallBackToRate()
    {
        var session = new AccumulationSession(PerPid);
        session.Start(Start);
        session.Add(Frame(new ProcessSnapshot(1, "manual", 10, 3, 0, [])) with { Interval = TimeSpan.FromSeconds(2.5) });
        session.Add(Frame(new ProcessSnapshot(1, "manual", 99, 99, 0, [])
        { IntervalDownloadBytes = 0, IntervalUploadBytes = 0 }));
        var report = session.Stop(Start.AddSeconds(4));
        Assert.Equal(25, report.TotalDownloadBytes);
        Assert.Equal(8, report.TotalUploadBytes);
    }

    [Fact]
    public void ReportIsImmutableAcrossAddAndNewStartAndAllRowsRemainAvailableForTopTen()
    {
        var session = new AccumulationSession(PerPid);
        session.Start(Start);
        session.Add(Frame(Enumerable.Range(1, 12).Select(i => Process(i, $"app{i:00}", i, 0)).ToArray()));
        var old = session.Snapshot(Start.AddSeconds(1));
        session.Add(Frame(Process(12, "app12", 1000, 0)));
        Assert.Equal(12, old.Rows.Count);
        Assert.Equal(12, old.Rows[0].DownloadBytes);
        Assert.Equal(10, old.Rows.Take(10).Count());
        var stopped = session.Stop(Start.AddSeconds(2));
        session.Start(Start.AddHours(1));
        Assert.Empty(session.Snapshot(Start.AddHours(1)).Rows);
        Assert.Equal(1078, stopped.TotalDownloadBytes);
        Assert.Equal(78, old.TotalDownloadBytes);
        Assert.Throws<NotSupportedException>(() => ((IList<ApplicationTotal>)old.Rows).Clear());
    }

    [Fact]
    public void OrderingUsesDownloadedThenUploadedThenNameAndLossCounterUsesDeltas()
    {
        var session = new AccumulationSession(PerPid);
        session.Start(Start, lostEventsBaseline: 10);
        session.Add(Frame(Process(1, "beta", 50, 9), Process(2, "Alpha", 50, 9), Process(3, "upload", 49, 999))
            with { LostEvents = 12, Warning = "partial" });
        session.Add(Frame() with { LostEvents = 15 });
        session.Add(Frame() with { LostEvents = 1 });
        var report = session.Stop(Start.AddSeconds(3));
        Assert.Equal(new[] { "Alpha", "beta", "upload" }, report.Rows.Select(x => x.Name));
        Assert.Equal(6, report.LostEvents);
        Assert.Equal("partial", report.Warning);
    }

    [Fact]
    public void DemoIdentitiesNeverInspectOperatingSystemProcesses()
    {
        var session = new AccumulationSession((_, _) => throw new InvalidOperationException("Must not inspect real processes"), demo: true);
        session.Start(Start);
        session.Add(Frame(Process(4100, "Example", 100, 0)));
        var report = session.Stop(Start.AddSeconds(1));
        Assert.True(report.Demo);
        Assert.Equal("demo:4100", Assert.Single(report.Rows).Key);
    }

    [Fact]
    public void FactoryPreservesRawProcessBytesBeyondDoublePrecision()
    {
        const long exact = 9_007_199_254_740_993;
        var flow = new FlowKey(123, "TCP", System.Net.IPAddress.Loopback, 50000, System.Net.IPAddress.Parse("1.1.1.1"), 443);
        var snapshot = NetworkSnapshot.Create([new TrafficSample(flow, exact, 7)], [], TimeSpan.FromSeconds(1.7), _ => "app");
        var session = new AccumulationSession(PerPid);
        session.Start(Start);
        session.Add(snapshot);
        var report = session.Stop(Start.AddSeconds(2));
        Assert.Equal(exact, snapshot.Processes[0].IntervalDownloadBytes);
        Assert.Equal(exact, report.TotalDownloadBytes);
        Assert.Equal(7, report.TotalUploadBytes);
    }

    [Fact]
    public async Task ConcurrentReadsObserveConsistentImmutableSummaries()
    {
        var session = new AccumulationSession(PerPid);
        session.Start(Start);
        var writer = Task.Run(async () =>
        {
            for (int i = 0; i < 2000; i++)
            {
                session.Add(Frame(Process(1, "app", 1, 2)));
                if (i % 16 == 0) await Task.Yield();
            }
        });
        var reader = Task.Run(async () =>
        {
            for (int i = 0; i < 2000; i++)
            {
                var report = session.Snapshot(Start.AddSeconds(1));
                Assert.Equal(report.TotalDownloadBytes, report.Rows.Sum(x => x.DownloadBytes));
                Assert.Equal(report.TotalUploadBytes, report.Rows.Sum(x => x.UploadBytes));
                Assert.Equal(2 * report.TotalDownloadBytes, report.TotalUploadBytes);
                if (i % 16 == 0) await Task.Yield();
            }
        });
        await Task.WhenAll(writer, reader);
        var final = session.Stop(Start.AddSeconds(3));
        Assert.Equal(2000, final.TotalDownloadBytes);
        Assert.Equal(4000, final.TotalUploadBytes);
        Assert.Equal(1, Assert.Single(final.Rows).ProcessCount);
    }
}

public sealed class ProcessIdentityResolverTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SameExecutableGroupsCaseInsensitivelyButPidReuseHasNewProcessInstance()
    {
        var metadata = new Dictionary<int, ProcessIdentityMetadata?>
        {
            [1] = new(Started, @"C:\Apps\Browser.exe"),
            [2] = new(Started.AddSeconds(1), @"c:\apps\browser.EXE")
        };
        var resolver = new ProcessIdentityResolver(pid => metadata[pid]);
        var first = resolver.Resolve(1, "Browser");
        var second = resolver.Resolve(2, "Browser");
        Assert.Equal(first.Key, second.Key);
        Assert.NotEqual(first.ProcessInstanceKey, second.ProcessInstanceKey);
        metadata[1] = new(Started.AddHours(1), @"C:\Other\Different.exe");
        var reused = resolver.Resolve(1, "Different");
        Assert.NotEqual(first.Key, reused.Key);
        Assert.NotEqual(first.ProcessInstanceKey, reused.ProcessInstanceKey);
    }

    [Fact]
    public void UnknownExecutablesAreNotGroupedByFriendlyNameAndFirstObservationStaysStable()
    {
        var resolver = new ProcessIdentityResolver(_ => null);
        var first = resolver.Resolve(1, "Protected");
        Assert.Equal(first, resolver.Resolve(1, "Protected"));
        Assert.NotEqual(first.Key, resolver.Resolve(2, "Protected").Key);
        Assert.NotEqual(first.Key, resolver.Resolve(1, "Other process").Key);
    }

    [Fact]
    public void StartTimeSeparatesUninspectableExecutableInstancesReusingOnePid()
    {
        var time = Started;
        var resolver = new ProcessIdentityResolver(_ => new(time, null));
        var before = resolver.Resolve(7, "Protected");
        time = Started.AddHours(1);
        Assert.NotEqual(before.Key, resolver.Resolve(7, "Protected").Key);
    }

    [Fact]
    public void CurrentProcessResolvesToItsActualExecutableAndInstance()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        var identity = new ProcessIdentityResolver().Resolve(process.Id, process.ProcessName);
        Assert.StartsWith("exe:", identity.Key);
        Assert.Contains($"pid:{process.Id}:start:", identity.ProcessInstanceKey);
    }
}
