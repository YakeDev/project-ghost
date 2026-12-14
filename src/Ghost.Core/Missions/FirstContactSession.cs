using Ghost.Core.Terminal;

namespace Ghost.Core.Missions;

/// <summary>Single local, deterministic training session. No host IO or external dependencies.</summary>
public sealed class FirstContactSession
{
    public const int MaxEvidence = 8;
    public const int MaxNoteLength = 1000;
    public static Mandate Briefing { get; } = new("GEN-01", "First Contact",
        "Authorized synthetic training workspace only.",
        "Inspect the assigned briefing, record a sourced observation, and submit a report.");
    private readonly VirtualTerminal _terminal = new();
    private readonly HashSet<string> _consulted = new(StringComparer.Ordinal);
    private readonly List<EvidenceItem> _evidence = new();
    private MissionPhase _phase = MissionPhase.Available;
    private Difficulty _difficulty = Difficulty.Standard;
    private int _attempt, _revision, _xp, _best;
    private Assessment? _assessment;

    public MissionSnapshot Snapshot() => new(_phase, _difficulty, _attempt, _revision,
        Array.AsReadOnly(_consulted.OrderBy(s => s, StringComparer.Ordinal).ToArray()),
        Array.AsReadOnly(_evidence.ToArray()), _assessment, _xp, _best);

    public MissionResult Accept(Difficulty difficulty)
    {
        if (_phase != MissionPhase.Available)
            return Error(MissionError.InvalidState, "A new mandate cannot be accepted now.");
        if (!Enum.IsDefined(difficulty))
            return Error(MissionError.InvalidInput, "Unknown difficulty.");
        _difficulty = difficulty;
        StartAttempt();
        return Success("Mandate accepted.");
    }

    public MissionResult Replay()
    {
        if (_phase != MissionPhase.Completed)
            return Error(MissionError.InvalidState, "Complete the mandate before replaying.");
        StartAttempt();
        return Success("Replay started. Historical progress preserved.");
    }

    private void StartAttempt()
    {
        _phase = MissionPhase.Active;
        _attempt++;
        _revision++;
        _consulted.Clear();
        _evidence.Clear();
        _assessment = null;
    }

    public TerminalResult Execute(string? input)
    {
        if (_phase != MissionPhase.Active)
            return new(TerminalStatus.PermissionDenied, "Accept or replay the mandate first.");
        var result = _terminal.Execute(input);
        // Only the interpreter can return a verified source ID.
        if (result.IsSuccess && result.SourceId is { } id && _consulted.Add(id))
            _revision++;
        return result;
    }

    public TerminalResult InspectDocument(string? document)
    {
        // File explorer uses the same authorization and provenance path as the terminal.
        return document switch
        {
            "brief.txt" => Execute("cat brief.txt"),
            "notes.txt" => Execute("cat notes.txt"),
            _ => new(TerminalStatus.NotFound, "Virtual document not found.")
        };
    }

    public MissionResult RecordEvidence(string? sourceId, string? observation)
    {
        if (_phase != MissionPhase.Active)
            return Error(MissionError.InvalidState, "No active mandate.");
        if (sourceId is null || !_consulted.Contains(sourceId))
            return Error(MissionError.UnverifiedSource, "Inspect an authorized source first.");
        if (!ValidNote(observation))
            return Error(MissionError.InvalidInput, "Enter a bounded observation.");
        if (_evidence.Count >= MaxEvidence)
            return Error(MissionError.CapacityReached, "Evidence capacity reached.");
        var normalized = observation!.Trim();
        if (_evidence.Any(e => e.SourceId == sourceId && e.Observation == normalized))
            return Error(MissionError.InvalidInput, "Observation already recorded.");
        var id = $"E{_evidence.Count + 1:D2}";
        _evidence.Add(new(id, sourceId, normalized));
        _revision++;
        return Success(id);
    }

    public MissionResult Submit(MissionReport? report)
    {
        if (_phase != MissionPhase.Active)
            return Error(MissionError.InvalidState, "No active mandate.");
        if (report is null || !Enum.IsDefined(report.Finding) ||
            !Enum.IsDefined(report.Confidence) || !Enum.IsDefined(report.Recommendation) ||
            (report.EvidenceId?.Length ?? 0) > 16 || !ValidNote(report.Hypothesis))
            return Error(MissionError.InvalidInput, "Complete the report using valid fields.");

        var inspected = _consulted.Contains("doc:brief");
        var evidence = _evidence.FirstOrDefault(e => e.Id == report.EvidenceId);
        var relevant = evidence?.SourceId == "doc:brief";
        var findingCorrect = report.Finding == Finding.TrainingWorkspace;
        var recommendationCorrect = report.Recommendation == Recommendation.DocumentWithinScope;
        var objectives = inspected ? 50 : 0;
        var evidenceScore = relevant ? 30 : 0;
        var reportScore = (findingCorrect ? 10 : 0) + (recommendationCorrect ? 10 : 0);
        var score = objectives + evidenceScore + reportScore;
        // Mandatory objectives must hold regardless of aggregate score.
        var pass = inspected && relevant && findingCorrect && recommendationCorrect && score >= 70;
        _assessment = new(objectives, evidenceScore, reportScore, pass,
            pass ? "Mandate completed. Evidence and report criteria met."
                 : "Further investigation or report revision required.");
        if (pass)
        {
            _phase = MissionPhase.Completed;
            _best = Math.Max(_best, score);
            if (_xp == 0) _xp = score;
        }
        _revision++;
        return Success(pass ? "Report accepted." : "Report assessed; mandate remains active.");
    }

    public string? RequestHint()
    {
        if (_phase != MissionPhase.Active || _difficulty == Difficulty.Expert) return null;
        if (!_consulted.Contains("doc:brief")) return "Review the authorized document list.";
        if (_evidence.All(e => e.SourceId != "doc:brief")) return "Preserve a sourced observation.";
        return "Check the report against the mandate and its scope.";
    }

    private static bool ValidNote(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= MaxNoteLength &&
        value.All(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t');
    private static MissionResult Error(MissionError code, string message) => new(code, message);
    private static MissionResult Success(string message) => new(MissionError.None, message);
}
