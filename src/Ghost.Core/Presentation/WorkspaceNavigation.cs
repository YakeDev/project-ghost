namespace Ghost.Core.Presentation;

public enum WorkspaceLayout { Compact, Medium, Wide }
public enum LayoutPreference { Automatic, Compact }
public sealed record WorkspaceApp(string Name, string ShortName, string Category);
public sealed record WorkspaceNavigationSnapshot(string Active, IReadOnlyList<string> OpenApps);

/// <summary>Application navigation only. No OS windows or host processes.</summary>
public sealed class WorkspaceNavigation
{
    public static IReadOnlyList<WorkspaceApp> Apps { get; } = Array.AsReadOnly(new WorkspaceApp[]
    {
        new("Mission Board", "Missions", "Operations"), new("Workspace", "Home", "Operations"),
        new("Inbox", "Mail", "Operations"), new("Terminal", "Terminal", "Investigation"),
        new("Files", "Files", "Investigation"), new("Network Atlas", "Network", "Investigation"),
        new("Event Viewer", "Events", "Investigation"), new("Evidence Journal", "Journal", "Investigation"),
        new("Report Desk", "Report", "Operations"), new("Debrief", "Debrief", "Operations"),
        new("Settings", "Settings", "System"), new("Recovery", "Recovery", "System"),
        new("Notifications", "Alerts", "System"),
        new("Echo Mentor", "Echo", "Learning"), new("Knowledge", "Skills", "Learning"),
        new("Operations", "Ops", "Training")
    });

    private readonly List<string> _open = new() { "Mission Board" };
    private readonly List<string> _recent = new() { "Mission Board" };
    public string Active { get; private set; } = "Mission Board";
    public LayoutPreference Preference { get; private set; }
    public WorkspaceNavigationSnapshot Snapshot() => new(Active, Array.AsReadOnly(_open.ToArray()));

    public bool Open(string? app)
    {
        if (app is null || !Apps.Any(a => a.Name == app)) return false;
        if (!_open.Contains(app)) _open.Add(app);
        _recent.Remove(app); _recent.Add(app);
        Active = app;
        return true;
    }

    public bool Close(string? app)
    {
        if (app is null || app == "Mission Board" || !_open.Remove(app)) return false;
        _recent.Remove(app);
        if (Active == app) Active = _recent[^1];
        return true;
    }

    public bool SetPreference(LayoutPreference preference)
    {
        if (!Enum.IsDefined(preference)) return false;
        Preference = preference;
        return true;
    }

    public WorkspaceLayout LayoutFor(float logicalWidth)
    {
        if (!float.IsFinite(logicalWidth) || logicalWidth < 768 || Preference == LayoutPreference.Compact)
            return WorkspaceLayout.Compact;
        if (logicalWidth >= 1200) return WorkspaceLayout.Wide;
        return WorkspaceLayout.Medium;
    }

    public void Reset()
    {
        _open.Clear(); _recent.Clear();
        _open.Add("Mission Board"); _recent.Add("Mission Board");
        Active = "Mission Board";
    }
}
