// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Text;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class SecurityTests
{
    [Theory]
    [InlineData("192.168.2.3", AddressKind.Local)]
    [InlineData("172.16.0.1", AddressKind.Local)]
    [InlineData("172.32.0.1", AddressKind.Public)]
    [InlineData("100.64.1.1", AddressKind.Local)]
    [InlineData("100.128.1.1", AddressKind.Public)]
    [InlineData("::ffff:192.168.2.3", AddressKind.Local)]
    [InlineData("::ffff:8.8.8.8", AddressKind.Public)]
    [InlineData("fe80::1%12", AddressKind.Local)]
    [InlineData("fd12::1", AddressKind.Local)]
    [InlineData("::", AddressKind.Reserved)]
    [InlineData("2001:db8::1", AddressKind.Reserved)]
    [InlineData("203.0.113.4", AddressKind.Reserved)]
    [InlineData("2606:4700:4700::1111", AddressKind.Public)]
    public void ClassifiesLocalAddressKinds(string ip, AddressKind expected)
        => Assert.Equal(expected, SecurityCheckerService.ClassifyAddress(IPAddress.Parse(ip)));

}
