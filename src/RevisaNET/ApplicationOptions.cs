// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
namespace RevisaNET;

public sealed record ApplicationOptions(bool Demo = false, bool ShowAll = false, bool Dns = true,
    bool Inventory = false, int? Samples = null, int? ProcessId = null, bool Dense = true, int AccumulationLimit = 30,
    bool GroupByName = true, bool ShowIdle = false)
{
    public static ApplicationOptions Parse(string[] args)
    {
        var options = new ApplicationOptions();
        for (int i = 0; i < args.Length; i++)
        {
            options = args[i] switch
            {
                "--demo" => options with { Demo = true },
                "--all" => options with { ShowAll = true },
                "--by-pid" => options with { GroupByName = false },
                "--show-idle" => options with { ShowIdle = true },
                "--no-dns" => options with { Dns = false },
                "--inventory" => options with { Inventory = true },
                "--once" => options with { Samples = 1 },
                "--samples" => options with { Samples = Number(args, ref i, false) },
                "--details" => options with { ProcessId = Number(args, ref i, true) },
                _ => throw new ArgumentException(T("options.unknown", args[i]))
            };
        }
        if (options.Demo && options.Inventory) throw new ArgumentException(T("options.mixed"));
        return options;
    }

    private static int Number(string[] args, ref int index, bool allowZero)
    {
        if (++index >= args.Length || !int.TryParse(args[index], out int value) || value < (allowZero ? 0 : 1))
            throw new ArgumentException(allowZero ? T("options.pid") : T("options.samples"));
        return value;
    }
}
