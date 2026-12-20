using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// Boot, desktop, mission hub and focused workstation. Owns the operator profile, which is saved automatically after every meaningful change.
/// </summary>
public partial class StationApp : Control
{
    private const string ProfilePath = "user://ghost-operator.json";
    public OperatorProfile Profile { get; private set; } = new();
    private Control? _screen;
    private Control? _desktop;
    private readonly Godot.Collections.Dictionary _desktopSession = new();
    private Backdrop _backdrop = null!;
    private Control _layer = null!;
    private Control? _overlay;
    private Label _toast = null!;
    private double _toastTime;

    /// <summary>Self-test and screenshot modes: a throwaway profile, never read from or written to disk.</summary>
    public bool Sandbox { get; private set; }

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        Sandbox = args.Contains("--station-selftest") || args.Contains("--window-audit") || args.Any(a => a.StartsWith("--shot=", StringComparison.Ordinal));
        _noSave = Sandbox;
        Profile = Sandbox ? new OperatorProfile { Onboarded = true } : LoadProfile();
        StationTheme.BaseSize = Profile.Settings.FontSize;
        Theme = StationTheme.Build();
        _backdrop = new Backdrop { Animated = !Profile.Settings.ReducedMotion };
        AddChild(_backdrop);
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _layer = new Control();
        AddChild(_layer);
        _layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _toast = Text("", Small, Accent, wrap: false);
        _toast.Visible = false;
        AddChild(_toast);
        _toast.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _toast.Position = new Vector2(-24, -36);
        StationAudio.Attach(this, Profile.Settings);

        if (args.Contains("--station-selftest")) { SelfTest(); return; }
        if (args.Contains("--window-audit")) { WindowAudit(); return; }
        var shot = args.FirstOrDefault(a => a.StartsWith("--shot=", StringComparison.Ordinal));
        if (shot is not null) { Screenshot(shot["--shot=".Length..], args.FirstOrDefault(a => a.StartsWith("--scene=", StringComparison.Ordinal))?["--scene=".Length..] ?? "hub"); return; }
        if (args.Contains("--station-hub")) { ShowHub(); }
        else if (args.Contains("--station-mission")) { Profile.Onboarded = true; StartMission(NightShiftMission.Instance, args.Contains("--recrue") ? GuidanceLevel.Recrue : Profile.Guidance, 20261219); }
        else Show(new BootScreen(this));
        GD.Print("GHOST_STATION_READY");
    }

    public override void _Process(double delta)
    {
        StationAudio.Pump();
        // Like a real workstation, the session locks after a while without input. Missions are saved first.
        var minutes = Profile.Settings.LockAfterMinutes;
        if (minutes > 0 && DesktopAlive && _lock is null && !Sandbox && (_idle += delta) > minutes * 60) Lock();
        if (_toast.Visible && (_toastTime -= delta) <= 0) _toast.Visible = false;
    }

    private double _idle;
    private SessionScreen? _lock;

    public override void _Input(InputEvent e)
    {
        if (e is InputEventKey or InputEventMouseButton) _idle = 0;
    }

    /// <summary>Locks the session: the desktop stays as it is behind the lock screen.</summary>
    public void Lock()
    {
        if (_lock is not null) return;
        foreach (var app in _apps.Values) if (app is Workstation ws && IsInstanceValid(ws)) ws.Pause();
        Save();
        _lock = new SessionScreen(this, locked: true, Unlock);
        AddChild(_lock);
        _lock.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        StationAudio.Play(Cue.Open);
    }

    public bool Locked => _lock is not null;

    private void Unlock()
    {
        _lock?.QueueFree();
        _lock = null;
        _idle = 0;
    }

    /// <summary>Restarts the station: everything is saved, then the firmware and the boot log run again.</summary>
    public void Restart()
    {
        foreach (var app in _apps.Values) if (app is Workstation ws && IsInstanceValid(ws)) ws.Pause();
        if (_screen is Workstation current) current.Pause();
        Save();
        Unlock();
        CloseOverlay();
        _desktopSession.Clear();
        Show(new BootScreen(this));
    }

    /// <summary>Saves everything and quits, after a short shutdown screen.</summary>
    public async void ShutDown()
    {
        foreach (var app in _apps.Values) if (app is Workstation ws && IsInstanceValid(ws)) ws.Pause();
        if (_screen is Workstation current) current.Pause();
        Save();
        Unlock();
        CloseOverlay();
        var off = new ColorRect { Color = new Color(0.01f, 0.015f, 0.025f) };
        AddChild(off);
        off.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        off.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var col = new VBoxContainer();
        center.AddChild(col);
        foreach (var line in new[] { "Enregistrement de ta progression… fait.", "Arrêt des services…", "GHOST/OS s'éteint. À bientôt, opérateur." })
            col.AddChild(Text(line, Body, Muted, wrap: false));
        StationAudio.Play(Cue.Confirm);
        if (Sandbox) return;
        await ToSignal(GetTree().CreateTimer(1.4), SceneTreeTimer.SignalName.Timeout);
        GetTree().Quit();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;
        if (key.CtrlPressed && key.Keycode is Key.Equal or Key.Plus or Key.KpAdd) { ChangeFontSize(+1); AcceptEvent(); }
        else if (key.CtrlPressed && key.Keycode is Key.Minus or Key.KpSubtract) { ChangeFontSize(-1); AcceptEvent(); }
        else if (key.Keycode == Key.Escape && _overlay is not null) { CloseOverlay(); AcceptEvent(); }
    }

    // ---------- navigation ----------

    /// <summary>The desktop is on screen: applications then open in its windows, like programs on a computer.</summary>
    public bool Windowed => DesktopAlive;

    private bool DesktopAlive => _desktop is not null && IsInstanceValid(_desktop) && _screen == _desktop;

    /// <summary>What the player is looking at: the focused application window on the desktop, else the full screen.</summary>
    public Control? Current => DesktopAlive && _desktop!.Call("focused_app").AsGodotObject() is Control app ? app : _screen;

    private readonly Dictionary<string, Control> _apps = new(StringComparer.Ordinal);

    public void Show(Control screen)
    {
        if (DesktopAlive && screen is not BootScreen)
        {
            var (key, title, glyph) = AppIdentity(screen);
            _apps[key] = screen;
            _desktop!.Call("open_app", key, title, glyph, screen);
            RefreshDesktop();
            return;
        }
        _screen?.QueueFree();
        _desktop = null;
        _apps.Clear();
        _screen = screen;
        _layer.AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!Profile.Settings.ReducedMotion)
        {
            screen.Modulate = new Color(1, 1, 1, 0);
            CreateTween().TweenProperty(screen, "modulate:a", 1f, 0.25f);
        }
    }

    /// <summary>Window key, title and icon of a station screen opened on the desktop.</summary>
    private static (string Key, string Title, string Glyph) AppIdentity(Control screen) => screen switch
    {
        Workstation w => ("mission", $"Poste d'analyse · {w.Code}", "Terminal"),
        HubScreen => ("ops", "Missions", "Missions"),
        ReplayScreen => ("ops", "Miroir", "Enquête"),
        RulesScreen => ("ops", "Règles de détection", "Alertes"),
        BoardScreen => ("ops", "Tableau d'enquête", "Enquête"),
        LabScreen => ("ops", "Labo libre", "Terminal"),
        NightWatchScreen => ("ops", "Garde de nuit", "Alertes"),
        HuntScreen => ("ops", "Chasse", "Enquête"),
        CardScreen => ("ops", "Carte d'opérateur", "Fichiers"),
        _ => ("ops", "Centre d'opérations", "Missions"),
    };

    /// <summary>Back to the desktop: closes the focused application window, or builds the desktop when it is not on screen.</summary>
    public void ShowDesktop()
    {
        if (DesktopAlive)
        {
            _desktop!.Call("close_focused_app");
            RefreshDesktop();
            return;
        }
        CreateDesktop();
    }

    private Godot.Collections.Dictionary DesktopState()
    {
        if (FinaleActive)
            return new Godot.Collections.Dictionary
            {
                ["done"] = false, ["unlocked"] = true, ["active"] = false, ["finale"] = true,
                ["objective"] = "Ton propre poste est visé : ouvre le Terminal, tape « enquete », puis prouve et neutralise.",
                ["tint"] = Color.FromHtml(SystemProgress.CurrentAmbience(Profile).Tint),
                ["background"] = SettingsView.BackgroundPath(SystemProgress.CurrentBackground(Profile).Id),
                ["user"] = string.IsNullOrEmpty(Profile.Callsign) ? "Opérateur" : Profile.Callsign,
                ["version"] = Profile.OsVersion,
                ["mission"] = new Godot.Collections.Dictionary
                {
                    ["code"] = "NULL", ["title"] = "Dernière garde", ["client"] = "GHOST", ["site"] = "poste-" + Home.User,
                    ["severity"] = "critique", ["alert"] = "Sorties bloquées répétées depuis ton propre poste",
                },
            };
        var (_, blueprint) = DesktopMission();
        return new Godot.Collections.Dictionary
        {
            ["finale"] = false,
            ["done"] = Profile.Active is null && NextMission() is null,
            ["unlocked"] = Profile.Completed("OP-01"),
            ["active"] = Profile.Active is not null,
            ["objective"] = NextStep(),
            ["tint"] = Color.FromHtml(SystemProgress.CurrentAmbience(Profile).Tint),
            ["background"] = SettingsView.BackgroundPath(SystemProgress.CurrentBackground(Profile).Id),
            ["user"] = string.IsNullOrEmpty(Profile.Callsign) ? "Opérateur" : Profile.Callsign,
            ["version"] = Profile.OsVersion,
            ["mission"] = new Godot.Collections.Dictionary
            {
                ["code"] = blueprint.Code, ["title"] = blueprint.Title, ["client"] = blueprint.Client,
                ["site"] = Site(blueprint), ["severity"] = blueprint.Alert.Severity, ["alert"] = blueprint.Alert.Title,
            },
        };
    }

    /// <summary>The desktop follows the profile after a mission, a pause or a setting.</summary>
    internal void RefreshDesktop()
    {
        if (!DesktopAlive) return;
        _desktop!.Call("refresh", DesktopState());
        CallDeferred(MethodName.CheckProgress);
    }

    private void CreateDesktop()
    {
        var desktop = GD.Load<PackedScene>("res://Station/Desktop/Desktop.tscn").Instantiate<Control>();
        desktop.Set("session", _desktopSession);
        foreach (var (k, v) in DesktopState()) desktop.Set(k.AsString(), v);
        desktop.Set("level", Profile.Guidance.Label());
        desktop.Set("muted", Profile.Settings.Muted);
        desktop.Set("px", Profile.Settings.FontSize);
        desktop.Set("calm", Profile.Settings.ReducedMotion);
        desktop.Set("user", string.IsNullOrEmpty(Profile.Callsign) ? "Opérateur" : Profile.Callsign);
        desktop.Set("factory", Callable.From<string, Control?>(Tool));
        desktop.Connect("requested", Callable.From<string>(route =>
        {
            if (_screen != desktop || _overlay is not null) return;
            switch (route)
            {
                case "continue" when Profile.Active is not null && _desktop!.Call("has_app", "mission").AsBool():
                    _desktop.Call("_raise", "mission");
                    break;
                case "closed:mission" or "closed:ops":
                    // A closed mission window is a pause: the checkpoint is saved, the desktop shows where things stand.
                    if (_apps.Remove(route[7..], out var closed) && closed is Workstation ws && IsInstanceValid(ws)) ws.Pause();
                    RefreshDesktop();
                    break;
                case "continue":
                    if (Profile.Active is not null) ResumeMission();
                    else if (NextMission() is { } next) StartMission(next, Profile.Guidance);
                    else ShowHub();
                    break;
                case "missions": ShowHub(); break;
                case "board" when Profile.Completed("OP-01"): Show(new BoardScreen(this, ShowDesktop)); break;
                case "rules" when Profile.Completed("OP-01"): Show(new RulesScreen(this, ShowDesktop)); break;
                case "lab" when Profile.Completed("OP-01"): OpenLab(); break;
                case "settings": OpenSettingsWindow(); break;
                case "wallpaper": OpenSettingsWindow("Personnalisation"); break;
                case "lock": Lock(); break;
                case "restart": Restart(); break;
                case "shutdown": ShutDown(); break;
                case "sound":
                    Profile.Settings.Muted = !Profile.Settings.Muted;
                    StationAudio.Apply(Profile.Settings);
                    Save();
                    break;
            }
        }));
        Show(desktop);
        _desktop = desktop;
        SetDesktopInput();
        CallDeferred(MethodName.CheckProgress);
    }

    private HomeStation? _home;
    private readonly DateTime _bootedAt = DateTime.Now;

    /// <summary>The operator's own machine (terminal, journal, processes), rebuilt when the callsign changes.</summary>
    public HomeStation Home
    {
        get
        {
            var user = OperatorCard.CleanCallsign(Profile.Callsign).ToLowerInvariant();
            if (_home is null || _home.User != (user.Length >= 2 ? user.Replace('_', '-') : "operateur"))
            {
                _home = new HomeStation(Profile.Callsign, Profile.Missions.Where(m => m.Value.Completions > 0).Select(m => m.Key).ToArray(), _bootedAt, Finale);
                _home.Route += route => CallDeferred(MethodName.OpenRoute, route);
                _home.Discovered += found =>
                {
                    if (Profile.Discoveries.Contains(found)) return;
                    Profile.Discoveries.Add(found);
                    Save();
                    CallDeferred(MethodName.CheckProgress);
                };
            }
            _home.Version = Profile.OsVersion;
            return _home;
        }
    }

    /// <summary>Installs the system updates and records the achievements the profile now deserves, with notifications.</summary>
    private void CheckProgress()
    {
        if (Profile.Active is null && Finale.Begin())
        {
            Save();
            _home = null;
            Notify("Alerte critique · ton propre poste", "Sorties bloquées répétées depuis poste-" + Home.User + ". Ouvre le Terminal et tape « enquete ».", "Alertes");
            StationAudio.Play(Cue.Alert);
            if (DesktopAlive) _desktop!.Call("refresh", DesktopState());
        }
        var updates = SystemProgress.Install(Profile);
        var earned = SystemProgress.Award(Profile, DateTime.Now);
        if (updates.Count == 0 && earned.Count == 0) return;
        Save();
        if (_home is not null) _home.Version = Profile.OsVersion;
        foreach (var u in updates.Where(u => u.Version != SystemProgress.BaseVersion))
            Notify($"Mise à jour installée · GHOST/OS {u.Version} « {u.Title} »", string.Join(" ", u.Notes), "logo");
        foreach (var a in earned) Notify("Succès débloqué · " + a.Title, a.Description, "target");
        if (DesktopAlive) _desktop!.Call("refresh", DesktopState());
    }

    /// <summary>Content of a desktop tool window: the real terminal, the notepad, the task manager, the browser.</summary>
    private Control? Tool(string key)
    {
        switch (key)
        {
            case "Terminal":
                // Through Home each time: the machine is rebuilt when the finale begins, the open terminal follows it.
                var terminal = new TerminalView(t => Home.Execute(t),
                    t => Ghost.Core.Shell.ShellCompletion.Complete(t, Home.CommandNames, Home.VisiblePaths(), Home.WorkingDirectory),
                    () => Home.Prompt());
                terminal.Print($"GHOST/OS {Profile.OsVersion} · ghsh 1.4 · tape « aide » ou « cat LISEZMOI.txt ». Ce terminal est simulé : rien ne sort du poste.", Faint);
                return terminal;
            case "Bloc-notes": return new NotepadView(this);
            case "Paramètres": return new SettingsView(this);
            case "Cours": return new CoursesView(this);
            case "Fichiers": return new EvidenceExplorerView(this, CurrentCase());
            case "SIEM": return new SiemView(CurrentCase());
            case "Réseau": return new CaptureView(CurrentCase());
            case "Tâches": return new TaskManagerView(() => Home);
            case "Intranet": return new BrowserView(this);
            default: return null;
        }
    }

    private const ulong TrainingSeed = 424242;

    /// <summary>The evidence the investigation tools show: the mission in progress, else the last case closed.</summary>
    public CaseFiles? CurrentCase()
    {
        if (MissionRun.TryRestore(Profile.Active, out var run) && run is not null)
            return new CaseFiles(run.Blueprint.Code, run.Blueprint.Title, run.Blueprint.Scenario.Files);
        var last = MissionCatalog.All.LastOrDefault(d => Profile.Completed(d.Id));
        if (last is null)
        {
            // Before the first mission the tools are not empty: a training case with other addresses and accounts than the real night.
            var sample = NightShiftMission.Instance.Build(TrainingSeed);
            return new CaseFiles("ENTR", "Dossier d'entraînement", sample.Scenario.Files);
        }
        var seed = Profile.Missions.TryGetValue(last.Id, out var record) && record.LastSeed > 0 ? record.LastSeed : 1UL;
        var blueprint = last.Build(seed);
        return new CaseFiles(blueprint.Code, blueprint.Title, blueprint.Scenario.Files);
    }

    private NullFinale? _finale;
    public NullFinale Finale
    {
        get
        {
            if (_finale is null)
            {
                _finale = new NullFinale(Profile);
                _finale.Progress += step =>
                {
                    Save();
                    if (_finale.Done)
                    {
                        CallDeferred(MethodName.Notify, "Echo", "Incident clos. Tu as défendu ton propre poste sans jamais répondre à l'intrus. C'est exactement ce qu'on attendait de toi.", "Echo");
                        CallDeferred(MethodName.CheckProgress);
                    }
                };
            }
            return _finale;
        }
    }

    private bool FinaleActive => Finale.Active && Profile.Active is null;

    /// <summary>Opens the Paramètres application on the desktop (a section, if given); elsewhere the settings panel.</summary>
    public void OpenSettingsWindow(string? section = null)
    {
        if (!DesktopAlive) { OpenSettings(); return; }
        _desktop!.Call("open_window", "Paramètres");
        if (section is not null && _desktop.Get("windows").AsGodotDictionary()["Paramètres"].AsGodotObject() is Node w && w.Get("content").AsGodotObject() is SettingsView view)
            view.Open(section);
    }

    /// <summary>Puts a course's command on the desktop terminal's line, ready to run.</summary>
    public void TryInTerminal(string command)
    {
        if (!DesktopAlive) return;
        _desktop!.Call("open_window", "Terminal");
        if (_desktop.Get("windows").AsGodotDictionary()["Terminal"].AsGodotObject() is Node w && w.Get("content").AsGodotObject() is TerminalView term)
            term.Paste(command);
    }

    /// <summary>Achievements and updates after something the player did in a window (a quiz, a note).</summary>
    public void CheckProgressNow() => CheckProgress();

    /// <summary>Opens what a shell shortcut asked for (mission, missions, mail, notes, tasks, browser).</summary>
    private void OpenRoute(string route)
    {
        if (!DesktopAlive) return;
        switch (route)
        {
            case "continue": _desktop!.Call("_continue"); break;
            case "siem": _desktop!.Call("open_window", "SIEM"); break;
            case "courses": _desktop!.Call("open_window", "Cours"); break;
            case "network": _desktop!.Call("open_window", "Réseau"); break;
            case "missions": ShowHub(); break;
            case "mail": _desktop!.Call("open_window", "Messagerie"); break;
            case "notes": _desktop!.Call("open_window", "Bloc-notes"); break;
            case "tasks": _desktop!.Call("open_window", "Tâches"); break;
            case "browser": _desktop!.Call("open_window", "Intranet"); break;
        }
    }

    /// <summary>The first mission offered and not yet completed, in catalog order (null when all are done).</summary>
    private IMissionDefinition? NextMission() =>
        MissionCatalog.All.FirstOrDefault(d => d.Requires.All(Profile.Completed) && !Profile.Completed(d.Id));

    /// <summary>The mission the desktop talks about: the one in progress, else the next one, else the last completed.</summary>
    private (IMissionDefinition Definition, MissionBlueprint Blueprint) DesktopMission()
    {
        if (MissionRun.TryRestore(Profile.Active, out var run) && run is not null
            && MissionCatalog.TryGet(run.Blueprint.Id, out var current)) return (current!, run.Blueprint);
        if (NextMission() is { } next) return (next, next.Build(1));
        var last = MissionCatalog.All.LastOrDefault(d => Profile.Completed(d.Id)) ?? NightShiftMission.Instance;
        var seed = Profile.Missions.TryGetValue(last.Id, out var record) && record.LastSeed != 0 ? record.LastSeed : 1;
        return (last, last.Build(seed));
    }

    /// <summary>The machine named in the alert (kivu-gw, lumen-mx...), else the client's first word.</summary>
    private static string Site(MissionBlueprint blueprint)
    {
        var host = System.Text.RegularExpressions.Regex.Match(blueprint.Alert.Title + " " + blueprint.Alert.Detail, @"\b[a-z0-9]+-[a-z0-9]+\b");
        return host.Success ? host.Value : blueprint.Client.Split(' ')[0].ToLowerInvariant();
    }

    /// <summary>The sentence of the desktop banner: the current question when a mission is paused, else what to open next.</summary>
    private string NextStep()
    {
        if (MissionRun.TryRestore(Profile.Active, out var run) && run is not null)
        {
            var code = run.Blueprint.Code;
            var next = run.Operation.Objectives().FirstOrDefault(o => !o.Solved);
            return run.Stage switch
            {
                MissionStage.Alerte or MissionStage.Contrat => $"Reprends {code} : lis le mandat et accepte le contrat.",
                MissionStage.Enquete when next is not null => $"{code} · question {next.Id} : {next.Prompt}",
                MissionStage.Action => $"{code} : applique les mesures de confinement autorisées.",
                MissionStage.Rapport => $"{code} : prends ta décision et envoie ton rapport d'incident.",
                _ => $"Reprends {code} là où tu t'es arrêté."
            };
        }
        if (NextMission() is { } upcoming)
        {
            var blueprint = upcoming.Build(1);
            return $"Ouvre l'alerte {blueprint.Code} · {blueprint.Client}, puis lis le mandat avant d'enquêter.";
        }
        return "Toutes les opérations sont traitées : prends une Garde de nuit, pars en Chasse ou rejoue en Expert.";
    }

    private void SetDesktopInput()
    {
        _desktop?.SetProcessInput(_overlay is null);
        _desktop?.SetProcessUnhandledKeyInput(_overlay is null);
    }


    public void ShowHub()
    {
        var earned = Certifications.Award(Profile, DateTime.Now);
        if (earned.Count > 0)
        {
            Save();
            StationAudio.Play(Cue.Confirm);
        }
        Show(new HubScreen(this));
        if (earned.Count > 0) Notify("Certification obtenue", string.Join(", ", earned.Select(c => $"{c.Code} {c.Name}")), "Missions");
    }

    public void StartMission(IMissionDefinition definition, GuidanceLevel guidance, ulong? seed = null)
    {
        var run = new MissionRun(definition, seed ?? (ulong)DateTime.UtcNow.Ticks, guidance);
        Profile.Active = run.Checkpoint();
        Save();
        Listen(run);
        Show(new Workstation(this, run));
    }

    public void ResumeMission()
    {
        if (MissionRun.TryRestore(Profile.Active, out var run)) { Listen(run!); Show(new Workstation(this, run!)); }
        else { Profile.Active = null; Save(); ShowHub(); }
    }

    /// <summary>Team chat during a mission: each stage brings the team's messages as desktop notifications.</summary>
    private void Listen(MissionRun run)
    {
        run.StageChanged += stage =>
        {
            if (!DesktopAlive) return;
            foreach (var message in run.Blueprint.Story.Where(m => m.Stage == stage))
            {
                var from = message.From.Length > 1 ? message.From[..1] + message.From[1..].ToLowerInvariant() : message.From;
                CallDeferred(MethodName.Notify, from + " · " + run.Blueprint.Code, message.Text, from);
            }
        };
    }

    public void OpenLab() => Show(new LabScreen(this));

    public void OpenOverlay(Control overlay)
    {
        CloseOverlay();
        var shade = new ColorRect { Color = new Color(Abyss, 0.82f) };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        shade.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.AddChild(overlay);
        _overlay = shade;
        SetDesktopInput();
        StationAudio.Play(Cue.Open);
    }

    public void CloseOverlay()
    {
        if (_overlay is null) return;
        _overlay.QueueFree();
        _overlay = null;
        SetDesktopInput();
        _desktop?.Call("sync_settings", Profile.Guidance.Label(), Profile.Settings.Muted);
    }

    public void OpenSettings(Action? changed = null) => OpenOverlay(new SettingsPanel(this, changed));

    /// <summary>A desktop notification when the desktop is on screen, else the small toast.</summary>
    public void Notify(string title, string body, string glyph = "")
    {
        if (DesktopAlive) _desktop!.Call("notify", title, body, glyph, 6.0);
        else Toast(body.Length > 0 ? $"{title} : {body}" : title);
    }

    public void Toast(string text)
    {
        _toast.Text = text;
        _toast.Visible = true;
        _toast.ResetSize();
        _toast.Position = new Vector2(Size.X - _toast.Size.X - 24, Size.Y - 34);
        _toastTime = 2.5;
    }

    // ---------- settings ----------

    public void ChangeFontSize(int delta)
    {
        Profile.Settings.FontSize = Math.Clamp(Profile.Settings.FontSize + delta, 14, 24);
        ApplyTheme();
        if (DesktopAlive && _apps.Count == 0) CreateDesktop();
        Save();
        Toast($"Taille du texte : {Profile.Settings.FontSize}");
    }

    public void ApplyTheme()
    {
        StationTheme.BaseSize = Profile.Settings.FontSize;
        Theme = StationTheme.Build();
        _backdrop.Animated = !Profile.Settings.ReducedMotion;
        _backdrop.QueueRedraw();
        if (Current is IRefreshable refreshable) refreshable.Rebuild();
    }

    // ---------- persistence ----------

    private static OperatorProfile LoadProfile()
    {
        if (!Godot.FileAccess.FileExists(ProfilePath)) return new OperatorProfile();
        using var file = Godot.FileAccess.Open(ProfilePath, Godot.FileAccess.ModeFlags.Read);
        if (file is null || file.GetLength() > OperatorProfile.MaxBytes) return new OperatorProfile();
        return OperatorProfile.Deserialize(file.GetAsText());
    }

    private bool _noSave;

    public void Save()
    {
        if (_noSave || Sandbox) return;
        var json = Profile.Serialize();
        var temp = ProfilePath + ".tmp";
        using (var file = Godot.FileAccess.Open(temp, Godot.FileAccess.ModeFlags.Write))
        {
            if (file is null) { Toast("Sauvegarde impossible : le profil reste en mémoire."); return; }
            file.StoreString(json);
        }
        var dir = DirAccess.Open("user://");
        if (dir is null || dir.Rename(temp.Replace("user://", ""), ProfilePath.Replace("user://", "")) != Error.Ok)
            Toast("Sauvegarde impossible : le profil reste en mémoire.");
    }

    public void ResetProfile()
    {
        if (Sandbox) return;
        _desktopSession.Clear();
        var settings = Profile.Settings;
        Profile = new OperatorProfile { Settings = settings };
        Save();
        CloseOverlay();
        Show(new BootScreen(this));
    }

    /// <summary>Renders one screen in a given state to a PNG (used to review the UI without playing).</summary>
    private async void Screenshot(string path, string scene)
    {
        Profile = new OperatorProfile { Onboarded = true, Guidance = scene.Contains("recrue") ? GuidanceLevel.Recrue : GuidanceLevel.Operateur };
        if (scene is "hub-all" or "card")
        {
            Profile.Callsign = "KERA-7";
            Profile.NightWatchBest = 1360;
            Profile.Skills["def.T1110.001"] = new SkillRecord { Level = SkillLevel.Maitrisee };
            Profile.Skills["def.T1078"] = new SkillRecord { Level = SkillLevel.Pratiquee };
            foreach (var d in MissionCatalog.All) { Profile.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1, BestScore = 1500, BestGrade = "A", LastSeed = 3 }; Profile.Board.Add(d.Id); }
            foreach (var dl in Dilemmas.All) Profile.Choices[dl.Id] = dl.Options[dl.MissionId == "OP-02" ? 2 : 0].Id;
            Certifications.Award(Profile, new DateTime(2026, 12, 20));
            if (scene is "hub-all") scene = "hub";
        }
        if (scene.StartsWith("hub-done") || scene is "rules" or "board" or "lab" or "alert-rules")
        {
            Profile.Missions["OP-01"] = new MissionRecord { Runs = 1, Completions = 1, BestScore = 1420, BestGrade = "A" };
            Profile.Board.Add("OP-01");
            if (DetectionRule.TryParse("title: Force brute SSH\nkeywords: Failed password\nthreshold: 20", out var rule, out _)) Profile.Rules.Add(rule);
        }
        IMissionDefinition definition = NightShiftMission.Instance;
        if (System.Text.RegularExpressions.Regex.Match(scene, "^op(0[1-8])-(.+)$") is { Success: true } m && MissionCatalog.TryGet("OP-" + m.Groups[1].Value, out var picked))
        {
            definition = picked!;
            scene = m.Groups[2].Value;
            foreach (var d in MissionCatalog.All.TakeWhile(d => d.Id != definition.Id))
                Profile.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1, BestScore = 1300, BestGrade = "A" };
        }
        var run = new MissionRun(definition, 20261219, Profile.Guidance);
        var f = run.Blueprint.Scenario.Facts;
        var first = run.Blueprint.Actions[0];
        if (scene is "boot-choix" or "boot-retour" or "login" || scene.StartsWith("install-"))
        {
            Profile.Onboarded = scene is "boot-retour" or "login";
            Profile.Callsign = "KERA-7";
            var boot = new BootScreen(this);
            Show(boot);
            boot.Finish();
            if (!Profile.Onboarded) boot.ShowStep(scene == "boot-choix" ? 4 : scene[^1] - '0');
        }
        else if (scene is "desktop-terminal" or "desktop-outils")
        {
            Profile.Callsign = "KERA-7";
            Profile.Missions["OP-01"] = new MissionRecord { Runs = 1, Completions = 1, BestScore = 1420, BestGrade = "A" };
            Profile.Notes = "OP-01 · kivu-gw\n- 412 échecs SSH depuis 203.0.113.47\n- puis une connexion réussie : compte backup\n\nÀ creuser : nul1d (journalctl -p err), 4E 55 4C 4C ?";
            ShowDesktop();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (_desktop?.Get("windows").AsGodotDictionary()["Terminal"].AsGodotObject() is Node w && w.Get("content").AsGodotObject() is TerminalView term)
            {
                _desktop.Call("_raise", "Terminal");
                if (scene == "desktop-terminal")
                {
                    w.Call("snap", "left");
                    term.Run("ghostfetch");
                    term.Run("journalctl -p warning");
                    term.Run("ps aux | grep -v root");
                }
            }
            if (scene == "desktop-outils")
            {
                _desktop!.Call("open_window", "Intranet");
                _desktop.Call("open_window", "Bloc-notes");
                _desktop.Call("open_window", "Tâches");
                _desktop.Call("notify", "Certification obtenue", "T1 · Trieur d'alertes", "Missions", 30.0);
            }
        }
        else if (scene is "desktop-parametres" or "desktop-plein-ecran" or "desktop-alerte" or "desktop-menu")
        {
            Profile.Callsign = "KERA-7";
            if (scene == "desktop-parametres") { Profile.Settings.Background = "grille"; }
            ShowDesktop();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (scene == "desktop-parametres") OpenSettingsWindow("Personnalisation");
            if (scene == "desktop-plein-ecran")
            {
                _desktop!.Call("open_window", "Cours");
                _desktop.Call("toggle_fullscreen", "Cours");
            }
            if (scene == "desktop-alerte") _desktop!.Call("_raise", "Terminal");
            if (scene == "desktop-alerte") (_desktop!.Get("windows").AsGodotDictionary()["Terminal"].AsGodotObject() as Node)?.Call("toggle_maximize");
            if (scene == "desktop-menu")
            {
                _desktop!.Call("_desk_input", new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = true, Position = new Vector2(700, 300), GlobalPosition = new Vector2(700, 340) });
            }
        }
        else if (scene == "desktop-cours")
        {
            Profile.Callsign = "KERA-7";
            foreach (var l in Courses.All.Take(4)) Courses.Answer(Profile, l, l.Quiz.Select(q => q.Answer).ToArray());
            ShowDesktop();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            _desktop!.Call("open_window", "Cours");
            if ((_desktop.Get("windows").AsGodotDictionary()["Cours"].AsGodotObject() as Node)?.Get("content").AsGodotObject() is CoursesView courses)
                courses.Open(Courses.Get("authlog")!);
        }
        else if (scene is "desktop-siem" or "desktop-reseau" or "desktop-preuves" or "desktop-final")
        {
            Profile.Callsign = "KERA-7";
            var done = scene == "desktop-final" ? MissionCatalog.All.Count : 1;
            foreach (var d in MissionCatalog.All.Take(done)) Profile.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1, BestGrade = "A", LastSeed = 7 };
            ShowDesktop();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Node? Win(string key) => _desktop?.Get("windows").AsGodotDictionary().TryGetValue(key, out var w) == true ? w.AsGodotObject() as Node : null;
            var attacker = NightShiftMission.Instance.Build(7).Scenario.Objectives[0].Expected;
            if (scene == "desktop-siem")
            {
                _desktop!.Call("open_window", "SIEM");
                (Win("SIEM")?.Get("content").AsGodotObject() as SiemView)?.Search("process:sshd Failed");
            }
            else if (scene == "desktop-reseau")
            {
                _desktop!.Call("open_window", "Réseau");
                (Win("Réseau")?.Get("content").AsGodotObject() as CaptureView)?.Filter($"ip.addr=={attacker} && tcp.port==22");
            }
            else if (scene == "desktop-preuves") _desktop!.Call("open_window", "Fichiers");
            else
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (Win("Terminal")?.Get("content").AsGodotObject() is TerminalView term)
                {
                    _desktop!.Call("_raise", "Terminal");
                    Win("Terminal")!.Call("snap", "left");
                    term.Run("enquete");
                    term.Run("journalctl -u firewall");
                    term.Run("ps aux | grep nul1d");
                    term.Run("signaler 1 6660");
                }
            }
        }
        else if (scene == "lock")
        {
            Profile.Callsign = "KERA-7";
            ShowDesktop();
            Lock();
        }
        else if (scene.StartsWith("boot")) Show(new BootScreen(this));
        else if (scene.StartsWith("replay")) Show(new ReplayScreen(this, run.Blueprint, ShowHub, scene.Length > 6 ? scene[6] - '0' : 0));
        else if (scene == "desktop") ShowDesktop();
        else if (scene is "desktop-mission" or "desktop-ops")
        {
            ShowDesktop();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (scene == "desktop-ops") ShowHub();
            else StartMission(definition, Profile.Guidance, 20261219);
        }
        else if (scene.StartsWith("hub")) ShowHub();
        else if (scene is "rules") Show(new RulesScreen(this, ShowHub));
        else if (scene is "board") Show(new BoardScreen(this, ShowHub));
        else if (scene is "lab") Show(new LabScreen(this));
        else if (scene is "card") Show(new CardScreen(this, ShowHub));
        else if (scene.StartsWith("watch"))
        {
            var watch = new NightWatchScreen(this, 20261219);
            Show(watch);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            // Three right calls then one wrong one: the screenshot shows the streak and an explanation.
            for (var i = 0; i < 4; i++)
                watch.Judge(i < 3 ? watch.Watch.Current.Truth : Wrong(watch.Watch.Current.Truth));
            if (scene is "watch-end") while (!watch.Watch.Over) watch.Judge(Wrong(watch.Watch.Current.Truth));
        }
        else if (scene.StartsWith("hunt"))
        {
            var hunt = new HuntScreen(this, 20261219);
            Show(hunt);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            hunt.Type("ls /var/log/chasse");
            hunt.Type("submit 1 " + hunt.Session.Scenario.Objectives[0].Expected);
            hunt.Type("head -4 /var/log/chasse/proxy.log");
        }
        else
        {
            if (!scene.StartsWith("alert")) run.OpenAlert();
            if (!scene.StartsWith("alert") && scene is not "contract") run.AcceptContract();
            if (scene.StartsWith("enquete"))
            {
                run.Execute("cat brief.txt");
                if (!scene.Contains("recrue")) { run.Answer("1", run.Blueprint.Scenario.Objectives[0].Expected); run.Tick(300); }
            }
            if (scene is "action" or "report" or "debrief") foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
            if (scene is "action") run.Apply(first.Id, first.Expected);
            if (scene is "report" or "debrief")
            {
                foreach (var a in run.Blueprint.Actions.Where(a => a.RevealedBy is null)) run.Apply(a.Id, a.Expected);
                foreach (var a in run.Blueprint.Actions.Where(a => a.RevealedBy is not null)) run.Apply(a.Id, a.Expected);
            }
            if (scene is "debrief" && run.Dilemma is { } dl) run.Decide(dl.Options[0].Id);
            if (scene is "debrief") run.SubmitReport(run.Blueprint.Recommendations.Take(3).Select(c => c.Id).Append(run.Blueprint.Recommendations[^1].Id),
                run.Blueprint.Techniques.Where(c => c.Correct).Select(c => c.Id));
            var station = new Workstation(this, run);
            Show(station);
            if (scene == "journal-recrue") station.OpenJournal();
            if (scene.StartsWith("enquete")) station.CallDeferred(Workstation.MethodName.RunCommand, scene.Contains("recrue")
                ? run.Blueprint.Tutorial[Math.Min(2, run.Blueprint.Tutorial.Count - 1)].Example
                : run.Blueprint.ExpertCommands[0].Replace("<adresse>", run.Blueprint.Scenario.Objectives[0].Expected).Replace("<domaine>", run.Blueprint.Scenario.Objectives[0].Expected));
        }
        for (var i = 0; i < (scene.StartsWith("boot") ? 400 : scene == "install-5" ? 150 : 40); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print("GHOST_SHOT " + path);
        GetTree().Quit();
    }

    /// <summary>
    /// Headless check used by CI: plays OP-01 end to end through the same objects the screens use, checks keyboard
    /// completion in the terminal, and proves the player's real profile on disk was neither read nor written.
    /// </summary>
    private async void SelfTest()
    {
        var before = ProfileFingerprint();
        var failures = new List<string>();
        foreach (var returning in new[] { false, true })
        {
            Profile.Onboarded = returning;
            var boot = new BootScreen(this);
            Show(boot);
            boot.Finish();
            for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (GetViewport().GuiGetFocusOwner() is not Button focused ||
                !boot.IsAncestorOf(focused) || !focused.IsVisibleInTree() ||
                !boot.GetGlobalRect().Encloses(focused.GetGlobalRect()))
                failures.Add(returning ? "login button off screen" : "installer button off screen");
            if (returning) continue;
            // Walk the installer like a player: language, keyboard, disk, account, help level, copy, restart, login.
            for (var page = 0; page < 12 && !Profile.Onboarded; page++)
            {
                if (boot.CallsignField is { } field) { field.Text = "kera-7"; field.EmitSignal(LineEdit.SignalName.TextChanged, field.Text); }
                if (boot.Primary is not { } next || !next.IsVisibleInTree() || next.Disabled) { boot.Finish(); }
                else next.EmitSignal(BaseButton.SignalName.Pressed);
                for (var i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            if (!Profile.Onboarded || Profile.Callsign != "KERA-7" || Profile.Guidance != GuidanceLevel.Recrue)
                failures.Add($"installer did not create the account ({Profile.Callsign}, {Profile.Guidance}, {Profile.Onboarded})");
            boot.Primary?.EmitSignal(BaseButton.SignalName.Pressed);
            boot.Finish();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (boot.Primary?.Text.Contains("Ouvrir la session") != true) failures.Add("restart did not reach the login screen");
        }
        ShowDesktop();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Lock();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!Locked || !DesktopAlive) failures.Add("lock screen hid or closed the desktop");
        Unlock();
        if (Locked) failures.Add("unlock kept the lock screen");
        // The desktop terminal is the real shell of the operator's machine; tools open in windows.
        Control? Window(string key) => _desktop?.Get("windows").AsGodotDictionary().TryGetValue(key, out var w) == true
            ? w.AsGodotObject() is Node node ? node.Get("content").AsGodotObject() as Control : null : null;
        if (Window("Terminal") is TerminalView desk)
        {
            desk.Run("echo trace > piste.txt && cat piste.txt");
            if (Home.Execute("cat piste.txt").Output != "trace") failures.Add("desktop terminal did not write to the home folder");
        }
        else failures.Add("desktop terminal is not the real shell");
        foreach (var (key, type) in new[] { ("Bloc-notes", typeof(NotepadView)), ("Tâches", typeof(TaskManagerView)), ("Intranet", typeof(BrowserView)) })
        {
            _desktop?.Call("open_window", key);
            if (Window(key)?.GetType() != type) failures.Add("tool window " + key);
        }
        Home.Execute("notes");
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_desktop?.Get("focused").AsString() != "Bloc-notes") failures.Add("shell shortcut did not open the notepad");
        ShowDesktop();
        for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_desktop?.FindChild("OpenAlert", true, false) is Button openAlert && openAlert.IsVisibleInTree())
        {
            openAlert.EmitSignal(BaseButton.SignalName.Pressed);
            if (Current is not Workstation || Profile.Active is null) failures.Add("desktop alert did not open OP-01");
            ShowDesktop();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (_desktop?.FindChild("Notification", true, false) is not Control { Visible: false })
                failures.Add("duplicate desktop alert on resume");
            _desktop?.Call("_continue");
            if (Current is not Workstation) failures.Add("desktop did not resume the saved mission");
            ShowDesktop();
            if (Current is Workstation || _desktop?.Call("has_app", "mission").AsBool() != false) failures.Add("closing the mission window kept it open");
            Profile.Active = null;
        }
        else failures.Add("missing desktop alert");
        // The desktop follows the chapter: after OP-01..OP-03 it announces OP-04, and the banner names it.
        var saved = Profile.Missions.ToDictionary(p => p.Key, p => p.Value);
        foreach (var d in MissionCatalog.All.Take(3)) Profile.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1, BestGrade = "A", LastSeed = 3 };
        ShowDesktop();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var shown = _desktop?.Get("mission").AsGodotDictionary();
        if (shown is null || shown["code"].AsString() != "OP-04") failures.Add("desktop does not follow the next mission");
        if (_desktop?.FindChild("NextStepText", true, false) is not Label { Text: var step } || !step.Contains("OP-04"))
            failures.Add("next step banner does not name OP-04");
        Profile.Missions.Clear();
        foreach (var (k, v) in saved) Profile.Missions[k] = v;
        var run = new MissionRun(NightShiftMission.Instance, 7, GuidanceLevel.Recrue);
        var station = new Workstation(this, run);
        Show(station);
        run.OpenAlert(); run.AcceptContract();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        // Tab completes inside the terminal and never moves the focus away.
        var input = station.TerminalInput;
        input.GrabFocus();
        input.Text = "gr";
        input.CaretColumn = 2;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, Pressed = true });
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (input.Text != "grep ") failures.Add($"Tab completion gave '{input.Text}'");
        if (GetViewport().GuiGetFocusOwner() != input) failures.Add("Tab moved the focus out of the terminal");

        // Select an observed address, then switch back without submitting or clearing the shell.
        station.OpenJournal();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (station.FindChild("LoginJournal", true, false) is Tree tree && tree.GetRoot()?.GetFirstChild() is { } first)
        {
            first.Select(3);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (station.PendingAnswer != first.GetText(3) || run.Evidence().Count != 0)
                failures.Add("journal selection must only fill the response");
        }
        else failures.Add("missing OP-01 journal");
        station.OpenTerminal();
        if (input.Text != "grep " || !input.IsVisibleInTree()) failures.Add("terminal draft lost after consulting journal");

        if (!run.PinAnomaly(run.Blueprint.Anomaly ?? "")) failures.Add("NULL signature could not be pinned");
        foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
        run.Apply("block", run.Blueprint.Scenario.Facts["attacker"]);
        run.Apply("block-relay", run.Blueprint.Scenario.Facts["relay"]);
        run.Apply("disable", run.Blueprint.Scenario.Facts["victim"]);
        if (run.Dilemma is { } dl && !run.Decide(dl.Options[0].Id)) failures.Add("decision refused");
        run.SetReportChoice("keys", true);
        if (!MissionRun.TryRestore(run.Checkpoint(), out var resumed) || !resumed!.IsChosen("keys") || resumed.Decision != run.Decision)
            failures.Add("report draft lost on resume");
        run.SubmitReport(run.Blueprint.Recommendations.Where(c => c.Correct).Select(c => c.Id), run.Blueprint.Techniques.Where(c => c.Correct).Select(c => c.Id));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        station.Rebuild();
        ShowHub();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!Profile.Board.Contains("OP-01")) failures.Add("pinned signature missing from the board");
        // Every mission of the catalog renders at each stage.
        foreach (var definition in MissionCatalog.All)
        {
            var other = new MissionRun(definition, 11, GuidanceLevel.Recrue);
            var view = new Workstation(this, other);
            Show(view);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            other.OpenAlert(); other.AcceptContract();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            foreach (var o in other.Blueprint.Scenario.Objectives) other.Answer(o.Id, o.Expected);
            foreach (var a in other.Blueprint.Actions.OrderBy(a => a.RevealedBy is null ? 0 : 1)) other.Apply(a.Id, a.Expected);
            other.SubmitReport(Array.Empty<string>(), Array.Empty<string>());
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (other.Stage != MissionStage.Debrief) failures.Add($"{definition.Id} did not reach the debrief");
            Show(new ReplayScreen(this, other.Blueprint, ShowHub));
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        // Every R4 screen opens on the sandbox profile.
        foreach (var screen in new Control[] { new RulesScreen(this, ShowHub), new BoardScreen(this, ShowHub), new LabScreen(this) })
        {
            Show(screen);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        // Garde de nuit: a whole shift on the sandbox profile, the best score must stick.
        var shift = new NightWatchScreen(this, 7);
        Show(shift);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        for (var i = 0; i < 12 && !shift.Watch.Over; i++) shift.Judge(shift.Watch.Current.Truth);
        while (!shift.Watch.Over) shift.Judge(Wrong(shift.Watch.Current.Truth));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Profile.NightWatchBest != shift.Watch.Score || shift.Watch.Score <= 0) failures.Add("night watch best score not recorded");
        // Chasse: prove the three hypotheses through the terminal.
        var hunt = new HuntScreen(this, 7);
        Show(hunt);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        foreach (var o in hunt.Session.Scenario.Objectives) hunt.Type($"submit {o.Id} {o.Expected}");
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!hunt.Session.Completed || Profile.HuntBest <= 0) failures.Add("hunt not completed or best score not recorded");
        // Certifications: the hub awards them on the sandbox profile, the card screen shows them.
        ShowHub();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Certifications.All.Any(c => c.Eligible(Profile) && !Certifications.Has(Profile, c.Id))) failures.Add("an eligible certification was not awarded");
        Show(new CardScreen(this, ShowHub));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        ShowHub();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        // Investigation tools load the last case; the finale starts when every case is closed and ends on the desktop terminal.
        Profile.Active = null;
        ShowDesktop();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        foreach (var (key, type) in new[] { ("Fichiers", typeof(EvidenceExplorerView)), ("SIEM", typeof(SiemView)), ("Réseau", typeof(CaptureView)) })
        {
            _desktop?.Call("open_window", key);
            var content = _desktop?.Get("windows").AsGodotDictionary()[key].AsGodotObject() is Node w ? w.Get("content").AsGodotObject() : null;
            if (content?.GetType() != type) failures.Add("investigation window " + key);
        }
        if (CurrentCase() is not { Files.Count: > 0 }) failures.Add("no case for the investigation tools");
        // Course library: opens in a window, its commands land on the terminal's line.
        _desktop?.Call("open_window", "Cours");
        if ((_desktop?.Get("windows").AsGodotDictionary()["Cours"].AsGodotObject() as Node)?.Get("content").AsGodotObject() is not CoursesView)
            failures.Add("course window");
        TryInTerminal("journalctl -n 5");
        if ((_desktop?.Get("windows").AsGodotDictionary()["Terminal"].AsGodotObject() as Node)?.Get("content").AsGodotObject() is not TerminalView { Input.Text: "journalctl -n 5" })
            failures.Add("course command did not reach the terminal");
        foreach (var d in MissionCatalog.All) Profile.Missions[d.Id] = new MissionRecord { Runs = 1, Completions = 1, BestGrade = "A", LastSeed = 3 };
        CheckProgress();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!Finale.Active || _desktop?.Get("finale").AsBool() != true) failures.Add("finale did not start on the desktop");
        foreach (var command in new[] { "signaler 1 6660", "signaler 2 " + NullFinale.Persistence, "signaler 3 " + NullFinale.Relay, "quarantaine " + NullFinale.Persistence, "kill 6660" })
            Home.Execute(command);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!Finale.Done || !Profile.Achievements.ContainsKey("derniere-garde")) failures.Add("finale did not close");
        if (ProfileFingerprint() != before) failures.Add("the real profile on disk changed");
        foreach (var f in failures) GD.PrintErr("GHOST_STATION_SELFTEST_FAILURE " + f);
        var outcome = run.Outcome();
        GD.Print(failures.Count == 0 ? $"GHOST_STATION_SELFTEST {outcome.Grade} {outcome.Total}/{outcome.Max}" : "GHOST_STATION_SELFTEST FAILED");
        GetTree().Quit(failures.Count == 0 ? 0 : 1);
    }

    private static Verdict Wrong(Verdict v) => v == Verdict.Escalader ? Verdict.Clore : Verdict.Escalader;

    private static string ProfileFingerprint() =>
        Godot.FileAccess.FileExists(ProfilePath) ? Godot.FileAccess.GetMd5(ProfilePath) + Godot.FileAccess.GetModifiedTime(ProfilePath) : "absent";
}

/// <summary>A screen that can rebuild itself after a theme change.</summary>
public interface IRefreshable
{
    void Rebuild();
}
