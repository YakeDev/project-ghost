namespace Ghost.Core.World;

public sealed record ScenarioSummary(string Id, int Version, string Title, int DurationTicks);
internal sealed record ScheduledTransition(int Tick, string ServiceId, ServiceState State, string Summary);
internal sealed record WorldScenario(ScenarioSummary Summary, IReadOnlyList<ScheduledTransition> Schedule);

public static class WorldScenarioCatalog
{
    private static readonly WorldScenario Lab = new(
        new("GENESIS-WORLD-LAB", 2, "Virtual World Laboratory", 12),
        Array.AsReadOnly(new ScheduledTransition[]
        {
            new(2, "documents", ServiceState.Degraded, "Document catalog capacity reduced."),
            new(4, "events", ServiceState.Available, "Event index maintenance completed."),
            new(6, "documents", ServiceState.Available, "Document catalog recovered."),
            new(8, "events", ServiceState.Offline, "Scheduled event index maintenance."),
            new(10, "events", ServiceState.Available, "Event index returned to service.")
        }));

    private static readonly WorldScenario Atlas = new(
        new("GEN-02", 1, "Network Atlas", 12),
        Array.AsReadOnly(new ScheduledTransition[]
        {
            new(2, "documents", ServiceState.Degraded, "Document catalog capacity reduced."),
            new(5, "documents", ServiceState.Available, "Document catalog recovered."),
            new(7, "events", ServiceState.Available, "Event index maintenance completed.")
        }));

    public static IReadOnlyList<ScenarioSummary> Available() =>
        Array.AsReadOnly(new[] { Lab.Summary, Atlas.Summary });

    internal static WorldScenario Resolve(string id) => id switch
    {
        "GENESIS-WORLD-LAB" => Lab,
        "GEN-02" => Atlas,
        _ => throw new ArgumentException("Unknown built-in scenario.", nameof(id))
    };
}
