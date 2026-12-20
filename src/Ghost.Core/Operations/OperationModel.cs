namespace Ghost.Core.Operations;

/// <summary>A question the operator answers with evidence found in the simulated systems.</summary>
public sealed record OperationObjective(
    string Id,
    string Prompt,
    string Expected,
    bool CaseSensitive,
    IReadOnlyList<string> Hints);

/// <summary>A synthetic file placed in the operation's virtual file system.</summary>
public sealed record OperationFile(string Path, string Owner, string Group, int Mode, string Content);

/// <summary>Everything an operation generates from its seed: the world to explore and what must be proven.</summary>
public sealed record OperationScenario(
    string Id,
    string Title,
    string Briefing,
    IReadOnlyList<string> Techniques,
    IReadOnlyList<OperationFile> Files,
    IReadOnlyList<OperationObjective> Objectives)
{
    /// <summary>For each objective, the evidence line that proves its answer (shown once the answer is confirmed).</summary>
    public IReadOnlyDictionary<string, string> Proofs { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Generated facts the mission layer needs (containment targets, timeline). Never shown to a mentor.</summary>
    public IReadOnlyDictionary<string, string> Facts { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}

public enum OperationMode { Guided, Expert }

public sealed record OperationSubmission(string ObjectiveId, string Answer, bool Correct);

public sealed record ObjectiveView(string Id, string Prompt, bool Solved, int WrongAttempts, int HintsUsed);

public sealed record OperationReport(
    string OperationId,
    ulong Seed,
    OperationMode Mode,
    int Solved,
    int Total,
    int WrongAttempts,
    int HintsUsed,
    int Score,
    bool Completed);

/// <summary>Replayable save: the seed regenerates the world; the journal replays the operator's decisions.</summary>
public sealed record OperationCheckpoint(
    string OperationId,
    ulong Seed,
    OperationMode Mode,
    IReadOnlyList<OperationJournalEntry> Journal);

public sealed record OperationJournalEntry(string Kind, string ObjectiveId, string? Answer);
