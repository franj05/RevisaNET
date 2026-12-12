// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Models;

namespace RevisaNET.Services;

/// <summary>Single lock gives an atomic interval boundary: no lost increments during a sample.</summary>
public sealed class TrafficAccumulator
{
    private readonly object gate = new();
    private Dictionary<FlowKey, (long Down, long Up)> counters = new();

    public void Add(FlowKey key, long bytes, bool receive)
    {
        if (bytes <= 0) return;
        lock (gate)
        {
            counters.TryGetValue(key, out var previous);
            counters[key] = receive ? (previous.Down + bytes, previous.Up) : (previous.Down, previous.Up + bytes);
        }
    }

    public IReadOnlyList<TrafficSample> Drain()
    {
        Dictionary<FlowKey, (long Down, long Up)> interval;
        lock (gate) { interval = counters; counters = new(); }
        return interval.Select(x => new TrafficSample(x.Key, x.Value.Down, x.Value.Up)).ToArray();
    }
}
