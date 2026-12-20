using Ghost.Core.Terminal;

namespace Ghost.Core.Missions;

public enum MissionActionKind { Accept, Inspect, RecordEvidence, Submit, Replay }

public sealed record MissionAction(MissionActionKind Kind,
    Difficulty? Difficulty = null, string? Document = null,
    string? SourceId = null, string? Observation = null, MissionReport? Report = null);

public sealed record TimelineEvent(int Tick, int Attempt, MissionActionKind Kind, string Summary);
public sealed record MissionCheckpoint(int Version, string ScenarioId, int ScenarioVersion,
    MissionAction[] Actions);

/// <summary>Deterministic logical clock: one tick per committed state change.
/// The journal is the checkpoint; replay uses the same domain rules.</summary>
public sealed class MissionTimeline
{
    public const int MaxActions = 256;
    public const int FormatVersion = 1;
    private readonly FirstContactSession _session = new();
    private readonly List<MissionAction> _actions = new();
    private readonly List<TimelineEvent> _events = new();

    public MissionSnapshot Snapshot() => _session.Snapshot();
    public IReadOnlyList<TimelineEvent> Events() => Array.AsReadOnly(_events.ToArray());
    public MissionCheckpoint Checkpoint() => new(FormatVersion, FirstContactSession.Briefing.Id, 1,
        _actions.ToArray());

    public MissionResult Accept(Difficulty difficulty) => Apply(new(MissionActionKind.Accept, Difficulty: difficulty));
    public MissionResult Replay() => Apply(new(MissionActionKind.Replay));
    public MissionResult RecordEvidence(string? sourceId, string? observation) =>
        Apply(new(MissionActionKind.RecordEvidence, SourceId: sourceId, Observation: observation));
    public MissionResult Submit(MissionReport? report) => Apply(new(MissionActionKind.Submit, Report: report));
    public string? RequestHint() => _session.RequestHint();

    public TerminalResult Execute(string? command)
    {
        if (_actions.Count >= MaxActions)
            return new(TerminalStatus.PermissionDenied, "Session journal capacity reached.");
        var before = _session.Snapshot().Revision;
        var result = _session.Execute(command);
        if (result.IsSuccess && _session.Snapshot().Revision != before)
        {
            var name = result.SourceId switch { "doc:brief" => "brief.txt", "doc:notes" => "notes.txt", _ => null };
            if (name is null) throw new InvalidOperationException("Unexpected source in GEN-01.");
            Commit(new(MissionActionKind.Inspect, Document: name));
        }
        return result;
    }

    public TerminalResult InspectDocument(string? document) => document switch
    {
        "brief.txt" => Execute("cat brief.txt"),
        "notes.txt" => Execute("cat notes.txt"),
        _ => new(TerminalStatus.NotFound, "Virtual document not found.")
    };

    private MissionResult Apply(MissionAction action)
    {
        if (_actions.Count >= MaxActions) return new(MissionError.CapacityReached, "Session journal capacity reached.");
        if (!WellFormed(action)) return new(MissionError.InvalidInput, "Invalid journal action.");
        var before = _session.Snapshot().Revision;
        MissionResult result = action.Kind switch
        {
            MissionActionKind.Accept => _session.Accept(action.Difficulty!.Value),
            MissionActionKind.Replay => _session.Replay(),
            MissionActionKind.RecordEvidence => _session.RecordEvidence(action.SourceId, action.Observation),
            MissionActionKind.Submit => _session.Submit(action.Report),
            MissionActionKind.Inspect => _session.InspectDocument(action.Document).IsSuccess
                ? new(MissionError.None, "Document inspected.") : new(MissionError.InvalidInput, "Document unavailable."),
            _ => new(MissionError.InvalidInput, "Unknown action.")
        };
        if (result.IsSuccess && _session.Snapshot().Revision != before) Commit(action);
        return result;
    }

    private void Commit(MissionAction action)
    {
        _actions.Add(action);
        var state = _session.Snapshot();
        var summary = action.Kind switch
        {
            MissionActionKind.Accept => "Mandate accepted",
            MissionActionKind.Inspect => "Authorized document inspected",
            MissionActionKind.RecordEvidence => "Observation recorded",
            MissionActionKind.Submit => "Report assessed",
            MissionActionKind.Replay => "New replay attempt",
            _ => "State updated"
        };
        _events.Add(new(_actions.Count, state.Attempt, action.Kind, summary));
    }

    public static bool TryRestore(MissionCheckpoint? checkpoint, out MissionTimeline? restored)
    {
        restored = null;
        if (checkpoint is null || checkpoint.Version != FormatVersion ||
            checkpoint.ScenarioId != FirstContactSession.Briefing.Id || checkpoint.ScenarioVersion != 1 ||
            checkpoint.Actions is null || checkpoint.Actions.Length > MaxActions)
            return false;
        var candidate = new MissionTimeline();
        foreach (var action in checkpoint.Actions)
        {
            if (action is null || !WellFormed(action)) return false;
            var before = candidate._actions.Count;
            if (!candidate.Apply(action).IsSuccess || candidate._actions.Count != before + 1) return false;
        }
        restored = candidate;
        return true;
    }

    private static bool WellFormed(MissionAction a)
    {
        // Reject extraneous fields, unknown actions and values before replay.
        return a.Kind switch
        {
            MissionActionKind.Accept => a.Difficulty.HasValue && Enum.IsDefined(a.Difficulty.Value) &&
                a.Document is null && a.SourceId is null && a.Observation is null && a.Report is null,
            MissionActionKind.Inspect => a.Difficulty is null && a.Document is "brief.txt" or "notes.txt" &&
                a.SourceId is null && a.Observation is null && a.Report is null,
            MissionActionKind.RecordEvidence => a.Difficulty is null && a.Document is null &&
                a.SourceId is "doc:brief" or "doc:notes" && a.Observation is not null &&
                a.Observation.Length <= FirstContactSession.MaxNoteLength && a.Report is null,
            MissionActionKind.Submit => a.Difficulty is null && a.Document is null &&
                a.SourceId is null && a.Observation is null && a.Report is not null,
            MissionActionKind.Replay => a.Difficulty is null && a.Document is null &&
                a.SourceId is null && a.Observation is null && a.Report is null,
            _ => false
        };
    }
}
