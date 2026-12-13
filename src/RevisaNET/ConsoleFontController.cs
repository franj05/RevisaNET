// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Runtime.InteropServices;

namespace RevisaNET;

/// <summary>Opt-in classic-console font changes only. Terminal profiles remain under user control.</summary>
public sealed class ConsoleFontController : IDisposable
{
    private FontInfo? original;
    public bool Apply(int height)
    {
        if (!OperatingSystem.IsWindows() || Console.IsOutputRedirected || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WT_SESSION"))) return false;
        var font = new FontInfo { Size = (uint)Marshal.SizeOf<FontInfo>(), FaceName = "" };
        if (!GetCurrentConsoleFontEx(GetStdHandle(-11), false, ref font)) return false;
        original ??= font;
        font.FontSize.X = 0;
        font.FontSize.Y = (short)height;
        return SetCurrentConsoleFontEx(GetStdHandle(-11), false, ref font);
    }
    public void Restore()
    {
        if (original is not { } font) return;
        SetCurrentConsoleFontEx(GetStdHandle(-11), false, ref font);
        original = null;
    }
    public void Dispose() => Restore();
    [StructLayout(LayoutKind.Sequential)] private struct Coord { public short X; public short Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FontInfo
    {
        public uint Size;
        public uint Font;
        public Coord FontSize;
        public int Family;
        public int Weight;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FaceName;
    }
    [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCurrentConsoleFontEx(IntPtr handle, bool maximum, ref FontInfo font);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetCurrentConsoleFontEx(IntPtr handle, bool maximum, ref FontInfo font);
}
