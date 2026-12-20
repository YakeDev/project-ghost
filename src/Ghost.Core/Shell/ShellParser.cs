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
        if (string.IsNullOrWhiteSpace(input)) return Fail("Enter a command.", out error);
        if (input.Length > MaxInputLength || input.Any(char.IsControl))
            return Fail("Invalid or oversized input.", out error);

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
                    if (words.Count == 0) return Fail("Empty pipeline stage.", out error);
                    stages.Add(words.ToArray());
                    words.Clear();
                }
                continue;
            }
            if (RefusedOperators.Contains(c))
                return Fail($"Shell operator '{c}' is not supported in the simulation. Only | is available.", out error);
            word.Append(c);
            inWord = true;
        }
        if (quote is not null) return Fail("Unclosed quote.", out error);
        if (inWord) words.Add(word.ToString());
        if (words.Count == 0) return Fail(stages.Count == 0 ? "Enter a command." : "Empty pipeline stage.", out error);
        stages.Add(words.ToArray());

        if (stages.Count > MaxStages) return Fail($"A pipeline is limited to {MaxStages} commands.", out error);
        if (stages.Any(s => s.Count > MaxArguments + 1))
            return Fail($"A command is limited to {MaxArguments} arguments.", out error);
        line = new CommandLine(stages);
        return true;
    }

    private static bool Fail(string message, out string error)
    {
        error = message;
        return false;
    }
}
