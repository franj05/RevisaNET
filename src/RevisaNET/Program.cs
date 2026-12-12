// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Text;
using RevisaNET;
using Spectre.Console;

Console.OutputEncoding = Encoding.UTF8;
if (Console.IsOutputRedirected) AnsiConsole.Profile.Width = 180;
if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine(T("program.windows"));
    return 1;
}
if (args.Contains("--help") || args.Contains("-h"))
{
    InteractiveMenu.ShowHelp();
    Console.WriteLine(T("program.automation"));
    return 0;
}
if (args.Length == 0)
{
    if (Console.IsInputRedirected || Console.IsOutputRedirected)
    {
        Console.WriteLine(T("program.redirected"));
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
