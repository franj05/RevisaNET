// RevisaNET · Francisco Reyes (franj05)
// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Text.Json;

namespace RevisaNET.Localization;

public static class I18n
{
    private static readonly AsyncLocal<string?> language = new();
    private static readonly IReadOnlyDictionary<string, string> spanish = Load("es");
    private static readonly IReadOnlyDictionary<string, string> english = Load("en");
    public static string Language => language.Value ?? "es";
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Language == "en" ? "en-US" : "es-ES");
    public static IReadOnlyDictionary<string, string> Spanish => spanish;
    public static IReadOnlyDictionary<string, string> English => english;
    public static void SetLanguage(string code)
    {
        if (code is not ("es" or "en")) throw new ArgumentException("Supported languages: es, en.", nameof(code));
        language.Value = code;
    }
    public static string T(string key, params object?[] values)
    {
        var selected = Language == "en" ? english : spanish;
        string value = selected.TryGetValue(key, out var text) ? text : spanish.TryGetValue(key, out var fallback) ? fallback : key;
        return values.Length == 0 ? value : string.Format(Culture, value, values);
    }
    private static IReadOnlyDictionary<string, string> Load(string code)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "locales", code + ".json");
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? new(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new Dictionary<string, string>(); }
    }
}
