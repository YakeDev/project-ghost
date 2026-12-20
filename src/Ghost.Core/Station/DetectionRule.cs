using System.Text.RegularExpressions;

namespace Ghost.Core.Station;

/// <summary>
/// A detection rule written by the operator, inspired by Sigma: select the log lines that contain every keyword
/// (and none of the exclusions), group them by source address, and raise an alert when a source reaches the
/// threshold. Rules then run by themselves in later missions and in Night Watch.
/// </summary>
public sealed class DetectionRule
{
    public const int MaxKeywords = 4;

    public string Title { get; set; } = "";
    public List<string> Keywords { get; set; } = new();
    public List<string> Exclude { get; set; } = new();
    public int Threshold { get; set; } = 1;

    private static readonly Regex Source = new(@"(?:from |SRC=|rhost=|client )(\d{1,3}(?:\.\d{1,3}){3})",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static bool IsValid(DetectionRule rule) =>
        rule.Title is { Length: > 0 and <= 60 } &&
        rule.Keywords is { Count: > 0 and <= MaxKeywords } && rule.Keywords.All(k => k is { Length: > 1 and <= 64 }) &&
        rule.Exclude is { Count: <= MaxKeywords } && rule.Exclude.All(k => k is { Length: > 0 and <= 64 }) &&
        rule.Threshold is >= 1 and <= 1000;

    /// <summary>Parses the rule format shown in the editor: title, keywords, exclude, threshold, one per line.</summary>
    public static bool TryParse(string text, out DetectionRule rule, out string error)
    {
        rule = new DetectionRule();
        error = "";
        foreach (var raw in (text ?? "").Split('\n').Take(16))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var colon = line.IndexOf(':');
            if (colon <= 0) { error = $"Ligne incomprise : « {line} ». Format attendu : clé: valeur"; return false; }
            var key = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();
            switch (key)
            {
                case "title" or "titre": rule.Title = value; break;
                case "keywords" or "mots-clés" or "mots-cles":
                    rule.Keywords = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); break;
                case "exclude" or "exclure":
                    rule.Exclude = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(); break;
                case "threshold" or "seuil":
                    if (!int.TryParse(value, out var n)) { error = "Le seuil doit être un nombre."; return false; }
                    rule.Threshold = n; break;
                default: error = $"Clé inconnue : {key}. Clés : title, keywords, exclude, threshold."; return false;
            }
        }
        if (!IsValid(rule))
        {
            error = "Règle incomplète : il faut un titre, 1 à 4 mots-clés d'au moins 2 caractères et un seuil entre 1 et 1000.";
            return false;
        }
        return true;
    }

    public string Format() =>
        $"title: {Title}\nkeywords: {string.Join(", ", Keywords)}\n" +
        (Exclude.Count > 0 ? $"exclude: {string.Join(", ", Exclude)}\n" : "") + $"threshold: {Threshold}";

    public sealed record Hit(string Source, int Count, string FirstLine);

    /// <summary>Runs the rule over a log. Lines without a source address are grouped under "-".</summary>
    public IReadOnlyList<Hit> Evaluate(string log)
    {
        var groups = new Dictionary<string, (int Count, string First)>(StringComparer.Ordinal);
        foreach (var line in (log ?? "").Split('\n'))
        {
            if (line.Length == 0 || !Keywords.All(k => line.Contains(k, StringComparison.OrdinalIgnoreCase)) ||
                Exclude.Any(k => line.Contains(k, StringComparison.OrdinalIgnoreCase))) continue;
            var match = Source.Match(line);
            var source = match.Success ? match.Groups[1].Value : "-";
            groups[source] = groups.TryGetValue(source, out var g) ? (g.Count + 1, g.First) : (1, line);
        }
        return groups.Where(g => g.Value.Count >= Threshold)
            .OrderByDescending(g => g.Value.Count).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new Hit(g.Key, g.Value.Count, g.Value.First)).ToArray();
    }
}
