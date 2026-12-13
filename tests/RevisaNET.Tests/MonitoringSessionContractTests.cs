// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using RevisaNET.Models;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class MonitoringSessionContractTests
{
    private static ProcessIdentity Resolve(int pid, string name) => new($"app:{pid}", name, $"instance:{pid}");
    private static NetworkSnapshot Frame(long down, long up = 0, long lost = 0) => new(DateTimeOffset.UtcNow, down, up,
        [new ProcessSnapshot(1, "app", down, up, 100, []) { IntervalDownloadBytes = down, IntervalUploadBytes = up }], lost);

    [Fact]
    public async Task StartFlushesPreviousBytesStopIncludesBoundaryAndCaptureContinuesWhileReportIsRead()
    {
        int calls = 0;
        var accumulation = new AccumulationSession(Resolve);
        await using var sampler = new MonitoringSession(() =>
        {
            int n = Interlocked.Increment(ref calls);
            return Frame(n * 10, n, lost: n);
        }, accumulation);

        await sampler.StartAccumulationAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(AccumulationState.Running, sampler.Current!.State);
        Assert.Equal(0, sampler.Current.Accumulation.TotalDownloadBytes);
        await sampler.StopAccumulationAsync().WaitAsync(TimeSpan.FromSeconds(5));
        var stopped = sampler.Current!.Accumulation;
        Assert.Equal(20, stopped.TotalDownloadBytes);
        Assert.Equal(2, stopped.TotalUploadBytes);
        Assert.Equal(1, stopped.LostEvents); // The first flushed counter is the baseline.

        // Simulates a save/report dialog: sampling must continue without mutating the exported report.
        long sequence = sampler.Current.Sequence;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (sampler.Current.Sequence == sequence) await Task.Delay(20, timeout.Token);
        Assert.True(calls >= 3);
        Assert.Same(stopped, sampler.Current.Accumulation);
        Assert.Equal(20, stopped.TotalDownloadBytes);
        Assert.True(sampler.Current.Statistics.DownloadBytes >= 60);
    }

    [Fact]
    public async Task DisposeTakesTheFinalIntervalAndKeepsAStoppedImmutableReport()
    {
        int calls = 0;
        var sampler = new MonitoringSession(() => { Interlocked.Increment(ref calls); return Frame(10, 5); },
            new AccumulationSession(Resolve));
        await sampler.StartAccumulationAsync().WaitAsync(TimeSpan.FromSeconds(5));
        await sampler.DisposeAsync();
        Assert.Equal(2, calls);
        Assert.True(sampler.Completion.IsCompletedSuccessfully);
        var final = sampler.Current!;
        Assert.Equal(AccumulationState.Stopped, final.State);
        Assert.Equal(10, final.Accumulation.TotalDownloadBytes);
        Assert.Equal(5, final.Accumulation.TotalUploadBytes);
        Assert.NotNull(final.Accumulation.StoppedAt);
    }

    [Fact]
    public async Task CaptureFailureReachesTheCommandAndCompletionAsTheOriginalException()
    {
        var failure = new IOException("controlled capture failure");
        await using var sampler = new MonitoringSession(() => throw failure, new AccumulationSession(Resolve));
        var commandFailure = await Assert.ThrowsAsync<IOException>(() => sampler.StartAccumulationAsync());
        var completionFailure = await Assert.ThrowsAsync<IOException>(() => sampler.Completion);
        Assert.Same(failure, commandFailure);
        Assert.Same(failure, completionFailure);
        Assert.Null(sampler.Current);
    }
}
