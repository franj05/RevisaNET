// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Net.Sockets;
using RevisaNET.Models;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class ConnectionTableTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NativeTablesMapControlledListenersAndConnectionToCurrentPid(bool ipv6)
    {
        if (!OperatingSystem.IsWindows() || (ipv6 && !Socket.OSSupportsIPv6)) return;
        var address = ipv6 ? IPAddress.IPv6Loopback : IPAddress.Loopback;
        var listener = new TcpListener(address, 0);
        listener.Start();
        try
        {
            using var udp = new UdpClient(new IPEndPoint(address, 0));
            using var client = new TcpClient(address.AddressFamily);
            var accept = listener.AcceptTcpClientAsync();
            await client.ConnectAsync(address, ((IPEndPoint)listener.LocalEndpoint).Port);
            using var server = await accept.WaitAsync(TimeSpan.FromSeconds(5));
            var result = new ConnectionTableReader().Read();
            Assert.Null(result.Warning);
            var pid = Environment.ProcessId;
            var tcpPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            var udpPort = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
            var clientPort = ((IPEndPoint)client.Client.LocalEndPoint!).Port;
            Assert.Contains(result.Connections, c => c.Key.ProcessId == pid && c.Key.Protocol == "TCP"
                && c.Key.LocalAddress.Equals(address) && c.Key.LocalPort == tcpPort && c.State == "LISTENING"
                && c.Key.RemoteAddress is null);
            Assert.Contains(result.Connections, c => c.Key.ProcessId == pid && c.Key.Protocol == "UDP"
                && c.Key.LocalAddress.Equals(address) && c.Key.LocalPort == udpPort && c.Key.RemoteAddress is null);
            Assert.Contains(result.Connections, c => c.Key.ProcessId == pid && c.Key.Protocol == "TCP"
                && c.Key.LocalAddress.Equals(address) && c.Key.LocalPort == clientPort && c.State == "ESTABLISHED"
                && c.Key.RemoteAddress!.Equals(address) && c.Key.RemotePort == tcpPort);
        }
        finally { listener.Stop(); }
    }
}
