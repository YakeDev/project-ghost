namespace Ghost.Core.Missions;

public sealed record InvestigationArtifact(string Id, string Title, string Content);
public sealed record InvestigationChoice(string Id, string Label);
public sealed record InvestigationReport(string? FirstEvidence, string? SecondEvidence,
    string? Conclusion, string? Recommendation, string? Note);
public sealed record InvestigationSnapshot(MissionPhase Phase, Difficulty Difficulty,
    int Attempt, int Experience, IReadOnlyList<string> Inspected, Assessment? Assessment);

internal sealed record InvestigationCase(Mandate Briefing, InvestigationArtifact[] Artifacts,
    InvestigationChoice[] Conclusions, InvestigationChoice[] Recommendations,
    string RequiredFirst, string RequiredSecond, string CorrectConclusion, string CorrectRecommendation);

/// <summary>Built-in fictional training cases. No external targets or executable content.</summary>
public sealed class InvestigationSession
{
    private readonly InvestigationCase _case;
    private readonly HashSet<string> _inspected = new(StringComparer.Ordinal);
    private MissionPhase _phase = MissionPhase.Available;
    private Difficulty _difficulty = Difficulty.Standard;
    private int _attempt, _xp;
    private Assessment? _assessment;
    public Mandate Briefing => _case.Briefing;

    public InvestigationSession(string id) => _case = id switch
    {
        "GEN-03" => new(
            new("GEN-03", "Echoes in the Logs", "Synthetic event records and maintenance notes.",
                "Compare records from the fictional archive and identify an evidenced explanation."),
            new[] {
                new InvestigationArtifact("L01", "Archive events", "T0002 catalog delayed; T0005 catalog recovered."),
                new InvestigationArtifact("L02", "Maintenance record", "T0002 scheduled capacity adjustment; T0005 adjustment closed."),
                new InvestigationArtifact("L03", "Operator note", "An unrelated display refresh occurred at T0001.")
            },
            new[] { new InvestigationChoice("A", "Unrelated display refresh"), new InvestigationChoice("B", "Scheduled service maintenance"), new InvestigationChoice("C", "Insufficient scope for a conclusion") },
            new[] { new InvestigationChoice("A", "Document and verify recovery"), new InvestigationChoice("B", "Delete the event records"), new InvestigationChoice("C", "Ignore the chronology") },
            "L01", "L02", "B", "A"),
        "GEN-04" => new(
            new("GEN-04", "The Missing Permission", "Fictional access records and role policy.",
                "Investigate an access discrepancy and recommend the least-privilege response."),
            new[] {
                new InvestigationArtifact("P01", "Access request", "Analyst requested read access to the shared report; access denied."),
                new InvestigationArtifact("P02", "Approved role policy", "Analyst role: read access to shared reports. Private records remain restricted."),
                new InvestigationArtifact("P03", "Unrelated account record", "Visitor role: no shared-report access.")
            },
            new[] { new InvestigationChoice("A", "All restrictions should be removed"), new InvestigationChoice("B", "Visitor role is affected"), new InvestigationChoice("C", "Observed denial conflicts with the approved analyst role") },
            new[] { new InvestigationChoice("A", "Grant unrestricted access"), new InvestigationChoice("B", "Request review of only the approved read entitlement"), new InvestigationChoice("C", "Remove the audit trail") },
            "P01", "P02", "C", "B"),
        "GEN-05" => new(
            new("GEN-05", "Silent Signal", "Fictional service alerts, status and incident procedure.",
                "Assess an alert and propose an evidence-preserving incident response."),
            new[] {
                new InvestigationArtifact("S01", "Monitor alert", "T0003 expected heartbeat absent; source: fictional event index."),
                new InvestigationArtifact("S02", "Service status", "T0003 event index unavailable; no verified cause."),
                new InvestigationArtifact("S03", "Incident procedure", "Preserve evidence, notify the authorized coordinator, and investigate before attribution.")
            },
            new[] { new InvestigationChoice("A", "Service disruption confirmed; cause unverified"), new InvestigationChoice("B", "A specific attacker is confirmed"), new InvestigationChoice("C", "All services are healthy") },
            new[] { new InvestigationChoice("A", "Destroy the logs"), new InvestigationChoice("B", "Attribute without evidence"), new InvestigationChoice("C", "Preserve evidence and escalate through the authorized procedure") },
            "S01", "S02", "A", "C"),
        _ => throw new ArgumentException("Unknown investigation.", nameof(id))
    };

    public InvestigationSnapshot Snapshot() => new(_phase, _difficulty, _attempt, _xp,
        Array.AsReadOnly(_inspected.OrderBy(x => x, StringComparer.Ordinal).ToArray()), _assessment);

    public MissionResult Accept(Difficulty difficulty)
    {
        if (_phase != MissionPhase.Available || !Enum.IsDefined(difficulty))
            return new(MissionError.InvalidState, "Mandate unavailable.");
        _difficulty = difficulty;
        StartAttempt();
        return new(MissionError.None, "Mandate accepted.");
    }

    private void StartAttempt()
    {
        _phase = MissionPhase.Active;
        _attempt++;
        _inspected.Clear();
        _assessment = null;
    }

    public IReadOnlyList<(string Id, string Title)> Catalog() => _phase == MissionPhase.Available
        ? Array.Empty<(string, string)>()
        : Array.AsReadOnly(_case.Artifacts.Select(a => (a.Id, a.Title)).ToArray());

    public InvestigationArtifact? Inspect(string? id)
    {
        if (_phase != MissionPhase.Active) return null;
        var item = _case.Artifacts.FirstOrDefault(a => a.Id == id);
        if (item is not null) _inspected.Add(item.Id);
        return item;
    }

    public IReadOnlyList<InvestigationChoice> Conclusions() => _phase == MissionPhase.Available
        ? Array.Empty<InvestigationChoice>() : Array.AsReadOnly(_case.Conclusions.ToArray());
    public IReadOnlyList<InvestigationChoice> Recommendations() => _phase == MissionPhase.Available
        ? Array.Empty<InvestigationChoice>() : Array.AsReadOnly(_case.Recommendations.ToArray());

    public MissionResult Submit(InvestigationReport? report)
    {
        if (_phase != MissionPhase.Active) return new(MissionError.InvalidState, "No active mandate.");
        if (report is null || string.IsNullOrWhiteSpace(report.Note) || report.Note.Length > 1000 ||
            report.Note.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) ||
            (report.FirstEvidence?.Length ?? 0) > 16 || (report.SecondEvidence?.Length ?? 0) > 16 ||
            !_case.Conclusions.Any(c => c.Id == report.Conclusion) ||
            !_case.Recommendations.Any(c => c.Id == report.Recommendation))
            return new(MissionError.InvalidInput, "Complete the structured report.");
        var inspected = _inspected.Contains(_case.RequiredFirst) && _inspected.Contains(_case.RequiredSecond);
        var references = inspected && (
            (report.FirstEvidence == _case.RequiredFirst && report.SecondEvidence == _case.RequiredSecond) ||
            (report.FirstEvidence == _case.RequiredSecond && report.SecondEvidence == _case.RequiredFirst));
        var conclusion = report.Conclusion == _case.CorrectConclusion;
        var recommendation = report.Recommendation == _case.CorrectRecommendation;
        var pass = inspected && references && conclusion && recommendation;
        _assessment = new(inspected ? 50 : 0, references ? 30 : 0,
            (conclusion ? 10 : 0) + (recommendation ? 10 : 0), pass,
            pass ? "Mandate completed. Evidence and conclusion are consistent." :
                "Review the sources, conclusion and recommended action.");
        if (pass)
        {
            _phase = MissionPhase.Completed;
            if (_xp == 0) _xp = _assessment.Score;
        }
        return new(MissionError.None, pass ? "Report accepted." : "Report assessed; mandate remains active.");
    }

    public MissionResult Replay()
    {
        if (_phase != MissionPhase.Completed) return new(MissionError.InvalidState, "Complete the mandate first.");
        StartAttempt();
        return new(MissionError.None, "Replay started. Historical XP preserved.");
    }

    public string? RequestHint() => _phase != MissionPhase.Active || _difficulty == Difficulty.Expert ? null :
        "Compare independent sources and choose a conclusion supported by the evidence.";
}
