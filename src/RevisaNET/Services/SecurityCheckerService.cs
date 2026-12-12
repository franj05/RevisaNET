// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Threading.Channels;

namespace RevisaNET.Services;

public enum AddressKind { Local, Reserved, Public }
public enum SecurityStatus { Local, Special, NotListed, Suspicious, Unavailable }
public sealed record SecurityResult(string? Domain, SecurityStatus Status, string Label, string? Source = null);

/// <summary>Destination risk is checked entirely against local files. DNS only supplies display names.</summary>
public sealed class SecurityCheckerService : IAsyncDisposable
{
    private readonly ThreatListService lists;
    private readonly bool resolveDns;
    private readonly HashSet<IPAddress> localAddresses;
    private readonly ConcurrentDictionary<IPAddress, string> domains = new();
    private readonly Channel<IPAddress> queue = Channel.CreateBounded<IPAddress>(128);
    private readonly CancellationTokenSource stop = new();
    private readonly Task[] workers;
    public string Mode => lists.Complete ? T("risk.mode") : T("risk.incompleteMode");
    public string? Warning => lists.Complete ? null : T("risk.warning", string.Join(", ", lists.Status.Where(x => x.Error is not null).Select(x => x.Name)));

    public SecurityCheckerService(ThreatListService? lists = null, bool resolveDns = true, IEnumerable<IPAddress>? localAddresses = null)
    {
        this.lists = lists ?? new ThreatListService();
        this.resolveDns = resolveDns;
        this.localAddresses = (localAddresses ?? NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address))
            .Select(a => a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).ToHashSet();
        workers = Enumerable.Range(0, 2).Select(_ => Task.Run(WorkerAsync)).ToArray();
    }

    public SecurityResult Get(IPAddress? address)
    {
        if (address is null) return new(null, SecurityStatus.Special, T("common.noRemote"));
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        // Local traffic is not a threat merely because FireHOL includes bogon/private ranges.
        if (localAddresses.Contains(address) || ClassifyAddress(address) == AddressKind.Local)
            return new(null, SecurityStatus.Local, T("risk.local"));
        string? source = lists.Match(address);
        string? domain = null;
        if (resolveDns && ClassifyAddress(address) == AddressKind.Public)
        {
            if (domains.TryGetValue(address, out var cached)) domain = cached.Length == 0 ? null : cached;
            else if (domains.Count < 2048 && domains.TryAdd(address, "") && !queue.Writer.TryWrite(address)) domains.TryRemove(address, out _);
        }
        // Only non-local destinations are evaluated against the threat lists.
        if (source is not null) return new(domain, SecurityStatus.Suspicious, T("risk.source", source), source);
        if (!lists.Complete) return new(domain, SecurityStatus.Unavailable, T("risk.incomplete"));
        return new(domain, SecurityStatus.NotListed, T("risk.notListed"));
    }

    private async Task WorkerAsync()
    {
        try
        {
            await foreach (var address in queue.Reader.ReadAllAsync(stop.Token))
            {
                string name = "";
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(3));
                    name = (await Dns.GetHostEntryAsync(address.ToString(), AddressFamily.Unspecified, timeout.Token)).HostName;
                }
                catch (Exception ex) when (ex is SocketException or OperationCanceledException or ArgumentException) { }
                domains[address] = name;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    public static AddressKind ClassifyAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return AddressKind.Local;
        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            if (bytes[0] == 10 || bytes[0] == 127 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
                || (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254)
                || (bytes[0] == 100 && bytes[1] is >= 64 and <= 127)
                || (bytes[0] == 224 && bytes[1] == 0 && bytes[2] == 0) || bytes[0] == 239
                || address.Equals(IPAddress.Broadcast)) return AddressKind.Local;
            if (bytes[0] == 0 || bytes[0] >= 224 || (bytes[0] == 192 && bytes[1] == 0 && bytes[2] is 0 or 2)
                || (bytes[0] == 198 && bytes[1] is 18 or 19)
                || (bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100)
                || (bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113)) return AddressKind.Reserved;
            return AddressKind.Public;
        }
        if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || (bytes[0] & 0xFE) == 0xFC
            || (address.IsIPv6Multicast && (bytes[1] & 0x0F) is 1 or 2)) return AddressKind.Local;
        if (address.Equals(IPAddress.IPv6Any) || address.IsIPv6Multicast
            || (bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0D && bytes[3] == 0xB8)) return AddressKind.Reserved;
        return AddressKind.Public;
    }

    public async ValueTask DisposeAsync()
    {
        queue.Writer.TryComplete();
        stop.Cancel();
        await Task.WhenAll(workers);
        stop.Dispose();
    }
}
