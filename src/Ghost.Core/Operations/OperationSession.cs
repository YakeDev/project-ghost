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

    public OperationSession(ulong seed, OperationMode mode = OperationMode.Guided)
    {
        Seed = seed;
        Mode = mode;
        Scenario = NightShiftOperation.Generate(seed);
        _progress = Scenario.Objectives.ToDictionary(o => o.Id, _ => (0, 0, false), StringComparer.Ordinal);

        var operatorIdentity = new VirtualIdentity("operator", "analysts");
        var nodes = new List<VirtualNode>();
        void Directory(string path, int mode = 493) => nodes.Add(new(path, true, "system", "system", mode));
        Directory("/");
        Directory("/home");
        nodes.Add(new("/home/operator", true, "operator", "analysts", 488));
        Directory("/var");
        Directory("/var/log");
        Directory("/etc");
        foreach (var file in Scenario.Files)
            nodes.Add(new(file.Path, false, file.Owner, file.Group, file.Mode, file.Content));
        _fileSystem = new WorldShellFileSystem(new VirtualFileSystem(nodes), operatorIdentity, "/home/operator");

        var verbs = new IShellCommand[]
        {
            new DelegateCommand("objectives", "objectives", _ => ShellResult.Ok(ObjectivesText())),
            new DelegateCommand("submit", "submit <objective> <answer>", Submit),
            new DelegateCommand("hint", "hint <objective>", Hint),
            new DelegateCommand("report", "report", _ => ShellResult.Ok(ReportText()))
        };
        _shell = new CommandShell(_fileSystem, FileCommands.All.Concat(TextCommands.All).Concat(verbs));
    }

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
        foreach (var entry in checkpoint.Journal)
        {
            var result = entry.Kind switch
            {
                "submit" when entry.Answer is not null => restored.Execute(new[] { entry.ObjectiveId, entry.Answer }, restored.Submit),
                "hint" => restored.Execute(new[] { entry.ObjectiveId }, restored.Hint),
                _ => ShellResult.Fail(ShellStatus.InvalidInput, "")
            };
            if (result.Status == ShellStatus.InvalidInput || result.Status == ShellStatus.NotFound) return false;
        }
        session = restored;
        return true;
    }

    private ShellResult Execute(string[] arguments, Func<ShellInvocation, ShellResult> verb) =>
        verb(new ShellInvocation(arguments, null, _fileSystem));

    private ShellResult Submit(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count < 2) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage: submit <objective> <answer>");
        var objective = Scenario.Objectives.FirstOrDefault(o => o.Id == invocation.Arguments[0]);
        if (objective is null) return ShellResult.Fail(ShellStatus.NotFound, "Unknown objective. Type objectives.");
        var progress = _progress[objective.Id];
        if (progress.Solved) return ShellResult.Ok($"Objective {objective.Id} is already proven.");
        if (_journal.Count >= MaxJournal) return ShellResult.Fail(ShellStatus.InvalidArguments, "Operation journal is full.");

        var answer = string.Join(' ', invocation.Arguments.Skip(1)).Trim();
        var correct = string.Equals(answer, objective.Expected,
            objective.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        _journal.Add(new("submit", objective.Id, answer));
        _progress[objective.Id] = correct ? progress with { Solved = true } : progress with { Wrong = progress.Wrong + 1 };
        if (!correct)
            return ShellResult.Ok($"Objective {objective.Id}: not supported by the evidence. Check again." +
                                  (Mode == OperationMode.Guided ? " Type hint " + objective.Id + " if you are stuck." : ""));
        return ShellResult.Ok($"Objective {objective.Id}: confirmed." + (Completed ? " All findings proven. Type report." : ""));
    }

    private ShellResult Hint(ShellInvocation invocation)
    {
        if (Mode == OperationMode.Expert) return ShellResult.Fail(ShellStatus.PermissionDenied, "No hints in Expert mode.");
        if (invocation.Arguments.Count != 1) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage: hint <objective>");
        var objective = Scenario.Objectives.FirstOrDefault(o => o.Id == invocation.Arguments[0]);
        if (objective is null) return ShellResult.Fail(ShellStatus.NotFound, "Unknown objective. Type objectives.");
        var progress = _progress[objective.Id];
        if (progress.Solved) return ShellResult.Ok("Already proven.");
        if (progress.Hints >= objective.Hints.Count) return ShellResult.Ok(objective.Hints[^1]);
        if (_journal.Count >= MaxJournal) return ShellResult.Fail(ShellStatus.InvalidArguments, "Operation journal is full.");
        _journal.Add(new("hint", objective.Id, null));
        _progress[objective.Id] = progress with { Hints = progress.Hints + 1 };
        return ShellResult.Ok($"Hint {progress.Hints + 1}/{objective.Hints.Count}: {objective.Hints[progress.Hints]}");
    }

    private string ObjectivesText() => string.Join("\n", Objectives().Select(o =>
        $"[{(o.Solved ? "x" : " ")}] {o.Id}. {o.Prompt}"));

    private string ReportText()
    {
        var r = Report();
        return $"{Scenario.Id} {Scenario.Title} | {r.Solved}/{r.Total} proven | wrong answers {r.WrongAttempts} | " +
               $"hints {r.HintsUsed} | score {r.Score}" + (r.Completed ? " | COMPLETE" : "") +
               "\nTechniques: " + string.Join(", ", Scenario.Techniques);
    }
}
