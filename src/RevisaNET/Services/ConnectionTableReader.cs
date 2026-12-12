// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;
using RevisaNET.Models;

namespace RevisaNET.Services;

public sealed record ConnectionTableResult(IReadOnlyList<ConnectionInfo> Connections, string? Warning);

/// <summary>IP Helper OWNER_PID tables, including listeners and IPv6. UDP has no remote endpoint/state.</summary>
public sealed class ConnectionTableReader
{
    public ConnectionTableResult Read()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException(T("common.windows"));
        var rows = new List<ConnectionInfo>();
        var errors = new List<string>();
        foreach (var family in new[] { 2, 23 })
        foreach (var tcp in new[] { true, false })
        {
            try { rows.AddRange(ReadTable(family, tcp)); }
            catch (Win32Exception ex) { errors.Add($"{(tcp ? "TCP" : "UDP")}/{(family == 2 ? "IPv4" : "IPv6")}: {ex.NativeErrorCode}"); }
        }
        return new ConnectionTableResult(rows, errors.Count == 0 ? null : T("tables.incomplete") + string.Join(", ", errors));
    }

    private static IReadOnlyList<ConnectionInfo> ReadTable(int family, bool tcp)
    {
        int size = 0;
        var error = Query(IntPtr.Zero, ref size, family, tcp);
        if (error != 122 && error != 0) throw new Win32Exception((int)error);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            int allocated = Math.Max(size, 4);
            var buffer = Marshal.AllocHGlobal(allocated);
            try
            {
                error = Query(buffer, ref size, family, tcp);
                if (error == 122) continue; // Connections may change between size query and copy.
                if (error != 0) throw new Win32Exception((int)error);
                int count = Marshal.ReadInt32(buffer);
                int rowSize = tcp ? (family == 2 ? 24 : 56) : (family == 2 ? 12 : 28);
                if (count < 0 || count > (allocated - 4) / rowSize)
                    throw new Win32Exception(13, T("tables.invalidSize"));
                var result = new List<ConnectionInfo>(count);
                for (int i = 0; i < count; i++)
                {
                    var row = IntPtr.Add(buffer, 4 + i * rowSize);
                    bool v4 = family == 2;
                    int localOffset = tcp && v4 ? 4 : 0;
                    int localPortOffset = v4 ? (tcp ? 8 : 4) : 20;
                    var local = Address(row, localOffset, v4, v4 ? 0 : UInt(row, 16));
                    IPAddress? remote = tcp ? Address(row, v4 ? 12 : 24, v4, v4 ? 0 : UInt(row, 40)) : null;
                    var state = tcp ? TcpState(UInt(row, v4 ? 0 : 48)) : "UDP_ABIERTO";
                    if (state == "LISTENING") remote = null;
                    result.Add(new ConnectionInfo(new FlowKey(unchecked((int)UInt(row, tcp ? (v4 ? 20 : 52) : (v4 ? 8 : 24))),
                        tcp ? "TCP" : "UDP", local, Port(row, localPortOffset), remote,
                        tcp && remote is not null ? Port(row, v4 ? 16 : 44) : 0), state));
                }
                return result;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        throw new Win32Exception(122, T("tables.changed"));
    }

    private static uint Query(IntPtr buffer, ref int size, int family, bool tcp) => tcp
        ? GetExtendedTcpTable(buffer, ref size, true, family, 5, 0)
        : GetExtendedUdpTable(buffer, ref size, true, family, 1, 0);
    private static uint UInt(IntPtr row, int offset) => unchecked((uint)Marshal.ReadInt32(row, offset));
    private static int Port(IntPtr row, int offset) => (Marshal.ReadByte(row, offset) << 8) | Marshal.ReadByte(row, offset + 1);
    private static IPAddress Address(IntPtr row, int offset, bool v4, uint scope)
    {
        var bytes = new byte[v4 ? 4 : 16];
        Marshal.Copy(IntPtr.Add(row, offset), bytes, 0, bytes.Length);
        return v4 ? new IPAddress(bytes) : new IPAddress(bytes, scope);
    }
    private static string TcpState(uint state) => state switch
    {
        1 => "CLOSED", 2 => "LISTENING", 3 => "SYN_SENT", 4 => "SYN_RECEIVED", 5 => "ESTABLISHED",
        6 => "FIN_WAIT_1", 7 => "FIN_WAIT_2", 8 => "CLOSE_WAIT", 9 => "CLOSING", 10 => "LAST_ACK",
        11 => "TIME_WAIT", 12 => "DELETE_TCB", _ => $"ESTADO_{state}"
    };
    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order, int family, int tableClass, uint reserved);
    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(IntPtr table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order, int family, int tableClass, uint reserved);
}
