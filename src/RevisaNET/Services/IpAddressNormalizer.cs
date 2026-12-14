// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace RevisaNET.Services;

/// <summary>Normalizes addresses for risk lookup, without changing scoped socket identities used by ETW.</summary>
public static class IpAddressNormalizer
{
    public static IPAddress Normalize(IPAddress address)
        => address.IsIPv4MappedToIPv6 ? address.MapToIPv4()
            : address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0
                ? new IPAddress(address.GetAddressBytes()) : address;

    public static bool TryParse(string? endpoint, [NotNullWhen(true)] out IPAddress? address)
    {
        if (!TryParseEndpoint(endpoint, out address)) return false;
        address = Normalize(address);
        return true;
    }

    private static bool TryParseEndpoint(string? endpoint, [NotNullWhen(true)] out IPAddress? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(endpoint)) return false;
        string value = endpoint.Trim();
        if (value.StartsWith('['))
        {
            int closing = value.IndexOf(']');
            if (closing < 0) return false;
            string suffix = value[(closing + 1)..];
            if (suffix.Length > 0 && (suffix[0] != ':' || !ValidPort(suffix[1..]))) return false;
            return TryParseLiteral(value[1..closing], out address)
                && (address.AddressFamily == AddressFamily.InterNetworkV6 || value[1..closing].Contains(':'));
        }
        // A bare IPv6 literal is never split at its last colon: that could corrupt a valid address.
        if (TryParseLiteral(value, out address)) return true;
        int separator = value.IndexOf(':');
        return separator > 0 && separator == value.LastIndexOf(':') && ValidPort(value[(separator + 1)..])
            && TryParseLiteral(value[..separator], out address) && address.AddressFamily == AddressFamily.InterNetwork;
    }

    internal static bool TryParseLiteral(string value, [NotNullWhen(true)] out IPAddress? address)
    {
        address = null;
        if (value.Length == 0 || value.Any(char.IsWhiteSpace) || value.Contains('[') || value.Contains(']')) return false;
        int scope = value.IndexOf('%');
        if (scope >= 0)
        {
            if (!value.Contains(':') || scope == value.Length - 1
                || value[(scope + 1)..].Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' and not '-' and not '.')) return false;
            value = value[..scope];
        }
        if (!value.Contains(':'))
        {
            // IPAddress also accepts legacy shortened, hexadecimal and octal IPv4 forms; feeds must not.
            var octets = value.Split('.');
            if (octets.Length != 4 || octets.Any(o => o.Length == 0 || (o.Length > 1 && o[0] == '0')
                || !byte.TryParse(o, NumberStyles.None, CultureInfo.InvariantCulture, out _))) return false;
        }
        if (!IPAddress.TryParse(value, out address)) return false;
        return true;
    }

    private static bool ValidPort(string value)
        => ushort.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _);
}
