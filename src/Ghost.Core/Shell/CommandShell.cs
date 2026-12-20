using System.Globalization;
using System.Text.RegularExpressions;

namespace Ghost.Core.Shell;

/// <summary>
/// Executes command lines against a closed registry of simulated commands: pipelines joined by ;, &amp;&amp; and ||,
/// redirections into the player's own files, globbing, variables and history. The output of each stage becomes
/// the input of the next. No host process, file or network is reached.
/// </summary>
public sealed class CommandShell
{
    public const int MaxOutputLength = 64 * 1024;
    public const int MaxHistory = 200;

    private readonly Dictionary<string, IShellCommand> _commands = new(StringComparer.Ordinal);
    private readonly IShellFileSystem? _fileSystem;
    private readonly List<string> _history = new();

    public CommandShell(IShellFileSystem? fileSystem, IEnumerable<IShellCommand> commands)
    {
        _fileSystem = fileSystem is null or IWritableShellFileSystem ? fileSystem : new OverlayFileSystem(fileSystem);
        foreach (var command in commands) _commands[command.Name] = command;
        foreach (var command in MoreCommands.All) _commands.TryAdd(command.Name, command);
        _commands.TryAdd("help", new DelegateCommand("help", "help [commande]", Help));
        _commands.TryAdd("man", new DelegateCommand("man", "man <commande>", Manual));
        _commands.TryAdd("which", new DelegateCommand("which", "which <commande>", Which));
        _commands.TryAdd("history", new DelegateCommand("history", "history [N]", History));
        _commands.TryAdd("env", new DelegateCommand("env", "env", _ => ShellResult.Ok(string.Join("\n", Variables().Select(v => $"{v.Key}={v.Value}")))));
    }

    public IReadOnlyCollection<string> CommandNames => _commands.Keys;
    public IReadOnlyList<string> HistoryLines => _history;
    public IShellFileSystem? FileSystem => _fileSystem;

    public bool Supports(string name) => _commands.ContainsKey(name);

    private IReadOnlyDictionary<string, string> Variables()
    {
        var user = _fileSystem?.User ?? "operator";
        var home = (_fileSystem as IWritableShellFileSystem)?.Home ?? "/home/" + user;
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = home, ["USER"] = user, ["PWD"] = _fileSystem?.WorkingDirectory ?? home,
            ["HOSTNAME"] = _fileSystem?.Read("/etc/hostname") is { IsSuccess: true } h && h.Output.Trim().Length > 0 ? h.Output.Trim() : "soc-collecteur", ["SHELL"] = "/bin/ghsh", ["LANG"] = "fr_FR.UTF-8"
        };
    }

    public ShellResult Execute(string? input)
    {
        // History expansion first, like bash: !! repeats the last line, !N line N, !texte the last line starting with it.
        var echo = "";
        if (input is not null && input.TrimStart().StartsWith('!') && input.Trim().Length > 1)
        {
            var expanded = Expand(input.Trim());
            if (expanded is null) return ShellResult.Fail(ShellStatus.NotFound, $"{input.Trim()} : événement introuvable dans l'historique.");
            input = expanded;
            echo = expanded + "\n";
        }
        if (!string.IsNullOrWhiteSpace(input) && input.Length <= ShellParser.MaxInputLength)
        {
            _history.Add(input.Trim());
            if (_history.Count > MaxHistory) _history.RemoveAt(0);
        }
        if (!ScriptParser.TryParse(input, Variables(), out var script, out var error))
            return ShellResult.Fail(ShellStatus.InvalidInput, error);
        var result = Run(script);
        return echo.Length == 0 ? result : result with { Output = echo + result.Output };
    }

    private string? Expand(string input)
    {
        var token = input[1..];
        if (token == "!") return _history.LastOrDefault();
        if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            return n >= 1 && n <= _history.Count ? _history[n - 1] : null;
        return _history.LastOrDefault(h => h.StartsWith(token, StringComparison.Ordinal));
    }

    /// <summary>Runs one pipeline (kept for callers that parse with <see cref="ShellParser"/>).</summary>
    public ShellResult Execute(CommandLine line) => Pipeline(line, null);

    private ShellResult Run(ShellScript script)
    {
        var outputs = new List<string>();
        ShellResult? last = null;
        foreach (var step in script.Steps)
        {
            if (last is not null && (step.Connector == "&&" && !last.IsSuccess || step.Connector == "||" && last.IsSuccess)) continue;
            last = Step(step);
            if (step.Quiet && !last.IsSuccess) last = last with { Output = "" };
            if (last.Output.Length > 0) outputs.Add(last.Output);
        }
        var output = string.Join("\n", outputs);
        if (output.Length > MaxOutputLength)
            return ShellResult.Fail(ShellStatus.InvalidArguments, "Sortie trop longue pour le terminal. Filtre-la avec grep ou head.");
        return (last ?? ShellResult.Ok("")) with { Output = output };
    }

    private ShellResult Step(ScriptStep step)
    {
        string? input = null;
        if (step.InputFile is not null)
        {
            if (_fileSystem is null) return ShellResult.Fail(ShellStatus.NotFound, "Pas de fichiers ici.");
            var read = _fileSystem.Read(step.InputFile);
            if (!read.IsSuccess) return read;
            input = read.Output;
        }
        var result = Pipeline(step.Pipeline, input);
        if (!result.IsSuccess || step.OutputFile is null) return result;
        if (step.OutputFile == "/dev/null") return ShellResult.Ok("");
        if (_fileSystem is not IWritableShellFileSystem writable)
            return ShellResult.Fail(ShellStatus.PermissionDenied, "Pas de dossier où écrire ici.");
        var written = writable.Write(step.OutputFile, result.Output.Length == 0 ? "" : result.Output + "\n", step.Append);
        return written.IsSuccess ? ShellResult.Ok("") : written;
    }

    private ShellResult Pipeline(CommandLine line, string? piped)
    {
        for (var i = 0; i < line.Stages.Count; i++)
        {
            var stage = line.Stages[i];
            var name = stage[0].TrimStart(ScriptParser.GlobMark);
            if (!_commands.TryGetValue(name, out var command))
                return ShellResult.Fail(ShellStatus.UnsupportedCommand, Unknown(name));
            var arguments = new List<string>();
            foreach (var word in stage.Skip(1)) arguments.AddRange(Glob(word));
            var result = command.Execute(new ShellInvocation(arguments, piped, _fileSystem));
            if (!result.IsSuccess) return result;
            if (result.Output.Length > MaxOutputLength)
                return ShellResult.Fail(ShellStatus.InvalidArguments, "Sortie trop longue pour le terminal. Filtre-la avec grep ou head.");
            piped = result.Output;
        }
        return ShellResult.Ok(piped ?? "");
    }

    private static readonly Dictionary<string, string> Missing = new(StringComparer.Ordinal)
    {
        ["vi"] = "pas d'éditeur ici : écris avec echo … > fichier, lis avec cat ou less.",
        ["vim"] = "pas d'éditeur ici : écris avec echo … > fichier, lis avec cat ou less.",
        ["nano"] = "pas d'éditeur ici : écris avec echo … > fichier, lis avec cat ou less.",
        ["sudo"] = "ton compte d'analyste n'a pas de droits d'administration, et l'enquête n'en a pas besoin.",
        ["su"] = "ton compte d'analyste n'a pas de droits d'administration, et l'enquête n'en a pas besoin.",
        ["ssh"] = "la simulation n'ouvre aucune connexion : tout est déjà dans les journaux.",
        ["curl"] = "la simulation n'ouvre aucune connexion : tout est déjà dans les journaux.",
        ["wget"] = "la simulation n'ouvre aucune connexion : tout est déjà dans les journaux.",
        ["ping"] = "la simulation n'ouvre aucune connexion : tout est déjà dans les journaux.",
        ["python3"] = "pas d'interpréteur ici : awk, sed, sort et uniq font l'essentiel du tri.",
        ["python"] = "pas d'interpréteur ici : awk, sed, sort et uniq font l'essentiel du tri.",
    };

    private string Unknown(string name)
    {
        if (Missing.TryGetValue(name, out var why)) return $"{name} : {why}";
        var close = _commands.Keys.Where(k => Distance(k, name) <= 2).OrderBy(k => Distance(k, name)).FirstOrDefault();
        return close is null
            ? $"{name} : commande introuvable dans la simulation. Tape help pour la liste."
            : $"{name} : commande introuvable. Voulais-tu dire « {close} » ?";
    }

    private static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }

    /// <summary>Expands an unquoted * or ? against the virtual files, like a shell; no match keeps the word as typed.</summary>
    private IEnumerable<string> Glob(string word)
    {
        if (word.Length == 0 || word[0] != ScriptParser.GlobMark) return new[] { word };
        var pattern = word[1..];
        if (_fileSystem is null) return new[] { pattern };
        var slash = pattern.LastIndexOf('/');
        var directory = slash < 0 ? "." : slash == 0 ? "/" : pattern[..slash];
        var name = pattern[(slash + 1)..];
        if (directory.Contains('*') || directory.Contains('?')) return new[] { pattern };
        var (listed, entries) = _fileSystem.List(directory);
        if (!listed.IsSuccess) return new[] { pattern };
        var regex = new Regex("^" + Regex.Escape(name).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
            RegexOptions.NonBacktracking | RegexOptions.CultureInvariant);
        var prefix = slash < 0 ? "" : pattern[..(slash + 1)];
        var hits = entries.Where(e => regex.IsMatch(e.Name) && (!e.Name.StartsWith('.') || name.StartsWith('.')))
            .Select(e => prefix + e.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        return hits.Length == 0 ? new[] { pattern } : hits;
    }

    private ShellResult Help(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count > 0)
            return _commands.TryGetValue(invocation.Arguments[0], out var command)
                ? ShellResult.Ok(command.Usage)
                : ShellResult.Fail(ShellStatus.NotFound, "Pas d'aide pour cette commande.");
        var usages = _commands.Values.Where(c => c.Name is not ("help" or "true" or "false")).Select(c => c.Usage).OrderBy(u => u, StringComparer.Ordinal);
        return ShellResult.Ok(string.Join("\n", usages) +
            "\n\nEnchaîne avec |, ; , && ou ||. Écris dans tes fichiers avec > et >>, lis un fichier avec <." +
            "\nRaccourcis : Tab complète, ↑ ↓ historique, !! relance, Ctrl+L efface, Ctrl+C abandonne, Ctrl+A/E début/fin, Ctrl+U efface la ligne." +
            "\nExemple : grep Failed /var/log/auth.log | awk '{print $11}' | sort | uniq -c | sort -rn | head");
    }

    private static readonly Dictionary<string, string> Pages = new(StringComparer.Ordinal)
    {
        ["grep"] = "Cherche les lignes qui contiennent un motif.\n  -i ignore la casse · -v inverse · -c compte · -n numérote · -o ne garde que la partie trouvée\n  -w mot entier · -E expression étendue · -F texte exact · -A/-B/-C N lignes de contexte · -m N s'arrête après N\n  -r cherche dans tout un dossier · -l liste les fichiers · -h sans nom de fichier",
        ["awk"] = "Découpe chaque ligne en champs ($1, $2… $NF) et les affiche.\n  awk '{print $1, $3}' fichier · awk -F: '{print $1}' /etc/passwd\n  Filtre : awk '/Failed/ {print $11}' · awk '$9 == 404' · awk '$5 > 1000 {print $1}'\n  NR = numéro de ligne, NF = nombre de champs, END {print NR} compte les lignes.",
        ["sed"] = "Transforme le texte ligne par ligne.\n  sed 's/ancien/nouveau/g' · sed -n '/motif/p' (n'affiche que les lignes trouvées) · sed '/motif/d' (les supprime) · sed '5d'",
        ["sort"] = "Trie les lignes. -n numérique · -r inverse · -u sans doublon · -f sans casse · -k N sur le champ N · -t SEP séparateur",
        ["uniq"] = "Fusionne les lignes identiques qui se suivent (trie d'abord !). -c compte · -d seulement les doublons · -u seulement les uniques",
        ["cut"] = "Garde certains champs : cut -d ' ' -f 1,3 · cut -d: -f1 /etc/passwd",
        ["tr"] = "Remplace ou supprime des caractères : tr a-z A-Z · tr -d '\"' · tr -s ' '",
        ["find"] = "Cherche des fichiers : find /var/log -name '*.log' · find . -type d",
        ["sha256sum"] = "Calcule l'empreinte d'un fichier : la preuve qu'il n'a pas changé depuis ta collecte.",
        ["base64"] = "Encode ou décode (-d) du base64, fréquent dans les commandes suspectes à analyser.",
    };

    private ShellResult Manual(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count != 1) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage: man <commande>");
        var name = invocation.Arguments[0];
        if (!_commands.TryGetValue(name, out var command)) return ShellResult.Fail(ShellStatus.NotFound, $"Aucune page de manuel pour {name}.");
        return ShellResult.Ok($"{name.ToUpperInvariant()}(1)\n\nUTILISATION\n  {command.Usage}" +
            (Pages.TryGetValue(name, out var page) ? "\n\nDESCRIPTION\n  " + page.Replace("\n", "\n  ") : ""));
    }

    private ShellResult Which(ShellInvocation invocation) =>
        invocation.Arguments.Count == 1 && _commands.ContainsKey(invocation.Arguments[0])
            ? ShellResult.Ok("/usr/bin/" + invocation.Arguments[0])
            : ShellResult.Fail(ShellStatus.NotFound, invocation.Arguments.Count == 1 ? $"{invocation.Arguments[0]} introuvable" : "usage: which <commande>");

    private ShellResult History(ShellInvocation invocation)
    {
        var count = invocation.Arguments.Count == 1 && int.TryParse(invocation.Arguments[0], out var n) ? n : _history.Count;
        return ShellResult.Ok(string.Join("\n", _history.Select((h, i) => $"{i + 1,5}  {h}").TakeLast(Math.Max(0, count))));
    }
}
