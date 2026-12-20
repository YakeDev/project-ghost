using System.Globalization;
using Ghost.Core.Mentor;
using Ghost.Core.Operations;
using Ghost.Core.Shell;

namespace Ghost.Core.Station;

public sealed record EvidenceCard(string ObjectiveId, string Question, string Answer, string Proof);

public sealed record ActionRecord(string ActionId, string Target, bool Correct);

public sealed record ChoiceFeedback(ReportChoice Choice, bool Selected)
{
    /// <summary>True when the operator's decision on this choice was right (selected a correct one, or left a trap out).</summary>
    public bool Right => Selected == Choice.Correct;
}

public sealed record ScoreLine(string Label, int Points, int Max);

public sealed record MissionOutcome(
    string MissionId,
    ulong Seed,
    GuidanceLevel Guidance,
    IReadOnlyList<ScoreLine> Score,
    int Total,
    int Max,
    string Grade,
    int HintsUsed,
    int WrongAttempts,
    int ElapsedSeconds,
    IReadOnlyList<ChoiceFeedback> Recommendations,
    IReadOnlyList<ChoiceFeedback> Techniques,
    IReadOnlyList<string> Damage,
    IReadOnlyList<string> Prevented,
    bool AnomalyPinned,
    string? Decision = null);

/// <summary>Replayable save of a mission in progress: the seed regenerates the world, journals replay decisions.</summary>
public sealed record MissionCheckpoint(
    string MissionId,
    ulong Seed,
    GuidanceLevel Guidance,
    MissionStage Stage,
    IReadOnlyList<OperationJournalEntry> Journal,
    int TutorialIndex,
    IReadOnlyList<ActionRecord> Actions,
    IReadOnlyList<string> Recommendations,
    IReadOnlyList<string> Techniques,
    int ElapsedSeconds,
    bool AnomalyPinned = false,
    int Noise = 0,
    bool Burned = false,
    string? Decision = null);

/// <summary>
/// The engine of one mission, from the alert to the debrief. Wraps an <see cref="OperationSession"/> (shell,
/// objectives, hints) and adds the stages, the Recrue tutorial, world actions, the incident clock, the report and
/// the outcome. Deterministic: same seed and same decisions give the same result.
/// </summary>
public sealed class MissionRun
{
    public const int ActionPoints = 100, WrongActionPenalty = 50, RecommendationPoints = 40, TechniquePoints = 30;
    public const int SpeedBonus = 150, AnomalyBonus = 100, MaxActions = 64;

    private readonly List<ActionRecord> _actions = new();
    private readonly HashSet<string> _applied = new(StringComparer.Ordinal);
    private List<string> _recommendations = new(), _techniques = new();
    private double _elapsed;
    private int _tutorial;

    public MissionBlueprint Blueprint { get; }
    public OperationSession Operation { get; }
    public ulong Seed { get; }
    public GuidanceLevel Guidance { get; }
    public MissionStage Stage { get; private set; } = MissionStage.Alerte;
    public bool AnomalyPinned { get; private set; }
    /// <summary>Attack side: how much the opposing SOC has noticed (0 to 100).</summary>
    public int Noise { get; private set; }
    /// <summary>Attack side: the opposing SOC closed the access; the mission ends in the debrief as failed.</summary>
    public bool Burned { get; private set; }
    /// <summary>Attack side: a command outside the written scope was attempted.</summary>
    public bool OutOfScope { get; private set; }

    /// <summary>Raised when the stage changes (the workstation re-renders its panels).</summary>
    public event Action<MissionStage>? StageChanged;

    public MissionRun(IMissionDefinition definition, ulong seed, GuidanceLevel guidance)
        : this(definition.Build(seed), seed, guidance) { }

    public MissionRun(MissionBlueprint blueprint, ulong seed, GuidanceLevel guidance)
    {
        Blueprint = blueprint;
        Seed = seed;
        Guidance = guidance;
        var verbs = blueprint.Actions.Where(a => a.RevealedBy is null).GroupBy(a => a.Verb).Select(g => (IShellCommand)new DelegateCommand(g.Key,
            $"{g.Key} <cible>  ({g.First().Label.ToLowerInvariant()})",
            i => i.Arguments.Count == 1 ? ApplyVerb(g.Key, i.Arguments[0]) : ShellResult.Fail(ShellStatus.InvalidArguments, $"usage : {g.Key} <cible>")));
        Operation = new OperationSession(blueprint.Scenario, seed, guidance.ToMode(), verbs);
    }

    public MissionSide Side => Blueprint.Side;
    public int ElapsedSeconds => (int)_elapsed;
    public IReadOnlyList<ActionRecord> ActionJournal => _actions;
    public bool IsApplied(string actionId) => _applied.Contains(actionId);
    public bool InvestigationDone => Operation.Completed;
    public bool ActionsDone => Blueprint.Actions.All(a => _applied.Contains(a.Id));
    public bool Finished => Stage == MissionStage.Debrief;

    // ---------- stages ----------

    public void OpenAlert()
    {
        if (Stage == MissionStage.Alerte) SetStage(MissionStage.Contrat);
    }

    public void AcceptContract()
    {
        if (Stage == MissionStage.Contrat) SetStage(MissionStage.Enquete);
    }

    private void SetStage(MissionStage stage)
    {
        if (Stage == stage) return;
        Stage = stage;
        StageChanged?.Invoke(stage);
    }

    private void Progress()
    {
        if (Stage == MissionStage.Enquete && InvestigationDone) SetStage(ActionsDone ? MissionStage.Rapport : MissionStage.Action);
        if (Stage == MissionStage.Action && ActionsDone) SetStage(MissionStage.Rapport);
    }

    /// <summary>Messages from Echo, Mira and Sam unlocked so far, oldest first.</summary>
    public IEnumerable<StoryMessage> Messages() => Blueprint.Story.Where(m => m.Stage <= Stage);

    // ---------- shell ----------

    public bool ShellOpen => Stage is MissionStage.Enquete or MissionStage.Action;

    public ShellResult Execute(string? input)
    {
        if (!ShellOpen) return ShellResult.Fail(ShellStatus.PermissionDenied, "Le terminal s'ouvre quand tu acceptes le contrat.");
        if (input is not null && Side == MissionSide.Attaque && Blueprint.OutOfScope.Any(t => input.Contains(t, StringComparison.Ordinal)))
        {
            OutOfScope = true;
            SetStage(MissionStage.Debrief);
            return ShellResult.Fail(ShellStatus.PermissionDenied,
                "HORS PÉRIMÈTRE. Cette cible n'est pas dans le contrat d'audit. La mission s'arrête : un auditeur ne sort jamais de son mandat.");
        }
        var result = Operation.Execute(input);
        if (input is not null && result.IsSuccess)
        {
            if (TutorialActive)
            {
                // A Recrue who is ahead of the guide (typed a later step) jumps past it.
                for (var i = Blueprint.Tutorial.Count - 1; i >= _tutorial; i--)
                    if (Blueprint.Tutorial[i].Matches(input)) { _tutorial = i + 1; break; }
            }
            AddNoise(input);
        }
        Progress();
        return result;
    }

    /// <summary>Records an answer from the workstation's answer field.</summary>
    public ShellResult Answer(string objectiveId, string answer)
    {
        if (!ShellOpen) return ShellResult.Fail(ShellStatus.PermissionDenied, "Accepte d'abord le contrat.");
        var result = Operation.Submit(objectiveId, answer);
        Progress();
        return result;
    }

    public ShellResult Hint(string objectiveId) => Operation.Hint(objectiveId);

    public MentorContext MentorContext(string question) => Operation.MentorContext(question);

    // ---------- tutorial (Recrue) ----------

    public bool TutorialActive => Guidance == GuidanceLevel.Recrue && ShellOpen && _tutorial < Blueprint.Tutorial.Count;
    public TutorialStep? CurrentTutorial => _tutorial < Blueprint.Tutorial.Count ? Blueprint.Tutorial[_tutorial] : null;
    public int TutorialIndex => _tutorial;

    /// <summary>Lets a Recrue skip the current step (it is never required to finish the mission).</summary>
    public void SkipTutorialStep()
    {
        if (TutorialActive) _tutorial++;
    }

    // ---------- evidence ----------

    public IReadOnlyList<EvidenceCard> Evidence() => Blueprint.Scenario.Objectives
        .Where(o => Operation.IsSolved(o.Id))
        .Select(o => new EvidenceCard(o.Id, o.Prompt, o.Expected,
            Blueprint.Scenario.Proofs.TryGetValue(o.Id, out var proof) ? proof : ""))
        .ToArray();

    public bool PinAnomaly(string text)
    {
        if (Blueprint.Anomaly is null || AnomalyPinned || !ShellOpen || text is null || text.Length > 160) return false;
        if (!text.Contains(Blueprint.Anomaly, StringComparison.OrdinalIgnoreCase)) return false;
        AnomalyPinned = true;
        return true;
    }

    // ---------- actions ----------

    /// <summary>Actions the operator can see: the initial ones, and reactions once triggered.</summary>
    public IEnumerable<MissionAction> VisibleActions() =>
        Blueprint.Actions.Where(a => a.RevealedBy is null || _applied.Contains(a.RevealedBy));

    private ShellResult ApplyVerb(string verb, string target)
    {
        var candidates = VisibleActions().Where(a => a.Verb == verb).ToArray();
        var action = candidates.FirstOrDefault(a => !_applied.Contains(a.Id)) ?? candidates.First();
        return Apply(action.Id, target);
    }

    public ShellResult Apply(string actionId, string target)
    {
        var action = VisibleActions().FirstOrDefault(a => a.Id == actionId);
        if (action is null) return ShellResult.Fail(ShellStatus.NotFound, "Action inconnue.");
        if (!ShellOpen) return ShellResult.Fail(ShellStatus.PermissionDenied, "Les actions sont disponibles pendant l'opération.");
        if (_applied.Contains(action.Id)) return ShellResult.Ok($"{action.Label} : déjà fait.");
        if (_actions.Count >= MaxActions) return ShellResult.Fail(ShellStatus.InvalidArguments, "Trop d'actions pour cette mission.");
        target = target.Trim();
        if (target.Length == 0 || target.Length > 64) return ShellResult.Fail(ShellStatus.InvalidArguments, $"usage : {action.Verb} <cible>");
        var correct = string.Equals(target, action.Expected, action.CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
        _actions.Add(new(action.Id, target, correct));
        if (!correct)
        {
            var why = action.KnownWrong.TryGetValue(target, out var reason) ? reason
                : "Rien dans les preuves ne relie cette cible à l'incident. Agir sur la mauvaise cible a un coût : vérifie avant d'agir.";
            return ShellResult.Fail(ShellStatus.InvalidArguments, $"{action.Label} refusé : {why}");
        }
        _applied.Add(action.Id);
        Progress();
        var reaction = Blueprint.Actions.FirstOrDefault(a => a.RevealedBy == action.Id)?.Reaction;
        return ShellResult.Ok(reaction is null ? action.Success : action.Success + "\n" + reaction);
    }

    /// <summary>A line of the live log at <paramref name="tick"/>: the threat while it runs, then the effect of actions.</summary>
    public string LiveLine(int tick)
    {
        var clock = TimeSpan.FromSeconds(Math.Max(0, tick)).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
        var applied = Blueprint.Actions.Where(a => _applied.Contains(a.Id)).ToArray();
        if (applied.Length == 0) return Format(Blueprint.ThreatLine, clock, tick);
        var threats = VisibleActions().Where(a => !_applied.Contains(a.Id) && a.Threat is not null).ToArray();
        if (threats.Length > 0 && tick % 2 == 0) return Format(threats[tick / 2 % threats.Length].Threat!, clock, tick);
        return Format(applied[tick % applied.Length].EffectLine, clock, tick);
    }

    private string Format(string template, string clock, int tick) => template
        .Replace("{clock}", clock, StringComparison.Ordinal)
        .Replace("{port}", (40000 + tick * 7919 % 25000).ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    // ---------- incident clock ----------

    /// <summary>Advances mission time. The clock runs only during the operation and stops once the threat is contained.</summary>
    public void Tick(double seconds, bool paused = false)
    {
        if (paused || seconds <= 0 || !ShellOpen || ActionsDone || Burned) return;
        _elapsed = Math.Min(_elapsed + Math.Min(seconds, 5), 24 * 3600);
    }

    public KillChainPhase? CurrentPhase =>
        Blueprint.KillChain.LastOrDefault(p => p.AtSecond <= _elapsed);

    public KillChainPhase? NextPhase =>
        Blueprint.KillChain.FirstOrDefault(p => p.AtSecond > _elapsed);

    // ---------- attack side ----------

    private void AddNoise(string input)
    {
        if (Side != MissionSide.Attaque || Blueprint.Noise.Count == 0) return;
        var verb = input.Split(' ', '|')[0].Trim();
        foreach (var (key, cost) in Blueprint.Noise)
            if (input.StartsWith(key, StringComparison.Ordinal) || verb == key) Noise = Math.Min(100, Noise + cost);
        if (Noise >= 100 && !Burned)
        {
            Burned = true;
            SetStage(MissionStage.Debrief);
        }
    }

    // ---------- report ----------

    public bool CanReport => Stage == MissionStage.Rapport;

    /// <summary>Ticks or unticks a report choice. Kept in the checkpoint, so an interruption never loses the draft.</summary>
    public void SetReportChoice(string id, bool selected)
    {
        if (!CanReport) return;
        var list = Blueprint.Recommendations.Any(c => c.Id == id) ? _recommendations
            : Blueprint.Techniques.Any(c => c.Id == id) ? _techniques : null;
        if (list is null) return;
        list.Remove(id);
        if (selected) list.Add(id);
    }

    /// <summary>The moral choice of this mission, if any (taken at the report stage, never scored).</summary>
    public Dilemma? Dilemma => Dilemmas.For(Blueprint.Id);
    public string? Decision { get; private set; }

    public bool Decide(string optionId)
    {
        if (!CanReport || Dilemma is null || Dilemma.Options.All(o => o.Id != optionId)) return false;
        Decision = optionId;
        return true;
    }

    public bool IsChosen(string id) => _recommendations.Contains(id) || _techniques.Contains(id);

    public void SubmitReport(IEnumerable<string> recommendations, IEnumerable<string> techniques)
    {
        if (!CanReport) return;
        _recommendations = recommendations.Where(id => Blueprint.Recommendations.Any(c => c.Id == id)).Distinct().ToList();
        _techniques = techniques.Where(id => Blueprint.Techniques.Any(c => c.Id == id)).Distinct().ToList();
        SetStage(MissionStage.Debrief);
    }

    // ---------- outcome ----------

    public MissionOutcome Outcome()
    {
        var report = Operation.Report();
        var lines = new List<ScoreLine>
        {
            new("Enquête", report.Score - (report.Mode == OperationMode.Expert && report.Completed ? 200 : 0), report.Total * 250)
        };
        if (report.Mode == OperationMode.Expert) lines.Add(new("Bonus Expert", report.Completed ? 200 : 0, 200));

        var wrongActions = _actions.Count(a => !a.Correct);
        lines.Add(new(Side == MissionSide.Defense ? "Confinement" : "Exploitation",
            Math.Max(0, _applied.Count * ActionPoints - wrongActions * WrongActionPenalty), Blueprint.Actions.Count * ActionPoints));

        var recs = Blueprint.Recommendations.Select(c => new ChoiceFeedback(c, _recommendations.Contains(c.Id))).ToArray();
        var techs = Blueprint.Techniques.Select(c => new ChoiceFeedback(c, _techniques.Contains(c.Id))).ToArray();
        var reportPoints = recs.Count(f => f.Selected && f.Choice.Correct) * RecommendationPoints
                           - recs.Count(f => f.Selected && !f.Choice.Correct) * RecommendationPoints
                           + techs.Count(f => f.Selected && f.Choice.Correct) * TechniquePoints
                           - techs.Count(f => f.Selected && !f.Choice.Correct) * TechniquePoints;
        lines.Add(new("Rapport", Math.Max(0, reportPoints),
            recs.Count(f => f.Choice.Correct) * RecommendationPoints + techs.Count(f => f.Choice.Correct) * TechniquePoints));

        var damage = new List<string>();
        var prevented = new List<string>();
        if (Blueprint.KillChain.Count > 0)
        {
            foreach (var phase in Blueprint.KillChain)
                (phase.AtSecond <= _elapsed ? damage : prevented).Add(phase.Damage);
            var ahead = Blueprint.KillChain.Where(p => p.AtSecond > 0).ToArray();
            var speed = ahead.Length == 0 ? SpeedBonus : SpeedBonus * ahead.Count(p => p.AtSecond > _elapsed) / ahead.Length;
            lines.Add(new("Rapidité", ActionsDone ? speed : 0, SpeedBonus));
        }
        if (Blueprint.Anomaly is not null) lines.Add(new("Détail anormal relevé", AnomalyPinned ? AnomalyBonus : 0, AnomalyBonus));
        if (Side == MissionSide.Attaque) lines.Add(new("Discrétion", Burned || OutOfScope ? 0 : Math.Max(0, 100 - Noise), 100));

        var total = lines.Sum(l => l.Points);
        var max = lines.Sum(l => l.Max);
        var ratio = max == 0 ? 0 : (double)total / max;
        var grade = OutOfScope || Burned ? "ÉCHEC" : ratio >= 0.9 ? "S" : ratio >= 0.75 ? "A" : ratio >= 0.55 ? "B" : "C";
        return new(Blueprint.Id, Seed, Guidance, lines, total, max, grade, report.HintsUsed,
            report.WrongAttempts + wrongActions, ElapsedSeconds, recs, techs, damage, prevented, AnomalyPinned, Decision);
    }

    // ---------- save ----------

    public MissionCheckpoint Checkpoint() => new(Blueprint.Id, Seed, Guidance, Stage, Operation.Checkpoint().Journal,
        _tutorial, _actions.ToArray(), _recommendations.ToArray(), _techniques.ToArray(), ElapsedSeconds, AnomalyPinned, Noise, Burned, Decision);

    public static bool TryRestore(MissionCheckpoint? checkpoint, out MissionRun? run)
    {
        run = null;
        if (checkpoint is null || !MissionCatalog.TryGet(checkpoint.MissionId, out var definition) ||
            !Enum.IsDefined(checkpoint.Guidance) || !Enum.IsDefined(checkpoint.Stage) ||
            checkpoint.Journal is null || checkpoint.Journal.Count > OperationSession.MaxJournal ||
            checkpoint.Actions is null || checkpoint.Actions.Count > MaxActions ||
            checkpoint.Recommendations is null || checkpoint.Techniques is null ||
            checkpoint.TutorialIndex < 0 || checkpoint.ElapsedSeconds is < 0 or > 24 * 3600 ||
            checkpoint.Noise is < 0 or > 100)
            return false;
        var restored = new MissionRun(definition!, checkpoint.Seed, checkpoint.Guidance);
        if (checkpoint.Stage >= MissionStage.Contrat) restored.OpenAlert();
        if (checkpoint.Stage >= MissionStage.Enquete) restored.AcceptContract();
        if (!restored.Operation.Replay(checkpoint.Journal)) return false;
        foreach (var action in checkpoint.Actions)
        {
            if (action is null) return false;
            var result = restored.Apply(action.ActionId, action.Target ?? "");
            if (result.Status == ShellStatus.NotFound || result.IsSuccess != action.Correct) return false;
        }
        restored._tutorial = Math.Min(checkpoint.TutorialIndex, restored.Blueprint.Tutorial.Count);
        restored._elapsed = checkpoint.ElapsedSeconds;
        restored.AnomalyPinned = checkpoint.AnomalyPinned && restored.Blueprint.Anomaly is not null;
        restored.Noise = checkpoint.Noise;
        restored.Burned = checkpoint.Burned;
        restored.Progress();
        if (checkpoint.Decision is not null && restored.Stage == MissionStage.Rapport && !restored.Decide(checkpoint.Decision)) return false;
        if (checkpoint.Stage == MissionStage.Rapport && restored.Stage == MissionStage.Rapport)
            foreach (var id in checkpoint.Recommendations.Concat(checkpoint.Techniques))
                if (id is not null) restored.SetReportChoice(id, true);
        if (checkpoint.Stage == MissionStage.Debrief)
        {
            if (restored.Stage == MissionStage.Rapport)
                restored.SubmitReport(checkpoint.Recommendations, checkpoint.Techniques);
            else if (restored.Burned) restored.Stage = MissionStage.Debrief;
        }
        if (restored.Stage != checkpoint.Stage) return false;
        run = restored;
        return true;
    }
}
