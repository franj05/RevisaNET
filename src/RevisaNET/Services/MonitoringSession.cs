// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Threading.Channels;
using RevisaNET.Models;

namespace RevisaNET.Services;

public sealed record MonitoringFrame(NetworkSnapshot Snapshot, SessionStatistics Statistics,
    AccumulationReport Accumulation, AccumulationState State, long Sequence);

/// <summary>A single sampling owner serializes boundaries while UI/export dialogs remain independent.</summary>
public sealed class MonitoringSession : IAsyncDisposable
{
    private sealed record Command(bool Start, TaskCompletionSource Completion);
    private readonly Channel<Command> commands = Channel.CreateUnbounded<Command>();
    private readonly CancellationTokenSource stop = new();
    private readonly Func<NetworkSnapshot> sample;
    private readonly AccumulationSession accumulation;
    private readonly SessionStatistics statistics = new();
    private readonly Stopwatch interval = Stopwatch.StartNew();
    private readonly int? limit;
    private MonitoringFrame? current;
    private long sequence;
    private int samples;
    public Task Completion { get; }
    public MonitoringFrame? Current => Volatile.Read(ref current);

    public MonitoringSession(Func<NetworkSnapshot> sample, AccumulationSession accumulation, int? sampleLimit = null)
    {
        this.sample = sample;
        this.accumulation = accumulation;
        limit = sampleLimit;
        Completion = Task.Run(RunAsync);
    }

    public Task StartAccumulationAsync() => RequestAsync(true);
    public Task StopAccumulationAsync() => RequestAsync(false);
    private async Task RequestAsync(bool start)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (Completion.IsCompleted || !commands.Writer.TryWrite(new(start, result)))
            throw new InvalidOperationException(T("acc.finished"));
        await result.Task;
    }

    private void TakeSample()
    {
        var snapshot = sample();
        statistics.Add(snapshot);
        accumulation.Add(snapshot);
        Publish(snapshot);
        interval.Restart();
    }

    private void Publish(NetworkSnapshot snapshot) => Volatile.Write(ref current,
        new(snapshot, statistics.Copy(), accumulation.Snapshot(DateTimeOffset.UtcNow), accumulation.State, ++sequence));

    private async Task RunAsync()
    {
        try
        {
            while (!stop.IsCancellationRequested && (limit is null || samples < limit))
            {
                while (commands.Reader.TryRead(out var command))
                {
                    try
                    {
                        TakeSample(); // Split the exact interval at START/STOP; no bytes cross boundaries twice.
                        if (command.Start) accumulation.Start(DateTimeOffset.UtcNow, Current!.Snapshot.LostEvents);
                        else accumulation.Stop(DateTimeOffset.UtcNow);
                        Publish(Current!.Snapshot);
                        command.Completion.TrySetResult();
                    }
                    catch (Exception ex) { command.Completion.TrySetException(ex); throw; }
                }
                if (interval.Elapsed >= TimeSpan.FromSeconds(1)) { TakeSample(); samples++; }
                await Task.Delay(50, stop.Token);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        finally
        {
            if (accumulation.State == AccumulationState.Running)
            {
                try { TakeSample(); }
                catch { /* Preserve the last valid totals when capture itself fails. */ }
                accumulation.Stop(DateTimeOffset.UtcNow);
                if (Current is { } frame) Publish(frame.Snapshot);
            }
            commands.Writer.TryComplete();
            while (commands.Reader.TryRead(out var command)) command.Completion.TrySetCanceled();
        }
    }

    public async ValueTask DisposeAsync()
    {
        stop.Cancel();
        try { await Completion; }
        catch { /* Caller observes capture errors through Completion. */ }
        stop.Dispose();
    }
}
