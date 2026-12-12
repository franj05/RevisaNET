using System.Text;
using RevisaNET;
using Spectre.Console;

Console.OutputEncoding = Encoding.UTF8;
if (Console.IsOutputRedirected) AnsiConsole.Profile.Width = 180;
if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("RevisaNET necesita Windows.");
    return 1;
}
if (args.Contains("--help") || args.Contains("-h"))
{
    InteractiveMenu.ShowHelp();
    Console.WriteLine("Compatibilidad para automatización: --demo --once --samples N --all --details PID --inventory --no-dns");
    return 0;
}
if (args.Length == 0)
{
    if (Console.IsInputRedirected || Console.IsOutputRedirected)
    {
        Console.WriteLine("RevisaNET: abre RevisaNET.exe en una consola interactiva para usar el menú.\nLa demostración y el inventario están disponibles en el menú sin Administrador.\nPara automatización: --demo --once o --inventory.");
        return 0;
    }
    return await InteractiveMenu.RunAsync();
}
try
{
    return (await MonitorApplication.RunAsync(ApplicationOptions.Parse(args), false)).ExitCode;
}
catch (ArgumentException ex)
{
    AnsiConsole.Write(new Text(ex.Message, new Style(Color.Red)));
    return 2;
}
