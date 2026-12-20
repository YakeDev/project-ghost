using Ghost.Core.Mentor;
using Ghost.Core.Shell;
using Ghost.Core.World;

namespace Ghost.Core.Operations;

/// <summary>
/// A playable operation: a generated virtual system explored through the simulated shell,
/// and objectives proven by submitting answers that the engine checks against the generated evidence.
/// Adds the verbs objectives, submit, hint and report to the shell. Deterministic and replayable.
/// </summary>
public sealed class OperationSession
{
    public const int MaxJournal = 512;
    private const int SolveScore = 250;
    private const int WrongPenalty = 25;
    private const int HintPenalty = 50;

    private readonly CommandShell _shell;
    private readonly WorldShellFileSystem _fileSystem;
    private readonly Dictionary<string, (int Wrong, int Hints, bool Solved)> _progress;
    private readonly List<OperationJournalEntry> _journal = new();
    private readonly Queue<MentorExchange> _recent = new();
    private const int MentorHistory = 8;
    private const int MentorOutputLimit = 1500;

    public OperationScenario Scenario { get; }
    public ulong Seed { get; }
    public OperationMode Mode { get; }

    /// <summary>OP-01 Night Shift, kept for the console prototype and existing saves.</summary>
    public OperationSession(ulong seed, OperationMode mode = OperationMode.Guided)
        : this(NightShiftOperation.Generate(seed), seed, mode) { }

    /// <summary>Any generated scenario. <paramref name="extraVerbs"/> adds mission actions (block, disable...).</summary>
    public OperationSession(OperationScenario scenario, ulong seed, OperationMode mode, IEnumerable<IShellCommand>? extraVerbs = null)
    {
        Seed = seed;
        Mode = mode;
        Scenario = scenario;
        _progress = Scenario.Objectives.ToDictionary(o => o.Id, _ => (0, 0, false), StringComparer.Ordinal);

        var operatorIdentity = new VirtualIdentity("operator", "analysts");
        var nodes = new List<VirtualNode>();
        var directories = new SortedSet<string>(StringComparer.Ordinal) { "/", "/home", "/var", "/var/log", "/etc" };
        foreach (var file in Scenario.Files)
            for (var parent = Parent(file.Path); parent != "/"; parent = Parent(parent)) directories.Add(parent);
        foreach (var directory in directories)
            nodes.Add(directory == "/home/operator"
                ? new(directory, true, "operator", "analysts", 488)
                : new(directory, true, "system", "system", 493));
        if (!directories.Contains("/home/operator")) nodes.Add(new("/home/operator", true, "operator", "analysts", 488));
        foreach (var file in Scenario.Files)
            nodes.Add(new(file.Path, false, file.Owner, file.Group, file.Mode, file.Content));
        _fileSystem = new WorldShellFileSystem(new VirtualFileSystem(nodes), operatorIdentity, "/home/operator");

        var verbs = new IShellCommand[]
        {
            new DelegateCommand("objectives", "objectives  (questions à prouver)", _ => ShellResult.Ok(ObjectivesText())),
            new DelegateCommand("submit", "submit <n°> <réponse>  (enregistrer une preuve)", Submit),
            new DelegateCommand("hint", "hint <n°>  (indice suivant)", Hint),
            new DelegateCommand("report", "report  (bilan de l'opération)", _ => ShellResult.Ok(ReportText()))
        };
        _shell = new CommandShell(_fileSystem, FileCommands.All.Concat(TextCommands.All).Concat(verbs).Concat(extraVerbs ?? Array.Empty<IShellCommand>()));
    }

    private static string Parent(string path)
    {
        var index = path.LastIndexOf('/');
        return index <= 0 ? "/" : path[..index];
    }

    /// <summary>Names the shell knows, for completion.</summary>
    public IReadOnlyCollection<string> CommandNames => _shell.CommandNames;

    /// <summary>Virtual paths visible to the operator, for completion.</summary>
    public IReadOnlyList<ShellEntry> VisiblePaths()
    {
        var (result, entries) = _fileSystem.Walk("/");
        return result.IsSuccess ? entries : Array.Empty<ShellEntry>();
    }

    /// <summary>Submits an answer without typing the verb (used by the workstation's answer field).</summary>
    public ShellResult Submit(string objectiveId, string answer) =>
        Execute(new[] { objectiveId }.Concat(answer.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray(), Submit);

    /// <summary>Asks for the next hint tier without typing the verb.</summary>
    public ShellResult Hint(string objectiveId) => Execute(new[] { objectiveId }, Hint);

    public bool IsSolved(string objectiveId) => _progress.TryGetValue(objectiveId, out var p) && p.Solved;

    public string WorkingDirectory => _fileSystem.WorkingDirectory;

    public ShellResult Execute(string? input)
    {
        var result = _shell.Execute(input);
        if (input is not null && input.Length <= ShellParser.MaxInputLength)
        {
            var output = result.Output.Length > MentorOutputLimit ? result.Output[..MentorOutputLimit] + "\n[...]" : result.Output;
            _recent.Enqueue(new(input, output));
            while (_recent.Count > MentorHistory) _recent.Dequeue();
        }
        return result;
    }

    /// <summary>What a mentor may see: the briefing, objective status and recent commands. Never the expected answers.</summary>
    public MentorContext MentorContext(string question) =>
        new($"{Scenario.Id} {Scenario.Title}", Scenario.Briefing, Mode, Objectives(), _recent.ToArray(), question);

    public IReadOnlyList<ObjectiveView> Objectives() => Scenario.Objectives
        .Select(o => new ObjectiveView(o.Id, o.Prompt, _progress[o.Id].Solved, _progress[o.Id].Wrong, _progress[o.Id].Hints))
        .ToArray();

    public bool Completed => _progress.Values.All(p => p.Solved);

    public OperationReport Report()
    {
        var solved = _progress.Values.Count(p => p.Solved);
        var wrong = _progress.Values.Sum(p => p.Wrong);
        var hints = _progress.Values.Sum(p => p.Hints);
        var score = Math.Max(0, solved * SolveScore - wrong * WrongPenalty - hints * HintPenalty);
        if (Mode == OperationMode.Expert && Completed) score += 200;
        return new(Scenario.Id, Seed, Mode, solved, Scenario.Objectives.Count, wrong, hints, score, Completed);
    }

    public OperationCheckpoint Checkpoint() => new(Scenario.Id, Seed, Mode, _journal.ToArray());

    public static bool TryRestore(OperationCheckpoint? checkpoint, out OperationSession? session)
    {
        session = null;
        if (checkpoint is null || checkpoint.OperationId != NightShiftOperation.Id ||
            !Enum.IsDefined(checkpoint.Mode) || checkpoint.Journal is null || checkpoint.Journal.Count > MaxJournal)
            return false;
        var restored = new OperationSession(checkpoint.Seed, checkpoint.Mode);
        if (!restored.Replay(checkpoint.Journal)) return false;
        session = restored;
        return true;
    }

    /// <summary>Re-applies a saved journal. False when any entry does not fit this scenario.</summary>
    public bool Replay(IEnumerable<OperationJournalEntry> journal)
    {
        var restored = this;
        foreach (var entry in journal)
        {
            var result = entry.Kind switch
            {
                "submit" when entry.Answer is not null => restored.Execute(new[] { entry.ObjectiveId, entry.Answer }, restored.Submit),
                "hint" => restored.Execute(new[] { entry.ObjectiveId }, restored.Hint),
                _ => ShellResult.Fail(ShellStatus.InvalidInput, "")
            };
            if (result.Status == ShellStatus.InvalidInput || result.Status == ShellStatus.NotFound) return false;
        }
        return true;
    }

    private ShellResult Execute(string[] arguments, Func<ShellInvocation, ShellResult> verb) =>
        verb(new ShellInvocation(arguments, null, _fileSystem));

    private ShellResult Submit(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count < 2) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage : submit <n°> <réponse>");
        var objective = Scenario.Objectives.FirstOrDefault(o => o.Id == invocation.Arguments[0]);
        if (objective is null) return ShellResult.Fail(ShellStatus.NotFound, "Objectif inconnu. Tape objectives.");
        var progress = _progress[objective.Id];
        if (progress.Solved) return ShellResult.Ok($"L'objectif {objective.Id} est déjà prouvé.");
        if (_journal.Count >= MaxJournal) return ShellResult.Fail(ShellStatus.InvalidArguments, "Le journal de l'opération est plein.");

        var answer = string.Join(' ', invocation.Arguments.Skip(1)).Trim();
        var correct = string.Equals(answer, objective.Expected,
            objective.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        _journal.Add(new("submit", objective.Id, answer));
        _progress[objective.Id] = correct ? progress with { Solved = true } : progress with { Wrong = progress.Wrong + 1 };
        if (!correct)
            return ShellResult.Ok($"Objectif {objective.Id} : les preuves ne confirment pas cette réponse. Vérifie à nouveau." +
                                  (Mode == OperationMode.Guided ? " Tape hint " + objective.Id + " si tu bloques." : ""));
        return ShellResult.Ok($"Objectif {objective.Id} : confirmé." + (Completed ? " Toutes les preuves sont établies. Tape report." : ""));
    }

    private ShellResult Hint(ShellInvocation invocation)
    {
        if (Mode == OperationMode.Expert) return ShellResult.Fail(ShellStatus.PermissionDenied, "Pas d'indice en mode Expert.");
        if (invocation.Arguments.Count != 1) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage : hint <n°>");
        var objective = Scenario.Objectives.FirstOrDefault(o => o.Id == invocation.Arguments[0]);
        if (objective is null) return ShellResult.Fail(ShellStatus.NotFound, "Objectif inconnu. Tape objectives.");
        var progress = _progress[objective.Id];
        if (progress.Solved) return ShellResult.Ok("Déjà prouvé.");
        if (progress.Hints >= objective.Hints.Count) return ShellResult.Ok(objective.Hints[^1]);
        if (_journal.Count >= MaxJournal) return ShellResult.Fail(ShellStatus.InvalidArguments, "Le journal de l'opération est plein.");
        _journal.Add(new("hint", objective.Id, null));
        _progress[objective.Id] = progress with { Hints = progress.Hints + 1 };
        return ShellResult.Ok($"Indice {progress.Hints + 1}/{objective.Hints.Count} : {objective.Hints[progress.Hints]}");
    }

    private string ObjectivesText() => string.Join("\n", Objectives().Select(o =>
        $"[{(o.Solved ? "x" : " ")}] {o.Id}. {o.Prompt}"));

    private string ReportText()
    {
        var r = Report();
        return $"{Scenario.Id} {Scenario.Title} | {r.Solved}/{r.Total} prouvés | erreurs {r.WrongAttempts} | " +
               $"indices {r.HintsUsed} | score {r.Score}" + (r.Completed ? " | TERMINÉ" : "") +
               "\nTechniques : " + string.Join(", ", Scenario.Techniques);
    }
}
