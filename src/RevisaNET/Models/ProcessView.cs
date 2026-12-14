// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
namespace RevisaNET.Models;

/// <summary>Display-only aggregation; sampling and byte accounting always retain the original PIDs.</summary>
public sealed record ProcessView(string Name, IReadOnlyList<int> ProcessIds, double DownloadBytesPerSecond,
    double UploadBytesPerSecond, double Percent, IReadOnlyList<ConnectionSnapshot> Connections)
{
    public string PidLabel => ProcessIds.Count == 1 ? $"PID {ProcessIds[0]}" : $"PIDs {string.Join(", ", ProcessIds)}";

    public static IReadOnlyList<ProcessView> Create(NetworkSnapshot snapshot, bool groupByName = true,
        bool showIdle = false, int? detailPid = null)
    {
        var selected = snapshot.Processes.Where(p => detailPid is null || p.ProcessId == detailPid)
            .Select(p => p with { Connections = p.Connections.Where(c => showIdle || IsVisible(c)).ToArray() })
            .Where(p => p.Connections.Count > 0);
        var groups = groupByName && detailPid is null
            ? selected.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            : selected.GroupBy(p => p.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return groups.Select(g => new ProcessView(g.MinBy(p => p.ProcessId)!.Name, g.Select(p => p.ProcessId).Distinct().Order().ToArray(),
                g.Sum(p => p.DownloadBytesPerSecond), g.Sum(p => p.UploadBytesPerSecond), g.Sum(p => p.Percent),
                g.SelectMany(p => p.Connections).OrderByDescending(c => c.DownloadBytesPerSecond)
                    .ThenByDescending(c => c.UploadBytesPerSecond).ToArray()))
            .OrderByDescending(p => p.DownloadBytesPerSecond).ThenByDescending(p => p.UploadBytesPerSecond)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.ProcessIds[0]).ToArray();
    }

    public static bool IsVisible(ConnectionSnapshot connection) =>
        connection.DownloadBytesPerSecond > 0 || connection.UploadBytesPerSecond > 0
        || connection.Connection.State is not ("TIME_WAIT" or "UDP_ABIERTO");
}
