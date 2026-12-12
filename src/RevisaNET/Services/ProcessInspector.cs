using System.ComponentModel;
using System.Diagnostics;

namespace RevisaNET.Services;

public sealed class ProcessInspector
{
    private readonly Dictionary<int, (DateTimeOffset Expires, string Name)> names = new();
    public string GetName(int pid)
    {
        if (pid == 0) return "Sistema / sin propietario";
        if (pid < 0) return "Proceso no identificado";
        if (names.TryGetValue(pid, out var entry) && entry.Expires > DateTimeOffset.UtcNow) return entry.Name;
        string name;
        try
        {
            using var process = Process.GetProcessById(pid);
            name = process.ProcessName;
            try
            {
                var description = process.MainModule?.FileVersionInfo.FileDescription;
                if (!string.IsNullOrWhiteSpace(description) && !name.Equals(description, StringComparison.OrdinalIgnoreCase))
                    name = $"{description} ({name})";
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException) { }
        }
        catch (Exception ex) when (ex is ArgumentException or Win32Exception or InvalidOperationException) { name = "Proceso finalizado / protegido"; }
        if (names.Count > 4096)
            foreach (var key in names.Where(x => x.Value.Expires <= DateTimeOffset.UtcNow).Select(x => x.Key).ToArray()) names.Remove(key);
        names[pid] = (DateTimeOffset.UtcNow.AddSeconds(10), name);
        return name;
    }

    public IReadOnlyList<string> GetModules(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.Modules.Cast<ProcessModule>().Select(x => x.FileName).Distinct().Order().ToArray();
        }
        catch (Exception ex) when (ex is ArgumentException or Win32Exception or InvalidOperationException or NotSupportedException)
        { return ["No se pueden consultar módulos: el proceso terminó o está protegido."]; }
    }

    public async Task<IReadOnlyList<string>> GetServicesAsync(int pid, CancellationToken token)
    {
        // tasklist is bundled with Windows; its CSV output is localized, so display the service field unchanged.
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tasklist.exe"),
                Arguments = $"/svc /fi \"PID eq {pid}\" /fo csv /nh", RedirectStandardOutput = true,
                RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
            });
            if (process is null) return [];
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            try
            {
                var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
                await process.WaitForExitAsync(timeout.Token);
                string output = await outputTask;
                return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill();
                return ["Consulta de servicios cancelada."];
            }
        }
        catch (Win32Exception) { return ["No se pudo consultar tasklist /svc."]; }
    }
}
