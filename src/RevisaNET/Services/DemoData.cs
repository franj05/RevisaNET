// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Net;
using RevisaNET.Models;

namespace RevisaNET.Services;

public static class DemoData
{
    public static NetworkSnapshot Create(int tick)
    {
        var browser = new FlowKey(4100, "TCP", IPAddress.Parse("192.168.1.10"), 51001, IPAddress.Parse("1.1.1.1"), 443);
        var cloud = new FlowKey(4200, "UDP", IPAddress.Parse("192.168.1.10"), 51002, IPAddress.Parse("8.8.8.8"), 443);
        var suspicious = new FlowKey(4300, "TCP", IPAddress.Parse("192.168.1.10"), 51003, IPAddress.Parse("203.0.113.66"), 80);
        var listener = new FlowKey(4400, "TCP", IPAddress.Any, 8080, null, 0);
        var scale = 1 + (tick % 3) * .1;
        return NetworkSnapshot.Create([
            new(browser, (long)(2_500_000 * scale), 80_000), new(cloud, 400_000, 1_000_000), new(suspicious, 100_000, 10_000)
        ], [new(browser, "ESTABLISHED"), new(cloud, "DATAGRAMA"), new(suspicious, "ESTABLISHED"), new(listener, "LISTENING")],
            TimeSpan.FromSeconds(1), pid => pid switch { 4100 => T("demo.browser"), 4200 => T("demo.cloud"), 4300 => T("demo.alert"), _ => T("demo.server") });
    }
}
