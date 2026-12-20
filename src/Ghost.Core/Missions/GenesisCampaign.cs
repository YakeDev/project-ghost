using Ghost.Core.World;
using Ghost.Core.Intelligence;
using Ghost.Core.Terminal;

namespace Ghost.Core.Missions;

public enum CampaignActionKind { Accept, Replay, ReadDocument, RecordEvidence, SubmitFirst,
    Advance, ObserveService, SubmitAtlas, InspectArtifact, SubmitInvestigation, ReadMessage, NarrativeDecision, Restart, InspectContract, ResolveContract }
public sealed record CampaignAction(string MissionId, CampaignActionKind Kind,
    Difficulty? Difficulty = null, string? Target = null, string? Note = null,
    MissionReport? FirstReport = null, AtlasReport? AtlasReport = null,
    InvestigationReport? InvestigationReport = null);
public sealed record CampaignCheckpoint(int Version, CampaignAction[] Actions);
public sealed record CampaignMissionView(Mandate Mandate, bool Unlocked, MissionPhase Phase, int Experience);
public sealed record CampaignResult(bool Success, string Message);

/// <summary>Campaign boundary: one active mandate, sequential unlocks, and a replayable typed journal.</summary>
public sealed class GenesisCampaign
{
    public const int MaxActions = 512;
    public const int Version = 1;
    private readonly MissionTimeline _first = new();
    private readonly NetworkAtlasSession _atlas = new();
    private readonly InvestigationSession[] _cases =
        { new("GEN-03"), new("GEN-04"), new("GEN-05") };
    private readonly List<CampaignAction> _actions = new();
    private readonly List<PracticeResult> _practice = new();

    public IReadOnlyList<CampaignMissionView> Missions()
    {
        var first = _first.Snapshot();
        var atlas = _atlas.Snapshot();
        var items = new List<CampaignMissionView>
        {
            new(FirstContactSession.Briefing, true, first.Phase, first.Experience),
            new(NetworkAtlasSession.Briefing, first.Experience > 0, atlas.Phase, atlas.Experience)
        };
        foreach (var investigation in _cases)
        {
            var state = investigation.Snapshot();
            items.Add(new(investigation.Briefing, items[^1].Experience > 0, state.Phase, state.Experience));
        }
        return Array.AsReadOnly(items.ToArray());
    }

    public int Experience => Missions().Sum(m => m.Experience);
    public IReadOnlyList<SkillProgress> Knowledge() => LearningEngine.Knowledge(_practice);
    public MissionRecommendation RecommendedMission() => LearningEngine.Recommend(Missions(), _practice);
    public MentorBrief Mentor(string? missionId)
    {
        var mission = Missions().FirstOrDefault(m => m.Mandate.Id == missionId);
        if (mission is null || !mission.Unlocked) return LearningEngine.Coach(mission, null, null);
        var (difficulty, assessment) = CurrentAssessment(mission.Mandate.Id);
        return LearningEngine.Coach(mission, difficulty, assessment);
    }

    private (Difficulty Difficulty, Assessment? Assessment) CurrentAssessment(string missionId)
    {
        if (missionId == "GEN-01")
        {
            var state = _first.Snapshot();
            return (state.Difficulty, state.Assessment);
        }
        if (missionId == "GEN-02")
        {
            var state = _atlas.Snapshot();
            return (state.Difficulty, state.Assessment);
        }
        var investigation = Case(missionId)!.Snapshot();
        return (investigation.Difficulty, investigation.Assessment);
    }
    public OperatorProfile Profile() => GenesisNarrative.Profile(Missions(), _actions);
    public OrganizationBrief Organization() => GenesisNarrative.Organization;
    public IReadOnlyList<CampaignMessage> Inbox() => GenesisNarrative.Inbox(Missions(), _actions);
    public IReadOnlyList<NarrativeChoice> FollowUpChoices() =>
        Missions().All(m => m.Experience > 0 && m.Phase != MissionPhase.Active) && Profile().FollowUpPriority is null
            ? GenesisNarrative.Choices : Array.Empty<NarrativeChoice>();
    public IReadOnlyList<ContractView> Contracts() => SideContracts.Build(Missions(), _actions);
    public CampaignCheckpoint Checkpoint() => new(Version, _actions.ToArray());
    public MissionSnapshot FirstState() => _first.Snapshot();
    public AtlasSnapshot AtlasState() => _atlas.Snapshot();
    public IReadOnlyList<HostView> Inventory() => _atlas.Inventory();
    public IReadOnlyList<NetworkLink> Topology() => _atlas.Topology();
    public IReadOnlyList<ServiceView> ServicesFor(string? hostId) => _atlas.ServicesFor(hostId);
    public IReadOnlyList<SystemEvent> Events() => _atlas.Events();
    public IReadOnlyList<ServiceObservation> Observations() => _atlas.Observations();
    private InvestigationSession? Case(string? id) => _cases.FirstOrDefault(c => c.Briefing.Id == id);
    public InvestigationSnapshot? InvestigationState(string? id) => Case(id)?.Snapshot();
    public IReadOnlyList<(string Id, string Title)> Artifacts(string? id) =>
        Case(id)?.Catalog() ?? Array.Empty<(string, string)>();
    public IReadOnlyList<InvestigationChoice> Conclusions(string? id) =>
        Case(id)?.Conclusions() ?? Array.Empty<InvestigationChoice>();
    public IReadOnlyList<InvestigationChoice> Recommendations(string? id) =>
        Case(id)?.Recommendations() ?? Array.Empty<InvestigationChoice>();
    public string? Hint(string id) => id switch
    {
        "GEN-01" => _first.RequestHint(), "GEN-02" => _atlas.RequestHint(), _ => Case(id)?.RequestHint()
    };

    public CampaignResult Apply(CampaignAction? action)
    {
        if (action is null || !WellFormed(action)) return Fail("Invalid campaign action.");
        if (_actions.Count >= MaxActions) return Fail("Campaign journal capacity reached.");
        if (action.Kind is CampaignActionKind.InspectContract or CampaignActionKind.ResolveContract)
        {
            var contractResult = SideContracts.Validate(action, Missions(), _actions);
            if (contractResult.Success) _actions.Add(action);
            return contractResult;
        }
        if (action.Kind == CampaignActionKind.ReadMessage)
        {
            var message = Inbox().FirstOrDefault(m => m.Id == action.Target);
            if (message is null || message.Read || !message.Id.StartsWith(action.MissionId + "-", StringComparison.Ordinal))
                return Fail("Message unavailable or already read.");
            _actions.Add(action);
            return Ok("Message marked read.");
        }
        if (action.Kind == CampaignActionKind.NarrativeDecision)
        {
            if (action.MissionId != "GEN-05" || Missions().Any(m => m.Phase == MissionPhase.Active) ||
                !FollowUpChoices().Any(c => c.Id == action.Target))
                return Fail("Follow-up choice unavailable.");
            _actions.Add(action);
            return Ok("Follow-up priority recorded.");
        }
        var missions = Missions();
        var selected = missions.FirstOrDefault(m => m.Mandate.Id == action.MissionId);
        if (selected is null || !selected.Unlocked) return Fail("Mandate locked or unavailable.");
        if (action.Kind == CampaignActionKind.Restart && action.MissionId != "GEN-02")
            return Fail("Restart is available for Atlas only.");
        if (action.Kind is CampaignActionKind.Accept or CampaignActionKind.Replay)
        {
            if (missions.Any(m => m.Phase == MissionPhase.Active)) return Fail("Finish the active mandate first.");
        }
        else if (selected.Phase != MissionPhase.Active) return Fail("Mandate is not active.");
        // Reopening an already observed resource does not consume journal capacity.
        // Old checkpoints containing redundant reads still restore successfully.
        var alreadyRecorded = IsRedundantInspection(action);
        var result = action.MissionId switch
        {
            "GEN-01" => ApplyFirst(action),
            "GEN-02" => ApplyAtlas(action),
            _ => ApplyCase(Case(action.MissionId)!, action)
        };
        if (result.Success)
        {
            if (!alreadyRecorded) _actions.Add(action);
            if (action.Kind is CampaignActionKind.SubmitFirst or CampaignActionKind.SubmitAtlas or CampaignActionKind.SubmitInvestigation)
            {
                var (difficulty, assessment) = CurrentAssessment(action.MissionId);
                if (assessment is not null) _practice.Add(new(action.MissionId, difficulty, assessment));
            }
        }
        return result;
    }

    private bool IsRedundantInspection(CampaignAction action)
    {
        if (action.Kind == CampaignActionKind.ReadDocument && action.MissionId == "GEN-01")
        {
            var source = action.Target switch { "brief.txt" => "doc:brief", "notes.txt" => "doc:notes", _ => null };
            return source is not null && _first.Snapshot().ConsultedSources.Contains(source);
        }
        if (action.Kind == CampaignActionKind.ObserveService && action.MissionId == "GEN-02")
        {
            var tick = _atlas.Snapshot().Tick;
            return _atlas.Observations().Any(o => o.Tick == tick && o.Service.Id == action.Target);
        }
        if (action.Kind == CampaignActionKind.InspectArtifact && Case(action.MissionId) is { } investigation)
            return investigation.Snapshot().Inspected.Contains(action.Target ?? "");
        return false;
    }

    // The terminal preview validates input without mutating the campaign.
    // A successful document read is then committed through the same typed action as the file explorer.
    public TerminalResult ExecuteFirstTerminal(string? input)
    {
        if (_first.Snapshot().Phase != MissionPhase.Active)
            return new(TerminalStatus.PermissionDenied, "Accept the mandate first.");
        var preview = new VirtualTerminal().Execute(input);
        if (!preview.IsSuccess || preview.SourceId is null) return preview;
        var document = preview.SourceId switch
        {
            "doc:brief" => "brief.txt", "doc:notes" => "notes.txt", _ => null
        };
        if (document is null) return new(TerminalStatus.NotFound, "Virtual document unavailable.");
        var result = Apply(new("GEN-01", CampaignActionKind.ReadDocument, Target: document));
        return result.Success ? preview : new(TerminalStatus.PermissionDenied, result.Message);
    }

    private CampaignResult ApplyFirst(CampaignAction a) => a.Kind switch
    {
        CampaignActionKind.Accept => From(_first.Accept(a.Difficulty!.Value)),
        CampaignActionKind.Replay => From(_first.Replay()),
        CampaignActionKind.ReadDocument => From(_first.InspectDocument(a.Target)),
        CampaignActionKind.RecordEvidence => From(_first.RecordEvidence(a.Target, a.Note)),
        CampaignActionKind.SubmitFirst => From(_first.Submit(a.FirstReport)),
        _ => Fail("Action unavailable for this mandate.")
    };

    private CampaignResult ApplyAtlas(CampaignAction a)
    {
        if (a.Kind == CampaignActionKind.ObserveService)
        {
            var observation = _atlas.ObserveService(a.Target);
            return observation is null ? Fail("Observation unavailable.") :
                Ok($"{observation.Id} | T{observation.Tick:D4} | {observation.Service.Name} | {observation.Service.State}");
        }
        return a.Kind switch
        {
            CampaignActionKind.Accept => From(_atlas.Accept(a.Difficulty!.Value)),
            CampaignActionKind.Replay => From(_atlas.Replay()),
            CampaignActionKind.Restart => From(_atlas.Restart()),
            CampaignActionKind.Advance => _atlas.Advance() ? Ok("Logical time advanced.") : Fail("Clock limit reached."),
            CampaignActionKind.SubmitAtlas => From(_atlas.Submit(a.AtlasReport)),
            _ => Fail("Action unavailable for this mandate.")
        };
    }

    private static CampaignResult ApplyCase(InvestigationSession session, CampaignAction a)
    {
        if (a.Kind == CampaignActionKind.InspectArtifact)
        {
            var artifact = session.Inspect(a.Target);
            return artifact is null ? Fail("Artifact unavailable.") : Ok($"{artifact.Id} | {artifact.Title}\n{artifact.Content}");
        }
        return a.Kind switch
        {
            CampaignActionKind.Accept => From(session.Accept(a.Difficulty!.Value)),
            CampaignActionKind.Replay => From(session.Replay()),
            CampaignActionKind.SubmitInvestigation => From(session.Submit(a.InvestigationReport)),
            _ => Fail("Action unavailable for this mandate.")
        };
    }

    public static bool TryRestore(CampaignCheckpoint? checkpoint, out GenesisCampaign? restored)
    {
        restored = null;
        if (checkpoint is null || checkpoint.Version != Version || checkpoint.Actions is null ||
            checkpoint.Actions.Length > MaxActions) return false;
        var candidate = new GenesisCampaign();
        foreach (var action in checkpoint.Actions)
            if (!candidate.Apply(action).Success) return false;
        restored = candidate;
        return true;
    }

    private static bool WellFormed(CampaignAction a)
    {
        if (a.MissionId is not ("GEN-01" or "GEN-02" or "GEN-03" or "GEN-04" or "GEN-05")) return false;
        if (a.Difficulty.HasValue != (a.Kind == CampaignActionKind.Accept) ||
            a.Difficulty.HasValue && !Enum.IsDefined(a.Difficulty.Value)) return false;
        var needsTarget = a.Kind is CampaignActionKind.ReadDocument or CampaignActionKind.RecordEvidence or
            CampaignActionKind.ObserveService or CampaignActionKind.InspectArtifact or
            CampaignActionKind.ReadMessage or CampaignActionKind.NarrativeDecision or CampaignActionKind.InspectContract or CampaignActionKind.ResolveContract;
        if (needsTarget != (a.Target is not null) || (a.Target?.Length ?? 0) > 32) return false;
        if ((a.Note is not null) != (a.Kind == CampaignActionKind.RecordEvidence) || (a.Note?.Length ?? 0) > 1000) return false;
        return (a.FirstReport is not null) == (a.Kind == CampaignActionKind.SubmitFirst) &&
            (a.AtlasReport is not null) == (a.Kind == CampaignActionKind.SubmitAtlas) &&
            (a.InvestigationReport is not null) == (a.Kind == CampaignActionKind.SubmitInvestigation) &&
            Enum.IsDefined(a.Kind);
    }

    private static CampaignResult From(MissionResult result) => new(result.IsSuccess, result.Message);
    private static CampaignResult From(TerminalResult result) => new(result.IsSuccess, result.Output);
    private static CampaignResult Ok(string message) => new(true, message);
    private static CampaignResult Fail(string message) => new(false, message);
}
