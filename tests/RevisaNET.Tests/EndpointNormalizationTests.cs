// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class EndpointNormalizationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddressOwnershipOverridesCollidingRemoteAndLocalListenerPort(bool localFirst)
    {
        var local = IPAddress.Parse("192.168.1.50");
        var remote = IPAddress.Parse("1.1.1.1");
        var key = NetworkMonitorService.NormalizeEndpoint(123, "TCP", true,
            localFirst ? local : remote, localFirst ? 50000 : 443,
            localFirst ? remote : local, localFirst ? 443 : 50000,
            new HashSet<IPAddress> { local }, new HashSet<(int, string, int)> { (123, "TCP", 443) });
        Assert.Equal(local, key.LocalAddress);
        Assert.Equal(50000, key.LocalPort);
        Assert.Equal(remote, key.RemoteAddress);
        Assert.Equal(443, key.RemotePort);
    }

    [Fact]
    public void ScopedIpv6LocalAddressRemainsIntact()
    {
        var local = IPAddress.Parse("fe80::1%12");
        var remote = IPAddress.Parse("fe80::2%12");
        var key = NetworkMonitorService.NormalizeEndpoint(123, "UDP", true, remote, 80, local, 12345,
            new HashSet<IPAddress> { local }, new HashSet<(int, string, int)>());
        Assert.Equal(local, key.LocalAddress);
        Assert.Equal(12, key.LocalAddress.ScopeId);
        Assert.Equal(12345, key.LocalPort);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LoopbackUsesSocketOwnershipForTheEventPid(bool receive)
    {
        var key = NetworkMonitorService.NormalizeEndpoint(123, "TCP", receive,
            IPAddress.Loopback, 50000, IPAddress.Loopback, 8080,
            new HashSet<IPAddress> { IPAddress.Loopback },
            new HashSet<(int, string, int)> { (999, "TCP", 50000), (123, "TCP", 8080) });
        Assert.Equal(8080, key.LocalPort);
        Assert.Equal(50000, key.RemotePort);
        Assert.Equal(123, key.ProcessId);
    }
}
