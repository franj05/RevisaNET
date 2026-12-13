// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.ComponentModel;
using System.Diagnostics;

namespace RevisaNET.Services;

public sealed record ProcessIdentity(string Key, string DisplayName, string ProcessInstanceKey);
public sealed record ProcessIdentityMetadata(DateTimeOffset? StartedAt, string? ExecutablePath);

/// <summary>Groups accessible executables by full path; unidentified processes remain separate.</summary>
public sealed class ProcessIdentityResolver
{
    private readonly Func<int, ProcessIdentityMetadata?> inspect;
    private readonly Dictionary<int, (string Name, string Token)> firstSeen = new();
    private readonly object gate = new();

    public ProcessIdentityResolver(Func<int, ProcessIdentityMetadata?>? inspect = null)
        => this.inspect = inspect ?? InspectProcess;

    public ProcessIdentity Resolve(int pid, string name)
    {
        lock (gate)
        {
            var metadata = inspect(pid);
            string instance;
            if (metadata?.StartedAt is { } start)
                instance = $"pid:{pid}:start:{start.UtcTicks}";
            else
            {
                // No executable/start time: do not merge unrelated PIDs based on a friendly name.
                // Repeated samples of the same uninspectable PID use its first-observed token.
                if (!firstSeen.TryGetValue(pid, out var previous)
                    || !string.Equals(previous.Name, name, StringComparison.Ordinal))
                    firstSeen[pid] = previous = (name, Guid.NewGuid().ToString("N"));
                instance = $"pid:{pid}:first:{previous.Token}";
            }

            string key = instance;
            if (!string.IsNullOrWhiteSpace(metadata?.ExecutablePath))
            {
                try { key = "exe:" + Path.GetFullPath(metadata.ExecutablePath).ToUpperInvariant(); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { }
            }
            return new(key, string.IsNullOrWhiteSpace(name) ? $"PID {pid}" : name, instance);
        }
    }

    private static ProcessIdentityMetadata? InspectProcess(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            DateTimeOffset? started = null;
            string? path = null;
            try { started = process.StartTime.ToUniversalTime(); }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException) { }
            try { path = process.MainModule?.FileName; }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException) { }
            return new(started, path);
        }
        catch (Exception ex) when (ex is ArgumentException or Win32Exception or InvalidOperationException or NotSupportedException)
        { return null; }
    }
}
