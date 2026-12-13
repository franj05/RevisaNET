// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
namespace RevisaNET.Models;

/// <summary>Totals across complete sampling intervals, independent of display refreshes and filters.</summary>
public sealed class SessionStatistics
{
    public double DownloadBytes { get; private set; }
    public double UploadBytes { get; private set; }
    public TimeSpan Elapsed { get; private set; }
    public void Add(NetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Processes.All(p => p.IntervalDownloadBytes is not null && p.IntervalUploadBytes is not null))
        {
            DownloadBytes += snapshot.Processes.Sum(p => p.IntervalDownloadBytes!.Value);
            UploadBytes += snapshot.Processes.Sum(p => p.IntervalUploadBytes!.Value);
            Elapsed += snapshot.Interval;
            return;
        }
        Add(snapshot, snapshot.Interval);
    }
    public SessionStatistics Copy() => (SessionStatistics)MemberwiseClone();
    public void Add(NetworkSnapshot snapshot, TimeSpan interval)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (interval < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval));
        DownloadBytes += Math.Max(0, snapshot.DownloadBytesPerSecond) * interval.TotalSeconds;
        UploadBytes += Math.Max(0, snapshot.UploadBytesPerSecond) * interval.TotalSeconds;
        Elapsed += interval;
    }
    public void Reset()
    {
        DownloadBytes = 0;
        UploadBytes = 0;
        Elapsed = TimeSpan.Zero;
    }
}
