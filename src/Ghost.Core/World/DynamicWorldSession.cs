namespace Ghost.Core.World;

public sealed record SystemEvent(string Id, int Tick, string HostId, string ServiceId,
    ServiceState Previous, ServiceState Current, string Summary);
public sealed record ServiceObservation(string Id, int Tick, ServiceView Service);

/// <summary>Deterministic scenario state; time advances only on explicit local actions.</summary>
public sealed class DynamicWorldSession
{
    public const int MaxObservations = 64;
    private readonly VirtualWorld _world = new();
    private readonly WorldScenario _scenario;
    private readonly Dictionary<string, ServiceView> _services;
    private readonly List<SystemEvent> _events = new();
    private readonly List<ServiceObservation> _observations = new();

    public int Tick { get; private set; }
    public bool IsPaused { get; private set; }
    public ScenarioSummary Scenario => _scenario.Summary;
    public WorldTerminal Terminal { get; }

    public DynamicWorldSession(string scenarioId = "GENESIS-WORLD-LAB")
    {
        _scenario = WorldScenarioCatalog.Resolve(scenarioId);
        _services = _world.Inventory().SelectMany(h => _world.ServicesFor(h.Id))
            .ToDictionary(s => s.Id, StringComparer.Ordinal);
        Terminal = new(_world);
    }

    public IReadOnlyList<HostView> Inventory() => _world.Inventory();
    public IReadOnlyList<NetworkLink> Topology() => _world.Topology();
    public IReadOnlyList<ServiceView> ServicesFor(string? hostId) =>
        Array.AsReadOnly(_services.Values.Where(s => s.HostId == hostId)
            .OrderBy(s => s.Id, StringComparer.Ordinal).ToArray());
    public IReadOnlyList<SystemEvent> Events() => Array.AsReadOnly(_events.ToArray());
    public IReadOnlyList<ServiceObservation> Observations() => Array.AsReadOnly(_observations.ToArray());

    public void Pause() => IsPaused = true;
    public void Resume() => IsPaused = false;

    public bool Advance()
    {
        if (IsPaused || Tick >= Scenario.DurationTicks) return false;
        Tick++;
        foreach (var change in _scenario.Schedule.Where(c => c.Tick == Tick))
        {
            // Every transition resolves within the authorized service catalog.
            if (!_services.TryGetValue(change.ServiceId, out var previous) ||
                previous.State == change.State) continue;
            _services[change.ServiceId] = previous with { State = change.State };
            _events.Add(new($"LOG-{_events.Count + 1:D3}", Tick, previous.HostId,
                previous.Id, previous.State, change.State, change.Summary));
        }
        return true;
    }

    public ServiceObservation? ObserveService(string? id)
    {
        if (id is null || !_services.TryGetValue(id, out var service)) return null;
        var existing = _observations.FirstOrDefault(o => o.Tick == Tick && o.Service.Id == id);
        if (existing is not null) return existing;
        if (_observations.Count >= MaxObservations) return null;
        var observation = new ServiceObservation($"OBS-{_observations.Count + 1:D3}", Tick, service);
        _observations.Add(observation);
        return observation;
    }
}
