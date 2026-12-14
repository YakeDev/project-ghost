namespace Ghost.Core.Missions;

public enum MissionPhase { Available, Active, Completed }
public enum Difficulty { Guided, Standard, Expert }
public enum Confidence { Low, Medium, High }
public enum Finding { Unspecified, TrainingWorkspace, ExternalSystem }
public enum Recommendation { Unspecified, DocumentWithinScope, ExpandBeyondMandate }
public enum MissionError { None, InvalidState, InvalidInput, UnverifiedSource, CapacityReached }

public sealed record Mandate(string Id, string Title, string Scope, string Brief);
public sealed record EvidenceItem(string Id, string SourceId, string Observation);
public sealed record MissionReport(Finding Finding, string? EvidenceId,
    string? Hypothesis, Confidence Confidence, Recommendation Recommendation);
public sealed record Assessment(int Objectives, int Evidence, int Report,
    bool Passed, string Feedback)
{
    public int Score => Objectives + Evidence + Report;
}
public sealed record MissionSnapshot(MissionPhase Phase, Difficulty Difficulty,
    int Attempt, int Revision, IReadOnlyList<string> ConsultedSources,
    IReadOnlyList<EvidenceItem> Evidence, Assessment? Assessment,
    int Experience, int BestScore)
{
    public bool CanReplay => Phase == MissionPhase.Completed;
}
public sealed record MissionResult(MissionError Error, string Message)
{
    public bool IsSuccess => Error == MissionError.None;
}
