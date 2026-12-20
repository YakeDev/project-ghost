using Godot;
using Ghost.Core.Station;

namespace Ghost.Desktop.Station;

/// <summary>
/// Window audit (CI): opens every application of the desktop and clicks, with the mouse, the minimize, maximize and close
/// buttons of each window, its taskbar entry and the desktop links. A click that lands on another control is a failure too.
/// </summary>
public partial class StationApp
{
    private readonly List<string> _audit = new();
    private int _shot;

    private Node? DeskWindow(string key) =>
        _desktop?.Get("windows").AsGodotDictionary().TryGetValue(key, out var w) == true ? w.AsGodotObject() as Node : null;

    private async Task Frames(int count = 2)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Moves the mouse onto the control, checks nothing covers it, then clicks it like a player.</summary>
    private async Task<bool> Click(Control? target, string what)
    {
        if (target is null || !IsInstanceValid(target) || !target.IsVisibleInTree()) { _audit.Add(what + ": not visible"); return false; }
        var center = target.GetGlobalRect().GetCenter();
        var viewport = GetViewport();
        if (!viewport.GetVisibleRect().HasPoint(center)) { _audit.Add($"{what}: off screen at {center}"); return false; }
        var at = center;
        viewport.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await Frames(1);
        var hovered = viewport.GuiGetHoveredControl();
        if (hovered != target && (hovered is null || !target.IsAncestorOf(hovered)))
        {
            _audit.Add($"{what}: covered by {hovered?.GetPath().ToString() ?? "nothing"}");
            return false;
        }
        viewport.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at, GlobalPosition = at }, true);
        viewport.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at, GlobalPosition = at }, true);
        await Frames(3);
        return true;
    }

    /// <summary>A title bar button: Min, Max, Full or Close.</summary>
    private static Button? TitleButton(Node window, string which) =>
        window.Get("title_bar").AsGodotObject() is Node bar ? bar.GetNodeOrNull<Button>("Window" + which) : null;

    private Control? TaskEntry(string key) =>
        _desktop?.Get("running").AsGodotDictionary().TryGetValue(key, out var t) == true ? t.AsGodotObject() as Control : null;

    /// <summary>Minimize, taskbar, maximize to the whole workspace, restore, close: on one open window.</summary>
    private async Task AuditWindow(string key, string label)
    {
        GD.Print("AUDIT window ", label);
        if (DeskWindow(key) is not Control window) { _audit.Add(label + ": did not open"); return; }
        // The player clicks a window to bring it to the front before using its buttons.
        _desktop!.Call("_raise", key);
        await Frames();
        var desk = (Control)window.GetParent();
        // Minimize hides it but keeps its taskbar entry; the entry brings it back.
        if (window.Get("expanded").AsBool()) await Click(TitleButton(window, "Max"), label + " restore (initial)");
        await Click(TitleButton(window, "Min"), label + " minimize");
        if (window.Visible) _audit.Add(label + ": minimize did not hide the window");
        await Click(TaskEntry(key), label + " taskbar");
        if (!window.Visible) _audit.Add(label + ": taskbar entry did not bring the window back");
        // Maximize fills the whole workspace between the top bar and the banner.
        await Click(TitleButton(window, "Max"), label + " maximize");
        await Frames();
        if (!window.Position.IsEqualApprox(Vector2.Zero) || !window.Size.IsEqualApprox(desk.Size))
            _audit.Add($"{label}: maximize gave {window.Position} {window.Size}, workspace is {desk.Size}");
        if (window.Get("content").AsGodotObject() is Control body && (body.Size.X < desk.Size.X - 16 || body.Size.Y < desk.Size.Y - 60))
            _audit.Add($"{label}: maximized content stays {body.Size} in a {desk.Size} workspace");
        if (OS.GetEnvironment("GHOST_AUDIT_SHOTS") is { Length: > 0 } dir)
        {
            await Frames(4);
            GetViewport().GetTexture().GetImage().SavePng($"{dir}/{_shot++:00}-{label.Replace(' ', '_').Replace('·', '-').Replace('\'', '_')}.png");
        }
        await Click(TitleButton(window, "Max"), label + " restore");
        await Frames();
        if (window.Size.IsEqualApprox(desk.Size)) _audit.Add(label + ": restore kept the maximized size");
        // Full screen covers the whole screen, top bar and banner hidden; the same button comes back.
        await Click(TitleButton(window, "Full"), label + " full screen");
        await Frames(3);
        var screen = ((Control)_desktop!).Size;
        if (!window.Size.IsEqualApprox(screen) || window.GetGlobalRect().Position.DistanceTo(((Control)_desktop).GlobalPosition) > 1)
            _audit.Add($"{label}: full screen gave {window.GetGlobalRect()} on a {screen} screen");
        if ((_desktop.FindChild("TopBar", false, false) as Control)?.Visible != false) _audit.Add(label + ": full screen kept the top bar");
        await Click(TitleButton(window, "Full"), label + " leave full screen");
        await Frames(3);
        if ((_desktop.FindChild("TopBar", false, false) as Control)?.Visible != true || window.Size.IsEqualApprox(screen))
            _audit.Add(label + ": leaving full screen did not restore the desktop");
        // Close removes the window and its taskbar entry, and nothing reopens it.
        await Click(TitleButton(window, "Close"), label + " close");
        await Frames(3);
        if (DeskWindow(key) is not null) _audit.Add(label + ": close did not close the window");
        if (TaskEntry(key) is not null) _audit.Add(label + ": close left the taskbar entry");
    }

    private async void WindowAudit()
    {
        var before = ProfileFingerprint();
        Profile.Onboarded = true;
        ShowDesktop();
        await Frames(4);
        var desktop = _desktop!;
        foreach (var key in new[] { "Terminal", "Messagerie" }) await AuditWindow(key, key);
        // Every desktop icon and every entry of the Applications menu, before and after OP-01 (which unlocks more).
        foreach (var unlocked in new[] { false, true })
        {
            if (unlocked)
            {
                Profile.Missions["OP-01"] = new MissionRecord { Runs = 1, Completions = 1, BestGrade = "A", LastSeed = 3 };
                RefreshDesktop();
                await Frames();
            }
            var constants = ((Script)desktop.GetScript()).GetScriptConstantMap();
            var tools = constants["TOOLS"].AsStringArray();
            GD.Print("AUDIT icons ", string.Join(",", constants["SHORTCUTS"].AsStringArray()), " tools ", string.Join(",", tools));
            foreach (var key in constants["SHORTCUTS"].AsStringArray().Concat(tools))
            {
                var fromMenu = tools.Contains(key);
                if (fromMenu)
                {
                    await Click(MenuButtonOf(desktop), "Applications menu");
                    await Click(desktop.FindChild("Menu" + key, true, false) as Control, "menu " + key);
                }
                else
                {
                    var icon = (desktop.Get("shortcuts").AsGodotObject() as Node)?.GetNodeOrNull<Control>(key);
                    // An icon can sit under a window: the player would move it, the audit opens it from the menu.
                    if (icon is not null && !(await Covered(icon))) await Click(icon, "icon " + key);
                    else
                    {
                        await Click(MenuButtonOf(desktop), "Applications menu");
                        await Click(desktop.FindChild("Menu" + key, true, false) as Control, "menu " + key);
                    }
                }
                await Frames(3);
                var window = key is "Missions" || (key == "Enquête" && unlocked) ? "ops" : key;
                await AuditWindow(window, (unlocked ? "after OP-01 · " : "") + key);
            }
        }
        // Personalization: the right-click entry opens Paramètres on the backgrounds, a click changes the wallpaper.
        desktop.Call("_context_pick", 0);
        await Frames(3);
        if (DeskWindow("Paramètres")?.Get("content").AsGodotObject() is not SettingsView settings || settings.Section != "Personnalisation")
            _audit.Add("right-click « Changer le fond d'écran » did not open the backgrounds");
        else
        {
            await Click(settings.FindChild("Backgroundcircuit", true, false) as Control, "background Circuit");
            await Frames(2);
            if (Profile.Settings.Background != "circuit") _audit.Add("background click did not change the setting");
            if (desktop.GetNodeOrNull<TextureRect>("Wallpaper")?.Texture?.ResourcePath != SettingsView.BackgroundPath("circuit"))
                _audit.Add("the desktop wallpaper did not change");
            await Click(settings.FindChild("AmbienceAube", true, false) as Control, "ambience Aube");
            if (Profile.Settings.Wallpaper != "Aube") _audit.Add("ambience click did not change the tint");
            foreach (var section in SettingsView.Sections)
            {
                await Click(settings.FindChild("Section" + section, true, false) as Control, "settings " + section);
                if (settings.Section != section) _audit.Add("settings section " + section + " did not open");
            }
            desktop.Call("_close", "Paramètres");
        }
        // Station applications: a mission, the hub and every screen it leads to.
        var screens = new (string Label, Func<Control> Make)[]
        {
            ("Missions", () => new HubScreen(this)),
            ("Règles", () => new RulesScreen(this, ShowDesktop)),
            ("Tableau", () => new BoardScreen(this, ShowDesktop)),
            ("Labo", () => new LabScreen(this)),
            ("Garde de nuit", () => new NightWatchScreen(this, 7)),
            ("Chasse", () => new HuntScreen(this, 7)),
            ("Carte", () => new CardScreen(this, ShowDesktop)),
            ("Miroir", () => new ReplayScreen(this, NightShiftMission.Instance.Build(3), ShowDesktop)),
        };
        foreach (var (label, make) in screens)
        {
            Show(make());
            await Frames(3);
            await AuditWindow("ops", label);
        }
        StartMission(NightShiftMission.Instance, GuidanceLevel.Recrue, 7);
        await Frames(3);
        await AuditWindow("mission", "Poste d'analyse");
        if (Profile.Active is null) _audit.Add("closing the mission window lost the mission");
        Profile.Active = null;
        if (ProfileFingerprint() != before) _audit.Add("the real profile on disk changed");
        foreach (var f in _audit) GD.PrintErr("GHOST_WINDOW_AUDIT_FAILURE " + f);
        GD.Print(_audit.Count == 0 ? "GHOST_WINDOW_AUDIT OK" : $"GHOST_WINDOW_AUDIT FAILED {_audit.Count}");
        GetTree().Quit(_audit.Count == 0 ? 0 : 1);
    }

    private static Control? MenuButtonOf(Node desktop) =>
        desktop.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == "Applications ▾");

    private async Task<bool> Covered(Control target)
    {
        var at = target.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await Frames(1);
        var hovered = GetViewport().GuiGetHoveredControl();
        return hovered != target && (hovered is null || !target.IsAncestorOf(hovered));
    }
}
