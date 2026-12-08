using System.Globalization;
using System.Text.Json;

namespace BmsApp;

public static class Loc
{
    private static readonly Dictionary<string, Dictionary<string, string>> Data = new();

    public static string Lang { get; private set; } = "en";
    public static event Action? Changed;

    static Loc() => Load();

    private static string Dir => Path.Combine(AppContext.BaseDirectory, "lang");

    public static IReadOnlyList<string> Languages =>
        Data.Keys.OrderBy(l => l == "en" ? 0 : 1).ThenBy(l => l).ToList();

    private static void Load()
    {
        try
        {
            if (Directory.Exists(Dir))
            {
                foreach (var file in Directory.GetFiles(Dir, "*.json"))
                {
                    var code = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                    try
                    {
                        Data[code] = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))
                                     ?? new Dictionary<string, string>();
                    }
                    catch
                    {
                        Data[code] = new Dictionary<string, string>();
                    }
                }
            }
        }
        catch { /* ignore */ }
        if (Data.Count == 0) Data["en"] = new Dictionary<string, string>();
    }

    public static string T(string key)
    {
        if (Data.TryGetValue(Lang, out var d) && d.TryGetValue(key, out var s)) return s;
        if (Data.TryGetValue("en", out var e) && e.TryGetValue(key, out var es)) return es;
        return key;
    }

    public static string F(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);

    public static void SetLanguage(string lang, bool notify = true)
    {
        if (!Data.ContainsKey(lang)) lang = Data.ContainsKey("en") ? "en" : Data.Keys.First();
        Lang = lang;
        CultureInfo culture;
        try { culture = CultureInfo.GetCultureInfo(lang == "ru" ? "ru-RU" : lang == "en" ? "en-US" : lang); }
        catch { culture = CultureInfo.InvariantCulture; }
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
        if (notify) Changed?.Invoke();
    }

    public static void Init(string? saved)
    {
        var system = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var lang = !string.IsNullOrWhiteSpace(saved) && Data.ContainsKey(saved) ? saved
            : Data.ContainsKey(system) ? system
            : Data.ContainsKey("en") ? "en" : Data.Keys.First();
        SetLanguage(lang, notify: false);
    }
}
