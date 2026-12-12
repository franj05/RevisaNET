namespace RevisaNET;

public sealed record ApplicationOptions(bool Demo = false, bool ShowAll = false, bool Dns = true,
    bool Inventory = false, int? Samples = null, int? ProcessId = null)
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
                "--no-dns" => options with { Dns = false },
                "--inventory" => options with { Inventory = true },
                "--once" => options with { Samples = 1 },
                "--samples" => options with { Samples = Number(args, ref i, false) },
                "--details" => options with { ProcessId = Number(args, ref i, true) },
                _ => throw new ArgumentException($"Opción desconocida: {args[i]}. Abre la aplicación sin argumentos para usar el menú.")
            };
        }
        if (options.Demo && options.Inventory) throw new ArgumentException("El inventario consulta puertos reales y no se combina con la demostración.");
        return options;
    }

    private static int Number(string[] args, ref int index, bool allowZero)
    {
        if (++index >= args.Length || !int.TryParse(args[index], out int value) || value < (allowZero ? 0 : 1))
            throw new ArgumentException(allowZero ? "Especifica un PID válido (0 o mayor)." : "Especifica un número de muestras mayor que cero.");
        return value;
    }
}
