using Ghost.Core.World;

namespace Ghost.Core.Missions;

public sealed record AtlasReport(string? FirstObservationId, string? SecondObservationId,
    string? EventId, ServiceState ReportedState, string? Note);
public sealed record AtlasSnapshot(MissionPhase Phase, Difficulty Difficulty,
    int Tick, int Experience, Assessment? Assessment);

/// <summary>GEN-02 experiment. Evidence is issued by the scoped simulation.</summary>
public sealed class NetworkAtlasSession
{
    private DynamicWorldSession _world = new("GEN-02");
    private MissionPhase _phase = MissionPhase.Available;
    private Difficulty _difficulty = Difficulty.Standard;
    private Assessment? _assessment;
    private int _experience;
    public static Mandate Briefing { get; } = new("GEN-02", "Network Atlas",
        "Authorized fictional host and service inventory only.",
        "Review the inventory and correlate a service-state change with timestamped observations and an event.");

    public AtlasSnapshot Snapshot() => new(_phase, _difficulty, _world.Tick, _experience, _assessment);
    public MissionResult Accept(Difficulty difficulty)
    {
        if (_phase != MissionPhase.Available || !Enum.IsDefined(difficulty))
            return new(MissionError.InvalidState, "Mandate unavailable.");
        _difficulty = difficulty;
        _phase = MissionPhase.Active;
        return new(MissionError.None, "Mandate accepted.");
    }

    public IReadOnlyList<HostView> Inventory() =>
        _phase == MissionPhase.Available ? Array.Empty<HostView>() : _world.Inventory();
    public IReadOnlyList<NetworkLink> Topology() =>
        _phase == MissionPhase.Available ? Array.Empty<NetworkLink>() : _world.Topology();
    public IReadOnlyList<ServiceView> ServicesFor(string? hostId) =>
        _phase == MissionPhase.Available ? Array.Empty<ServiceView>() : _world.ServicesFor(hostId);
    public IReadOnlyList<SystemEvent> Events() => _world.Events();
    public IReadOnlyList<ServiceObservation> Observations() => _world.Observations();
    public bool Advance() => _phase == MissionPhase.Active && _world.Advance();
    public ServiceObservation? ObserveService(string? serviceId) =>
        _phase == MissionPhase.Active ? _world.ObserveService(serviceId) : null;

    public MissionResult Submit(AtlasReport? report)
    {
        if (_phase != MissionPhase.Active)
            return new(MissionError.InvalidState, "No active mandate.");
        if (report is null || !Enum.IsDefined(report.ReportedState) ||
            string.IsNullOrWhiteSpace(report.Note) || report.Note.Length > 1000 ||
            report.Note.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) ||
            (report.FirstObservationId?.Length ?? 0) > 16 ||
            (report.SecondObservationId?.Length ?? 0) > 16 ||
            (report.EventId?.Length ?? 0) > 16)
            return new(MissionError.InvalidInput, "Complete the structured report.");

        var first = _world.Observations().FirstOrDefault(o => o.Id == report.FirstObservationId);
        var second = _world.Observations().FirstOrDefault(o => o.Id == report.SecondObservationId);
        var entry = _world.Events().FirstOrDefault(e => e.Id == report.EventId);
        var changed = first is not null && second is not null &&
            first.Service.Id == second.Service.Id && first.Tick < second.Tick &&
            first.Service.State != second.Service.State;
        var correlated = changed && first is not null && second is not null && entry is not null &&
            entry.ServiceId == first.Service.Id && entry.Tick > first.Tick && entry.Tick <= second.Tick &&
            entry.Previous == first.Service.State && entry.Current == second.Service.State;
        var correct = second is not null && report.ReportedState == second.Service.State;
        var pass = changed && correlated && correct;
        _assessment = new(changed ? 50 : 0, correlated ? 30 : 0, correct ? 20 : 0,
            pass, pass ? "Mandate completed. Observations and event correlated." :
                "Review the evidence and chronology before resubmission.");
        if (pass)
        {
            _phase = MissionPhase.Completed;
            if (_experience == 0) _experience = _assessment.Score;
        }
        return new(MissionError.None, pass ? "Report accepted." : "Report assessed; mandate remains active.");
    }

    public MissionResult Replay()
    {
        if (_phase != MissionPhase.Completed)
            return new(MissionError.InvalidState, "Complete the mandate before replaying.");
        _world = new("GEN-02");
        _phase = MissionPhase.Active;
        _assessment = null;
        return new(MissionError.None, "Replay started. Historical XP preserved.");
    }

    public MissionResult Restart()
    {
        if (_phase != MissionPhase.Active)
            return new(MissionError.InvalidState, "No active Atlas mandate.");
        _world = new("GEN-02");
        _assessment = null;
        return new(MissionError.None, "Atlas attempt restarted. Historical XP preserved.");
    }

    public string? RequestHint() => _phase != MissionPhase.Active || _difficulty == Difficulty.Expert
        ? null : "Compare authorized observations across logical time with the system event log.";
}
