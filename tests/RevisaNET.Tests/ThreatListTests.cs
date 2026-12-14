// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class ThreatListTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "RevisaNET-tests-" + Guid.NewGuid().ToString("N"));
    public ThreatListTests()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "bogons-ipv6.txt"), "# Cymru fixture\n3000::/16\n");
        File.WriteAllText(Path.Combine(directory, "emergingthreats.txt"), "198.51.100.10\n");
        File.WriteAllText(Path.Combine(directory, "blocklistde.txt"), "198.51.100.11\n2001:db8:beef::1\n");
        File.WriteAllText(Path.Combine(directory, "firehol.txt"), "# comentario\n10.0.0.0/8\n203.0.113.128/25\n2001:db8:abcd::/48\n");
        File.WriteAllText(Path.Combine(directory, "stamparm.txt"), "193.47.62.152\n1.1.1.1/32 # inline\n2001:db8::1/128\n");
    }

    [Theory]
    [InlineData("198.51.100.10", "Emerging Threats")]
    [InlineData("198.51.100.11", "Blocklist.de")]
    [InlineData("2001:db8:beef::1", "Blocklist.de")]
    [InlineData("10.2.3.4", "FireHOL")]
    [InlineData("203.0.113.128", "FireHOL")]
    [InlineData("203.0.113.255", "FireHOL")]
    [InlineData("203.0.113.127", null)]
    [InlineData("193.47.62.152", "IPsum / stamparm")]
    [InlineData("193.47.62.153", null)]
    [InlineData("::ffff:193.47.62.152", "IPsum / stamparm")]
    [InlineData("2001:db8:abcd:ffff::1", "FireHOL")]
    [InlineData("2001:db8:abce::1", null)]
    [InlineData("2001:db8::1", "IPsum / stamparm")]
    [InlineData("2001:db8::2", null)]
    [InlineData("3000:abcd::1", "Team Cymru Bogons IPv6")]
    public void MatchesAddressesAndCidrBoundaries(string ip, string? source)
        => Assert.Equal(source, new ThreatListService(directory).Match(IPAddress.Parse(ip)));

    [Fact]
    public async Task LocalClassificationOverridesListMembershipAndPublicMatchesStillWarn()
    {
        await using var checker = new SecurityCheckerService(new ThreatListService(directory), false);
        Assert.Equal(SecurityStatus.Local, checker.Get(IPAddress.Parse("10.2.3.4")).Status);
        var dangerous = checker.Get(IPAddress.Parse("203.0.113.128"));
        Assert.Equal(SecurityStatus.Suspicious, dangerous.Status);
        Assert.Contains("IP PELIGROSA", dangerous.Label);
        Assert.Contains("FireHOL", dangerous.Label);
        Assert.Equal(SecurityStatus.NotListed, checker.Get(IPAddress.Parse("8.8.8.8")).Status);
        Assert.Null(dangerous.Domain);
    }

    [Fact]
    public async Task MissingOrInvalidFilesNeverClaimCompleteCoverageButOtherListStillMatches()
    {
        File.WriteAllText(Path.Combine(directory, "firehol.txt"), "<html>invalid</html>");
        var lists = new ThreatListService(directory);
        await using var checker = new SecurityCheckerService(lists, false);
        Assert.False(lists.Complete);
        Assert.NotNull(checker.Warning);
        Assert.Equal(SecurityStatus.Unavailable, checker.Get(IPAddress.Parse("8.8.8.8")).Status);
        Assert.Equal(SecurityStatus.Suspicious, checker.Get(IPAddress.Parse("193.47.62.152")).Status);
    }

    [Fact]
    public async Task UpdatesValidateBeforeReplacingAndKeepFailedSource()
    {
        var lists = new ThreatListService(directory);
        using var client = new HttpClient(new Handler(request => request.RequestUri!.AbsolutePath.Contains("firehol")
            ? new(HttpStatusCode.OK) { Content = new StringContent("9.9.9.0/24\n") }
            : new(HttpStatusCode.OK) { Content = new StringContent("<html>error</html>") }));
        var result = await lists.UpdateAsync(httpClient: client);
        Assert.True(result[0].Success);
        Assert.False(result[1].Success);
        Assert.Equal("FireHOL", lists.Match(IPAddress.Parse("9.9.9.5")));
        Assert.Equal("IPsum / stamparm", lists.Match(IPAddress.Parse("193.47.62.152")));
        Assert.Null(lists.Match(IPAddress.Parse("10.2.3.4")));
        Assert.True(lists.Complete);
        Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("# only comments")]
    [InlineData("1.2.3.4/33")]
    [InlineData("2001:db8::/129")]
    [InlineData("1.2.3.4\tinvalid")]
    [InlineData("1.2.3.4\t0")]
    [InlineData("1.2.3.4\t1\textra")]
    [InlineData("<html>proxy error</html>")]
    public async Task InvalidDownloadsDoNotOverwriteEitherFile(string body)
    {
        var before = File.ReadAllText(Path.Combine(directory, "firehol.txt"));
        using var client = new HttpClient(new Handler(_ => new(HttpStatusCode.OK) { Content = new StringContent(body) }));
        var results = await new ThreatListService(directory).UpdateAsync(httpClient: client);
        Assert.All(results, result => Assert.False(result.Success));
        Assert.Equal(before, File.ReadAllText(Path.Combine(directory, "firehol.txt")));
    }

    [Fact]
    public async Task NetworkFailurePreservesAllFiles()
    {
        using var client = new HttpClient(new Handler(_ => new(HttpStatusCode.ServiceUnavailable)));
        var lists = new ThreatListService(directory);
        Assert.All(await lists.UpdateAsync(httpClient: client), result => Assert.False(result.Success));
        Assert.True(lists.Complete);
    }

    [Fact]
    public void ShippedFilesAreCopiedAndLoadedWithKnownEntryAndRange()
    {
        var lists = new ThreatListService();
        Assert.True(lists.Complete, string.Join(";", lists.Status.Select(x => x.Error)));
        Assert.All(lists.Status, x => Assert.True(x.Entries > 1000));
        Assert.NotNull(lists.Match(IPAddress.Parse("193.47.62.152")));
        Assert.Equal("FireHOL", lists.Match(IPAddress.Parse("10.3.4.5")));
    }

    [Fact]
    public void ZeroLengthPrefixesMatchOnlyTheirAddressFamily()
    {
        File.WriteAllText(Path.Combine(directory, "firehol.txt"), "0.0.0.0/0\n");
        var lists = new ThreatListService(directory);
        Assert.Equal("FireHOL", lists.Match(IPAddress.Parse("255.255.255.255")));
        Assert.Null(lists.Match(IPAddress.Parse("2606:4700::1111")));
        File.WriteAllText(Path.Combine(directory, "firehol.txt"), "::/0\n");
        lists.Reload();
        Assert.Equal("FireHOL", lists.Match(IPAddress.Parse("2606:4700::1111")));
        Assert.Null(lists.Match(IPAddress.Parse("8.8.8.8")));
    }

    [Fact]
    public async Task CancellationPreservesFilesAndAllowsFollowingUpdate()
    {
        var lists = new ThreatListService(directory);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lists.UpdateAsync(cancel.Token));
        using var client = new HttpClient(new Handler(_ => new(HttpStatusCode.OK) { Content = new StringContent("8.8.4.4\n") }));
        Assert.All(await lists.UpdateAsync(httpClient: client), result => Assert.True(result.Success));
        Assert.NotNull(lists.Match(IPAddress.Parse("8.8.4.4")));
    }

    [Theory]
    [InlineData("emergingthreats.txt")]
    [InlineData("blocklistde.txt")]
    [InlineData("bogons-ipv6.txt")]
    public void MissingNewSourceMakesCoverageIncomplete(string file)
    {
        File.Delete(Path.Combine(directory, file));
        var lists = new ThreatListService(directory);
        Assert.False(lists.Complete);
        Assert.Equal(ThreatListService.Sources.Count, lists.Status.Count);
        Assert.Equal("IPsum / stamparm", lists.Match(IPAddress.Parse("193.47.62.152")));
    }

    [Fact]
    public async Task UpdatesBothNewSourcesUsingTheirConfiguredUrls()
    {
        var requested = new List<string>();
        using var client = new HttpClient(new Handler(request =>
        {
            requested.Add(request.RequestUri!.AbsoluteUri);
            string body = request.RequestUri.Host == "rules.emergingthreats.net" ? "198.51.100.20\n"
                : request.RequestUri.Host == "lists.blocklist.de" ? "198.51.100.21\n" : "198.51.100.22\n";
            return new(HttpStatusCode.OK) { Content = new StringContent(body) };
        }));
        var lists = new ThreatListService(directory);
        Assert.All(await lists.UpdateAsync(httpClient: client), r => Assert.True(r.Success));
        Assert.Equal(ThreatListService.Sources.Select(s => s.Url), requested);
        Assert.Equal("Emerging Threats", lists.Match(IPAddress.Parse("198.51.100.20")));
        Assert.Equal("Blocklist.de", lists.Match(IPAddress.Parse("198.51.100.21")));
        Assert.True(lists.Complete);
    }

    [Fact]
    public void ParsesScoredMixedIpsumAndPreservesEquivalentIpv6Addresses()
    {
        File.WriteAllText(Path.Combine(directory, "stamparm.txt"),
            "# IP number of lists\n2606:4700:0000::1\t10\n193.47.62.152 1\n2606:4700::1 2\n");
        var lists = new ThreatListService(directory);
        Assert.True(lists.Complete);
        Assert.Equal(2, lists.Status.Single(s => s.Name == "IPsum / stamparm").Entries);
        Assert.Equal("IPsum / stamparm", lists.MatchEndpoint("[2606:4700::1]:443"));
        Assert.Equal("IPsum / stamparm", lists.MatchEndpoint("[2606:4700:0:0:0:0:0:1%20]:443"));
        Assert.Equal("IPsum / stamparm", lists.MatchEndpoint("193.47.62.152:80"));
    }

    [Theory]
    [InlineData("2606:4700:abcd::/48", "2606:4700:abcd:ffff:ffff:ffff:ffff:ffff", "2606:4700:abce::")]
    [InlineData("2606:4700:abcd:1200::/56", "2606:4700:abcd:12ff:ffff:ffff:ffff:ffff", "2606:4700:abcd:1300::")]
    [InlineData("2606:4700:abcd:1234::/64", "2606:4700:abcd:1234:ffff:ffff:ffff:ffff", "2606:4700:abcd:1235::")]
    [InlineData("2606:4700:abcd:1234::1/128", "2606:4700:abcd:1234::1", "2606:4700:abcd:1234::2")]
    public void MatchesIpv6NetworkBoundariesAndSemicolonComments(string network, string inside, string outside)
    {
        File.WriteAllText(Path.Combine(directory, "firehol.txt"), $"; DROP-style comment\n{network} ; reference\n");
        var lists = new ThreatListService(directory);
        Assert.True(lists.Complete);
        Assert.Equal("FireHOL", lists.Match(IPAddress.Parse(inside)));
        Assert.Null(lists.Match(IPAddress.Parse(outside)));
    }

    [Fact]
    public void MappedIpv6PrefixesPreserveIpv4Semantics()
    {
        File.WriteAllText(Path.Combine(directory, "firehol.txt"), "::ffff:8.8.8.0/120\n");
        var lists = new ThreatListService(directory);
        Assert.True(lists.Complete);
        Assert.Equal("FireHOL", lists.MatchEndpoint("[::ffff:8.8.8.255]:443"));
        Assert.Null(lists.MatchEndpoint("8.8.9.0:443"));
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(response(request));
    }

    public void Dispose() => Directory.Delete(directory, true);
}
