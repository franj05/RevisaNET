// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class LocalRiskTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "RevisaNET-local-" + Guid.NewGuid().ToString("N"));
    public LocalRiskTests()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "firehol.txt"), "0.0.0.0/0\n::/0\n");
        File.WriteAllText(Path.Combine(directory, "stamparm.txt"), "8.8.8.8\n");
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.20.1.2")]
    [InlineData("192.168.1.4")]
    [InlineData("10.0.0.2")]
    [InlineData("172.31.255.255")]
    [InlineData("169.254.1.2")]
    [InlineData("100.64.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:192.168.1.4")]
    [InlineData("fe80::1%12")]
    [InlineData("febf:ffff:ffff:ffff:ffff:ffff:ffff:ffff%20")]
    [InlineData("fc00::1")]
    [InlineData("fdff:ffff:ffff:ffff:ffff:ffff:ffff:ffff")]
    [InlineData("fd12::1")]
    [InlineData("224.0.0.251")]
    [InlineData("239.255.255.250")]
    [InlineData("255.255.255.255")]
    [InlineData("ff02::fb")]
    public async Task LocalDestinationsAreNeverFlaggedEvenWhenBothFamiliesAreBlocked(string address)
    {
        await using var checker = new SecurityCheckerService(new(directory), false, []);
        var result = checker.Get(IPAddress.Parse(address));
        Assert.Equal(SecurityStatus.Local, result.Status);
        Assert.Null(result.Source);
    }

    [Fact]
    public async Task PublicAddressAssignedToThisComputerIsLocalWithoutExemptingItsPublicRange()
    {
        await using var checker = new SecurityCheckerService(new(directory), false, [IPAddress.Parse("198.162.1.4")]);
        Assert.Equal(SecurityStatus.Local, checker.Get(IPAddress.Parse("198.162.1.4")).Status);
        Assert.Equal(SecurityStatus.Local, checker.Get(IPAddress.Parse("::ffff:198.162.1.4")).Status);
        Assert.Equal(SecurityStatus.Suspicious, checker.Get(IPAddress.Parse("198.162.1.5")).Status);
        Assert.Equal(SecurityStatus.Suspicious, checker.Get(IPAddress.Parse("8.8.8.8")).Status);
    }

    [Fact]
    public async Task ScopedPublicAddressAssignedToThisComputerMatchesWithoutItsInterfaceScope()
    {
        await using var checker = new SecurityCheckerService(new(directory), false, [IPAddress.Parse("2606:4700::1%20")]);
        Assert.Equal(SecurityStatus.Local, checker.Get(IPAddress.Parse("2606:4700::1")).Status);
        Assert.Equal(SecurityStatus.Local, checker.Get(IPAddress.Parse("2606:4700::1%3")).Status);
        Assert.Equal(SecurityStatus.Suspicious, checker.Get(IPAddress.Parse("2606:4700::2")).Status);
    }

    public void Dispose() => Directory.Delete(directory, true);
}
