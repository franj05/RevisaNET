// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using System.Net.Sockets;

namespace RevisaNET.Services;

public sealed record ThreatListSource(string Name, string FileName, string Url);
public sealed record ThreatListStatus(string Name, int Entries, DateTimeOffset? Updated, string? Error);
public sealed record ThreatListUpdate(string Name, bool Success, string Message);

/// <summary>Indexed local IP/CIDR matching. HTTP is used only by the explicit update action.</summary>
public sealed class ThreatListService
{
    public static IReadOnlyList<ThreatListSource> Sources { get; } = Array.AsReadOnly(new[]
    {
        new ThreatListSource("FireHOL", "firehol.txt", "https://raw.githubusercontent.com/firehol/blocklist-ipsets/master/firehol_level1.netset"),
        new ThreatListSource("IPsum / stamparm", "stamparm.txt", "https://raw.githubusercontent.com/stamparm/ipsum/master/ipsum.txt"),
        new ThreatListSource("Emerging Threats", "emergingthreats.txt", "https://rules.emergingthreats.net/blockrules/compromised-ips.txt"),
        new ThreatListSource("Blocklist.de", "blocklistde.txt", "https://lists.blocklist.de/lists/all.txt"),
        new ThreatListSource("Team Cymru Bogons IPv6", "bogons-ipv6.txt", "https://www.team-cymru.org/Services/Bogons/fullbogons-ipv6.txt")
    });
    private sealed record Loaded(ThreatListStatus Status, PrefixIndex? Index);
    private Loaded[] loaded = [];
    private readonly SemaphoreSlim updateGate = new(1, 1);
    public string DirectoryPath { get; }
    public IReadOnlyList<ThreatListStatus> Status => Volatile.Read(ref loaded).Select(x => x.Status).ToArray();
    public bool Complete => Volatile.Read(ref loaded) is var files && files.Length == Sources.Count && files.All(x => x.Index is not null);

    public ThreatListService(string? directory = null)
    {
        DirectoryPath = Path.GetFullPath(directory ?? Path.Combine(AppContext.BaseDirectory, "list"));
        Reload();
    }

    public void Reload()
    {
        var files = Sources.Select(source =>
        {
            string path = Path.Combine(DirectoryPath, source.FileName);
            try
            {
                var index = PrefixIndex.Parse(File.ReadAllText(path), source.FileName == "stamparm.txt");
                return new Loaded(new(source.Name, index.Count, File.GetLastWriteTimeUtc(path), null), index);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
            { return new Loaded(new(source.Name, 0, null, ex.Message), null); }
        }).ToArray();
        Volatile.Write(ref loaded, files);
    }

    public string? Match(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return Volatile.Read(ref loaded).FirstOrDefault(x => x.Index?.Contains(address) == true)?.Status.Name;
    }

    /// <summary>Accepts address literals or displayed endpoints; matching ignores IPv6 interface scopes.</summary>
    public string? MatchEndpoint(string? endpoint)
        => IpAddressNormalizer.TryParse(endpoint, out var address) ? Match(address!) : null;

    public async Task<IReadOnlyList<ThreatListUpdate>> UpdateAsync(CancellationToken token = default, HttpClient? httpClient = null)
    {
        await updateGate.WaitAsync(token);
        using var ownedClient = httpClient is null ? new HttpClient { Timeout = TimeSpan.FromSeconds(30) } : null;
        var client = httpClient ?? ownedClient!;
        var results = new List<ThreatListUpdate>();
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            foreach (var source in Sources)
            {
                string? temporary = null;
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    timeout.CancelAfter(TimeSpan.FromSeconds(30));
                    var downloadToken = timeout.Token;
                    using var request = new HttpRequestMessage(HttpMethod.Get, source.Url);
                    request.Headers.UserAgent.ParseAdd($"RevisaNET/{AppIdentity.Version}");
                    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, downloadToken);
                    response.EnsureSuccessStatusCode();
                    // Stream with a hard limit so an invalid remote response cannot exhaust memory.
                    await using var stream = await response.Content.ReadAsStreamAsync(downloadToken);
                    using var content = new MemoryStream();
                    var buffer = new byte[8192];
                    int read;
                    while ((read = await stream.ReadAsync(buffer, downloadToken)) != 0)
                    {
                        if (content.Length + read > 10 * 1024 * 1024) throw new IOException(T("lists.tooLarge"));
                        content.Write(buffer, 0, read);
                    }
                    string text = System.Text.Encoding.UTF8.GetString(content.ToArray());
                    var parsed = PrefixIndex.Parse(text, source.FileName == "stamparm.txt");
                    string destination = Path.Combine(DirectoryPath, source.FileName);
                    temporary = Path.Combine(DirectoryPath, $".{source.FileName}.{Guid.NewGuid():N}.tmp");
                    await File.WriteAllTextAsync(temporary, text, downloadToken);
                    downloadToken.ThrowIfCancellationRequested();
                    if (File.Exists(destination)) File.Replace(temporary, destination, null);
                    else File.Move(temporary, destination);
                    temporary = null;
                    results.Add(new(source.Name, true, T("lists.updated", parsed.Count)));
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or FormatException or OperationCanceledException)
                { results.Add(new(source.Name, false, T("lists.updateFailed", ex.Message))); }
                finally { if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
            }
            return results;
        }
        finally { Reload(); updateGate.Release(); }
    }

    private sealed class PrefixIndex
    {
        private readonly Dictionary<(bool V6, int Prefix), HashSet<UInt128>> networks = new();
        public int Count { get; private set; }
        public static PrefixIndex Parse(string text, bool allowScore = false)
        {
            var result = new PrefixIndex();
            int lineNumber = 0;
            foreach (string raw in text.Split('\n'))
            {
                lineNumber++;
                string line = raw.Trim().TrimStart('\uFEFF').Split(['#', ';'])[0].Trim();
                if (line.Length == 0) continue;
                string[] columns = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (columns.Length > 1 && (!allowScore || columns.Length != 2
                    || !int.TryParse(columns[1], System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out int score) || score <= 0))
                    throw new FormatException(T("lists.invalidIp", lineNumber));
                line = columns[0];
                string[] parts = line.Split('/');
                if (parts.Length > 2 || !IpAddressNormalizer.TryParseLiteral(parts[0], out var address))
                    throw new FormatException(T("lists.invalidIp", lineNumber));
                bool v6 = address.AddressFamily == AddressFamily.InterNetworkV6;
                int bits = v6 ? 128 : 32;
                int prefix = bits;
                if (parts.Length == 2 && (!int.TryParse(parts[1], out prefix) || prefix < 0 || prefix > bits))
                    throw new FormatException(T("lists.invalidPrefix", lineNumber));
                if (address.IsIPv4MappedToIPv6)
                {
                    if (prefix < 96) throw new FormatException(T("lists.invalidMapped", lineNumber));
                    address = address.MapToIPv4(); prefix -= 96; bits = 32; v6 = false;
                }
                var group = (v6, prefix);
                if (!result.networks.TryGetValue(group, out var set)) result.networks[group] = set = [];
                if (set.Add(Value(address) & Mask(bits, prefix))) result.Count++;
            }
            if (result.Count == 0) throw new FormatException(T("lists.empty"));
            return result;
        }
        public bool Contains(IPAddress address)
        {
            bool v6 = address.AddressFamily == AddressFamily.InterNetworkV6;
            int bits = v6 ? 128 : 32;
            var value = Value(address);
            return networks.Any(x => x.Key.V6 == v6 && x.Value.Contains(value & Mask(bits, x.Key.Prefix)));
        }
        private static UInt128 Value(IPAddress address)
        {
            UInt128 value = 0;
            foreach (byte octet in address.GetAddressBytes()) value = (value << 8) | octet;
            return value;
        }
        private static UInt128 Mask(int bits, int prefix) => prefix == 0 ? 0 : UInt128.MaxValue << (bits - prefix);
    }
}
