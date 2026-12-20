namespace Ghost.Core.Shell;

/// <summary>One parsed command line: a pipeline of one or more stages, each a command name and its arguments.</summary>
public sealed record CommandLine(IReadOnlyList<IReadOnlyList<string>> Stages);

/// <summary>
/// Tokenizes player input for the simulated shell. Supports words, single and double quotes
/// (always literal, no expansion) and the pipe operator. Every other shell operator is refused,
/// so nothing can be chained, redirected, substituted or sent to a host shell.
/// </summary>
public static class ShellParser
{
    public const int MaxInputLength = 512;
    public const int MaxStages = 6;
    public const int MaxArguments = 16;

    private const string RefusedOperators = ";&<>$`(){}";

    public static bool TryParse(string? input, out CommandLine line, out string error)
    {
        line = new CommandLine(Array.Empty<IReadOnlyList<string>>());
        error = "";
        if (string.IsNullOrWhiteSpace(input)) return Fail("Saisis une commande.", out error);
        if (input.Length > MaxInputLength || input.Any(char.IsControl))
            return Fail("Saisie invalide ou trop longue.", out error);

        var stages = new List<IReadOnlyList<string>>();
        var words = new List<string>();
        var word = new System.Text.StringBuilder();
        var inWord = false;
        char? quote = null;

        foreach (var c in input)
        {
            if (quote is not null)
            {
                if (c == quote) quote = null;
                else word.Append(c);
                continue;
            }
            if (c is '\'' or '"') { quote = c; inWord = true; continue; }
            if (c == ' ' || c == '|')
            {
                if (inWord) { words.Add(word.ToString()); word.Clear(); inWord = false; }
                if (c == '|')
                {
                    if (words.Count == 0) return Fail("Étape vide dans le pipeline.", out error);
                    stages.Add(words.ToArray());
                    words.Clear();
                }
                continue;
            }
            if (RefusedOperators.Contains(c))
                return Fail($"L'opérateur '{c}' n'existe pas dans la simulation. Seul | est disponible.", out error);
            word.Append(c);
            inWord = true;
        }
        if (quote is not null) return Fail("Guillemet non fermé.", out error);
        if (inWord) words.Add(word.ToString());
        if (words.Count == 0) return Fail(stages.Count == 0 ? "Saisis une commande." : "Étape vide dans le pipeline.", out error);
        stages.Add(words.ToArray());

        if (stages.Count > MaxStages) return Fail($"Un pipeline est limité à {MaxStages} commandes.", out error);
        if (stages.Any(s => s.Count > MaxArguments + 1))
            return Fail($"Une commande est limitée à {MaxArguments} arguments.", out error);
        line = new CommandLine(stages);
        return true;
    }

    private static bool Fail(string message, out string error)
    {
        error = message;
        return false;
    }
}
