// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;
using RevisaNET.Models;

namespace RevisaNET.Services;

public sealed class NetworkMonitorService : IDisposable
{
    private readonly TrafficAccumulator traffic = new();
    private readonly ConnectionTableReader tables = new();
    private readonly ProcessInspector processes;
    private readonly TraceEventSession session;
    private readonly Task capture;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private TimeSpan lastSample;
    private volatile bool disposing;
    private Exception? captureFailure;
    private HashSet<(int Pid, string Protocol, int Port)> localPorts = [];
    private readonly HashSet<IPAddress> localAddresses;
    public string? CaptureFailure => Volatile.Read(ref captureFailure)?.Message;

    public NetworkMonitorService(ProcessInspector processes)
    {
        this.processes = processes;
        localAddresses = NetworkInterface.GetAllNetworkInterfaces().SelectMany(x => x.GetIPProperties().UnicastAddresses)
            .Select(x => x.Address).ToHashSet();
        localAddresses.Add(IPAddress.Loopback);
        localAddresses.Add(IPAddress.IPv6Loopback);
        RefreshPorts(tables.Read().Connections);
        session = new TraceEventSession($"RevisaNET-{Environment.ProcessId}-{Guid.NewGuid():N}") { StopOnDispose = true };
        try
        {
            // Source starts a normal session if accessed too early. The kernel provider must be
            // enabled first and exactly once, before opening the source or attaching its parsers.
            session.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP | KernelTraceEventParser.Keywords.Process);
            var kernel = session.Source.Kernel;
            kernel.TcpIpSend += e => Record(e.ProcessID, "TCP", e.size, false, e.saddr, e.sport, e.daddr, e.dport);
            kernel.TcpIpRecv += e => Record(e.ProcessID, "TCP", e.size, true, e.saddr, e.sport, e.daddr, e.dport);
            kernel.TcpIpSendIPV6 += e => Record(e.ProcessID, "TCP", e.size, false, e.saddr, e.sport, e.daddr, e.dport);
            kernel.TcpIpRecvIPV6 += e => Record(e.ProcessID, "TCP", e.size, true, e.saddr, e.sport, e.daddr, e.dport);
            kernel.UdpIpSend += e => Record(e.ProcessID, "UDP", e.size, false, e.saddr, e.sport, e.daddr, e.dport);
            kernel.UdpIpRecv += e => Record(e.ProcessID, "UDP", e.size, true, e.saddr, e.sport, e.daddr, e.dport);
            kernel.UdpIpSendIPV6 += e => Record(e.ProcessID, "UDP", e.size, false, e.saddr, e.sport, e.daddr, e.dport);
            kernel.UdpIpRecvIPV6 += e => Record(e.ProcessID, "UDP", e.size, true, e.saddr, e.sport, e.daddr, e.dport);
            clock.Restart(); // Exclude initialization time from the first transfer-rate interval.
            capture = Task.Factory.StartNew(() =>
            {
                try
                {
                    session.Source.Process();
                    if (!disposing) Volatile.Write(ref captureFailure, new InvalidOperationException(T("etw.ended")));
                }
                catch (Exception ex) when (disposing) { _ = ex; }
                catch (Exception ex) { Volatile.Write(ref captureFailure, ex); }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        catch { session.Dispose(); throw; }
    }

    private void Record(int pid, string protocol, int bytes, bool receive, IPAddress source, int sourcePort, IPAddress destination, int destinationPort)
    {
        // Match the PID's native local socket first. Some kernel event versions describe endpoints as
        // local/remote while others use packet source/destination, especially on receive.
        var key = NormalizeEndpoint(pid, protocol, receive, source, sourcePort, destination, destinationPort,
            localAddresses, Volatile.Read(ref localPorts));
        traffic.Add(key, bytes, receive);
    }

    public static FlowKey NormalizeEndpoint(int pid, string protocol, bool receive, IPAddress source, int sourcePort,
        IPAddress destination, int destinationPort, IReadOnlySet<IPAddress> localAddresses,
        IReadOnlySet<(int Pid, string Protocol, int Port)> ports)
    {
        bool sourceOwned = ports.Contains((pid, protocol, sourcePort));
        bool destinationOwned = ports.Contains((pid, protocol, destinationPort));
        // An unambiguous local address is stronger evidence than a port number: a remote service
        // can use the same port as a listener belonging to this PID.
        bool sourceLocal = localAddresses.Contains(source) != localAddresses.Contains(destination) ? localAddresses.Contains(source)
            : sourceOwned != destinationOwned ? sourceOwned
            : !receive;
        return sourceLocal ? new FlowKey(pid, protocol, source, sourcePort, destination, destinationPort)
            : new FlowKey(pid, protocol, destination, destinationPort, source, sourcePort);
    }

    private void RefreshPorts(IReadOnlyList<ConnectionInfo> connections) => Volatile.Write(ref localPorts,
        connections.Select(x => (x.Key.ProcessId, x.Key.Protocol, x.Key.LocalPort)).ToHashSet());

    public NetworkSnapshot Sample()
    {
        var now = clock.Elapsed;
        var elapsed = now - lastSample;
        lastSample = now;
        var samples = traffic.Drain();
        var table = tables.Read();
        RefreshPorts(table.Connections);
        return NetworkSnapshot.Create(samples, table.Connections, elapsed, processes.GetName, session.Source.EventsLost, table.Warning);
    }

    public void Dispose()
    {
        disposing = true;
        session.Dispose(); // Only stops this uniquely named session; other ETW tools are untouched.
        if (!capture.Wait(TimeSpan.FromSeconds(5))) Volatile.Write(ref captureFailure, new TimeoutException(T("etw.stopTimeout")));
    }
}
