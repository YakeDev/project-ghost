using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ghost.Core.Localization;

/// <summary>
/// Gettext-style translation: English text is the key, catalogs map it to another language.
/// Keys may contain numbered placeholders ({0}, {1}) that match the runtime values of
/// interpolated messages, e.g. "Objective {0}: confirmed." Unknown text is returned unchanged,
/// so the game never shows an empty label. Catalogs are embedded JSON files (Localization/fr.json).
/// </summary>
public static class Localizer
{
    public const string English = "en";
    public const string French = "fr";

    private static readonly Dictionary<string, Lazy<Catalog>> Catalogs = new(StringComparer.Ordinal)
    {
        [French] = new(() => Catalog.Load(French))
    };

    public static string Translate(string? text, string language)
    {
        if (string.IsNullOrEmpty(text) || !Catalogs.TryGetValue(language, out var catalog)) return text ?? "";
        return catalog.Value.Translate(text, depth: 0);
    }

    public static bool Contains(string language, string key) =>
        Catalogs.TryGetValue(language, out var catalog) && catalog.Value.Contains(key);

    public static IReadOnlyCollection<string> Keys(string language) =>
        Catalogs.TryGetValue(language, out var catalog) ? catalog.Value.Keys : Array.Empty<string>();

    private sealed class Catalog
    {
        private readonly Dictionary<string, string> _exact = new(StringComparer.Ordinal);
        private readonly List<(Regex Pattern, string Template, int Literal)> _patterns = new();
        private readonly Dictionary<string, string> _cache = new(StringComparer.Ordinal);
        private static readonly Regex Placeholder = new(@"\{(\d)\}", RegexOptions.CultureInvariant);

        public IReadOnlyCollection<string> Keys => _exact.Keys;
        public bool Contains(string key) => _exact.ContainsKey(key);

        public static Catalog Load(string language)
        {
            var catalog = new Catalog();
            var assembly = typeof(Localizer).Assembly;
            using var stream = assembly.GetManifestResourceStream($"Ghost.Core.Localization.{language}.json")
                ?? throw new InvalidOperationException($"Missing embedded catalog '{language}'.");
            var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
                ?? new Dictionary<string, string>();
            foreach (var (key, value) in entries)
            {
                if (key.StartsWith("//", StringComparison.Ordinal)) continue;
                catalog._exact[key] = value;
                if (!Placeholder.IsMatch(key)) continue;
                var pattern = "^" + Placeholder.Replace(Regex.Escape(key).Replace(@"\{", "{"), m => $"(?<a{m.Groups[1].Value}>.+?)") + "$";
                catalog._patterns.Add((new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant),
                    value, Placeholder.Replace(key, "").Length));
            }
            // Most specific patterns first: the more literal text a key has, the earlier it is tried.
            catalog._patterns.Sort((a, b) => b.Literal.CompareTo(a.Literal));
            return catalog;
        }

        public string Translate(string text, int depth)
        {
            lock (_cache)
                if (_cache.TryGetValue(text, out var cached)) return cached;
            var result = TranslateUncached(text, depth);
            lock (_cache)
                if (_cache.Count < 4096) _cache[text] = result;
            return result;
        }

        private string TranslateUncached(string text, int depth)
        {
            if (_exact.TryGetValue(text, out var exact) && !Placeholder.IsMatch(text)) return exact;
            foreach (var (pattern, template, _) in _patterns)
            {
                var match = pattern.Match(text);
                if (!match.Success) continue;
                return Placeholder.Replace(template, m =>
                {
                    var value = match.Groups["a" + m.Groups[1].Value].Value;
                    return depth < 2 ? Translate(value, depth + 1) : value;
                });
            }
            // Multi-line text: translate each line on its own (shell output, lists).
            if (text.Contains('\n'))
            {
                var lines = text.Split('\n');
                var translated = lines.Select(l => l.Length == 0 ? l : Translate(l, depth + 1)).ToArray();
                return string.Join('\n', translated);
            }
            return text;
        }
    }
}
