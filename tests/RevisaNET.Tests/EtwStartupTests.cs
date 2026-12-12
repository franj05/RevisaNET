// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Security.Principal;
using RevisaNET.Services;

namespace RevisaNET.Tests;

public sealed class EtwStartupTests
{
    [AdministratorFact]
    public async Task KernelCaptureStartsSamplesAndStopsAcrossConsecutiveSessions()
    {
        // This intentionally exercises TraceEvent itself: accessing Source before enabling the
        // kernel provider fails here with the exact production error reported by the user.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var monitor = new NetworkMonitorService(new ProcessInspector());
            await Task.Delay(TimeSpan.FromSeconds(1.1));
            Assert.Null(monitor.CaptureFailure);
            var snapshot = monitor.Sample();
            Assert.True(snapshot.Interval > TimeSpan.Zero);
            Assert.True(snapshot.DownloadBytesPerSecond >= 0);
            Assert.True(snapshot.UploadBytesPerSecond >= 0);
        }
    }
}

public sealed class AdministratorFactAttribute : FactAttribute
{
    public AdministratorFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "ETW integration requires Windows.";
            return;
        }
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            Skip = "ETW integration requires an Administrator test session.";
    }
}
