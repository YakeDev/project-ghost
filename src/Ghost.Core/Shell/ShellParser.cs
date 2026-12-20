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

/// <summary>One pipeline of a script, how it connects to the previous one, and its redirections.</summary>
public sealed record ScriptStep(CommandLine Pipeline, string Connector, string? InputFile, string? OutputFile, bool Append, bool Quiet = false);

/// <summary>A full command line: pipelines joined by ;, &amp;&amp; or ||.</summary>
public sealed record ShellScript(IReadOnlyList<ScriptStep> Steps);

/// <summary>
/// The terminal's full grammar, closer to a real shell while staying closed: pipelines joined by ;, &amp;&amp; and ||,
/// redirections &gt;, &gt;&gt;, &lt; and 2&gt;/dev/null, $HOME-style variables and ~. Command substitution, subshells,
/// background jobs and brace expansion stay refused. Unquoted words holding * or ? are marked for globbing.
/// </summary>
public static class ScriptParser
{
    public const int MaxSteps = 8;
    /// <summary>Marks a word whose unquoted * or ? must be expanded against the virtual file system.</summary>
    public const char GlobMark = '\u0001';

    private enum Token { Word, Pipe, Semicolon, And, Or, Out, Append, In, Quiet }

    public static bool TryParse(string? input, IReadOnlyDictionary<string, string> variables, out ShellScript script, out string error)
    {
        script = new ShellScript(Array.Empty<ScriptStep>());
        error = "";
        if (string.IsNullOrWhiteSpace(input)) { error = "Saisis une commande."; return false; }
        if (input.Length > ShellParser.MaxInputLength || input.Any(char.IsControl)) { error = "Saisie invalide ou trop longue."; return false; }

        var tokens = new List<(Token Kind, string Text)>();
        var word = new System.Text.StringBuilder();
        bool inWord = false, glob = false;
        char? quote = null;
        void EndWord()
        {
            if (!inWord) return;
            tokens.Add((Token.Word, (glob ? GlobMark.ToString() : "") + word));
            word.Clear();
            inWord = glob = false;
        }
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (quote == '\'')
            {
                if (c == '\'') quote = null; else word.Append(c);
                continue;
            }
            if (c == '$' && quote != '\'')
            {
                var name = new string(input.Skip(i + 1).TakeWhile(ch => char.IsAsciiLetterOrDigit(ch) || ch == '_').ToArray());
                if (name.Length == 0 || !variables.TryGetValue(name, out var value))
                {
                    error = name.Length == 0
                        ? "La substitution $(…) ou ${…} n'existe pas dans la simulation."
                        : $"${name} : variable inconnue. Disponibles : " + string.Join(", ", variables.Keys.Select(k => "$" + k)) + ".";
                    return false;
                }
                word.Append(value);
                inWord = true;
                i += name.Length;
                continue;
            }
            if (quote == '"')
            {
                if (c == '"') quote = null;
                else if (c == '`') { error = "La substitution `…` n'existe pas dans la simulation."; return false; }
                else word.Append(c);
                continue;
            }
            switch (c)
            {
                case '\'' or '"': quote = c; inWord = true; continue;
                case ' ' or '\t': EndWord(); continue;
                case '~' when !inWord && (i + 1 == input.Length || input[i + 1] is '/' or ' '):
                    word.Append(variables.TryGetValue("HOME", out var home) ? home : "~"); inWord = true; continue;
                case '*' or '?': glob = true; word.Append(c); inWord = true; continue;
                case '|' when i + 1 < input.Length && input[i + 1] == '|': EndWord(); tokens.Add((Token.Or, "||")); i++; continue;
                case '|': EndWord(); tokens.Add((Token.Pipe, "|")); continue;
                case '&' when i + 1 < input.Length && input[i + 1] == '&': EndWord(); tokens.Add((Token.And, "&&")); i++; continue;
                case ';': EndWord(); tokens.Add((Token.Semicolon, ";")); continue;
                case '>' when i + 1 < input.Length && input[i + 1] == '>': EndWord(); tokens.Add((Token.Append, ">>")); i++; continue;
                case '>':
                    // 2>/dev/null hides the error message of its command; 2>&1 is accepted (errors already show in the terminal).
                    if (inWord && word.ToString() == "2")
                    {
                        word.Clear(); inWord = false;
                        var rest = input[(i + 1)..];
                        var skip = rest.StartsWith("/dev/null", StringComparison.Ordinal) ? 9 : rest.StartsWith("&1", StringComparison.Ordinal) ? 2 : -1;
                        if (skip < 0) { error = "Seuls 2>/dev/null et 2>&1 sont acceptés pour les erreurs."; return false; }
                        if (skip == 9) tokens.Add((Token.Quiet, "2>/dev/null"));
                        i += skip;
                        continue;
                    }
                    EndWord(); tokens.Add((Token.Out, ">")); continue;
                case '<': EndWord(); tokens.Add((Token.In, "<")); continue;
                case '&': error = "Les tâches en arrière-plan (&) n'existent pas dans la simulation."; return false;
                case '`' or '(' or ')' or '{' or '}':
                    error = $"L'opérateur '{c}' n'existe pas dans la simulation. Utilise |, ;, &&, ||, > ou <."; return false;
            }
            word.Append(c);
            inWord = true;
        }
        if (quote is not null) { error = "Guillemet non fermé."; return false; }
        EndWord();

        var steps = new List<ScriptStep>();
        var stages = new List<IReadOnlyList<string>>();
        var words = new List<string>();
        string connector = ";";
        string? inputFile = null, outputFile = null;
        var append = false;
        var quiet = false;
        var problem = "";
        bool Flush(bool final)
        {
            if (words.Count > 0) { stages.Add(words.ToArray()); words = new List<string>(); }
            else if (stages.Count > 0 || inputFile is not null || outputFile is not null) { problem = "Commande vide."; return false; }
            if (stages.Count == 0) { if (final && steps.Count > 0 && connector == ";") return true; problem = "Commande vide."; return false; }
            if (stages.Count > ShellParser.MaxStages) { problem = $"Un pipeline est limité à {ShellParser.MaxStages} commandes."; return false; }
            if (stages.Any(s => s.Count > ShellParser.MaxArguments + 1)) { problem = $"Une commande est limitée à {ShellParser.MaxArguments} arguments."; return false; }
            steps.Add(new ScriptStep(new CommandLine(stages.ToArray()), connector, inputFile, outputFile, append, quiet));
            stages = new List<IReadOnlyList<string>>();
            inputFile = outputFile = null;
            append = quiet = false;
            return true;
        }
        for (var t = 0; t < tokens.Count; t++)
        {
            var (kind, text) = tokens[t];
            switch (kind)
            {
                case Token.Word: words.Add(text); break;
                case Token.Quiet: quiet = true; break;
                case Token.Pipe:
                    if (words.Count == 0) { error = "Étape vide dans le pipeline."; return false; }
                    stages.Add(words.ToArray()); words = new List<string>(); break;
                case Token.Out or Token.Append or Token.In:
                    if (t + 1 >= tokens.Count || tokens[t + 1].Kind != Token.Word) { error = $"Il manque un fichier après {text}."; return false; }
                    var target = tokens[++t].Text.TrimStart(GlobMark);
                    if (kind == Token.In) inputFile = target; else { outputFile = target; append = kind == Token.Append; }
                    break;
                default:
                    if (!Flush(false)) { error = problem; return false; }
                    connector = text;
                    break;
            }
        }
        if (!Flush(true)) { error = problem; return false; }
        if (steps.Count > MaxSteps) { error = $"Une ligne est limitée à {MaxSteps} commandes enchaînées."; return false; }
        script = new ShellScript(steps);
        return true;
    }
}
