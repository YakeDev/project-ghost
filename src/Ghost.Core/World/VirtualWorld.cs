namespace Ghost.Core.World;

public enum ServiceState { Available, Degraded, Offline }
public sealed record HostView(string Id, string Name, string Role, string VirtualAddress);
public sealed record ServiceView(string Id, string HostId, string Name, ServiceState State);
public sealed record NetworkLink(string From, string To);

/// <summary>Finite fictional inventory, not a discovery or connection service.</summary>
public sealed class VirtualWorld
{
    public const string ScenarioId = "GENESIS-WORLD-LAB";
    public const int Version = 1;

    private static readonly HostView[] Hosts =
    {
        new("workstation", "ghost-workstation", "Operator station", "192.0.2.10"),
        new("archive", "kivu-archive", "Document archive", "192.0.2.20"),
        new("monitor", "kivu-monitor", "Event monitor", "192.0.2.30"),
        new("private", "restricted-host", "Outside mandate", "192.0.2.40")
    };
    private static readonly ServiceView[] Services =
    {
        new("documents", "archive", "Document catalog", ServiceState.Available),
        new("events", "monitor", "Event index", ServiceState.Degraded),
        new("local", "workstation", "Local workspace", ServiceState.Available),
        new("private-service", "private", "Restricted catalog", ServiceState.Offline)
    };
    private static readonly NetworkLink[] Links =
    {
        new("workstation", "archive"), new("workstation", "monitor"), new("monitor", "private")
    };
    private readonly HashSet<string> _scope = new(StringComparer.Ordinal)
        { "workstation", "archive", "monitor" };

    public VirtualIdentity Operator { get; } = new("operator", "analysts");
    public VirtualFileSystem Files { get; } = new(new VirtualNode[]
    {
        new("/", true, "system", "system", 493), // 0755
        new("/home", true, "system", "system", 493),
        new("/home/operator", true, "operator", "analysts", 488), // 0750
        new("/home/operator/brief.txt", false, "operator", "analysts", 416,
            "GHOST training environment. Observe, document, report."), // 0640
        new("/home/operator/notes.txt", false, "operator", "analysts", 416,
            "All resources in this session are simulated."),
        new("/home/operator/reports", true, "operator", "analysts", 488),
        new("/shared", true, "system", "analysts", 488),
        new("/shared/readme.txt", false, "system", "analysts", 416,
            "Synthetic shared archive. Training documents only."),
        new("/shared/private.txt", false, "system", "system", 384, "Restricted fictional data."), // 0600
        new("/restricted", true, "system", "system", 448), // 0700
        new("/restricted/hidden.txt", false, "system", "system", 384, "Restricted fictional data."),
        new("/etc", true, "system", "system", 493),
        new("/etc/world.txt", false, "system", "system", 420, "GENESIS / 2026 / SIMULATION") // 0644
    });

    public IReadOnlyList<HostView> Inventory() =>
        Array.AsReadOnly(Hosts.Where(h => _scope.Contains(h.Id)).ToArray());

    public IReadOnlyList<NetworkLink> Topology() =>
        Array.AsReadOnly(Links.Where(l => _scope.Contains(l.From) && _scope.Contains(l.To)).ToArray());

    public IReadOnlyList<ServiceView> ServicesFor(string? hostId) =>
        Array.AsReadOnly(hostId is not null && _scope.Contains(hostId)
            ? Services.Where(s => s.HostId == hostId).ToArray()
            : Array.Empty<ServiceView>());

    public HostView? InspectHost(string? hostId) =>
        hostId is not null && _scope.Contains(hostId) ? Hosts.FirstOrDefault(h => h.Id == hostId) : null;
}
