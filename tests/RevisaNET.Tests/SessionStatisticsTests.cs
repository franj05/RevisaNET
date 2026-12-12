// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Models;

namespace RevisaNET.Tests;

public sealed class SessionStatisticsTests
{
    [Fact]
    public void TotalsUseExactSampleIntervalsIncludingTimeBetweenDisplayRefreshes()
    {
        var key = new FlowKey(100, "TCP", IPAddress.Loopback, 1234, IPAddress.Parse("1.1.1.1"), 443);
        var stats = new SessionStatistics();
        var first = NetworkSnapshot.Create([new(key, 1500, 400)], [], TimeSpan.FromSeconds(1.7), _ => "App");
        var second = NetworkSnapshot.Create([new(key, 9000, 1800)], [], TimeSpan.FromSeconds(3.2), _ => "App");

        stats.Add(first);
        stats.Add(second);

        Assert.Equal(10500, stats.DownloadBytes, precision: 8);
        Assert.Equal(2200, stats.UploadBytes, precision: 8);
        Assert.Equal(TimeSpan.FromSeconds(4.9), stats.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(1.7), first.Interval);
    }

    [Fact]
    public void IdleIntervalsAdvanceDurationAndResetStartsNewSession()
    {
        var stats = new SessionStatistics();
        stats.Add(NetworkSnapshot.Create([], [], TimeSpan.FromSeconds(2), _ => "App"));
        Assert.Equal(TimeSpan.FromSeconds(2), stats.Elapsed);
        Assert.Equal(0, stats.DownloadBytes);
        Assert.Equal(0, stats.UploadBytes);

        stats.Reset();

        Assert.Equal(TimeSpan.Zero, stats.Elapsed);
        Assert.Equal(0, stats.DownloadBytes);
        Assert.Equal(0, stats.UploadBytes);
    }
}
