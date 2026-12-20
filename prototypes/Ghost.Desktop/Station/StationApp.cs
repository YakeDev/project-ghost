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
        Sandbox = args.Contains("--station-selftest") || args.Any(a => a.StartsWith("--shot=", StringComparison.Ordinal));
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
        if (_toast.Visible && (_toastTime -= delta) <= 0) _toast.Visible = false;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;
        if (key.CtrlPressed && key.Keycode is Key.Equal or Key.Plus or Key.KpAdd) { ChangeFontSize(+1); AcceptEvent(); }
        else if (key.CtrlPressed && key.Keycode is Key.Minus or Key.KpSubtract) { ChangeFontSize(-1); AcceptEvent(); }
        else if (key.Keycode == Key.Escape && _overlay is not null) { CloseOverlay(); AcceptEvent(); }
    }

    // ---------- navigation ----------

    public void Show(Control screen)
    {
        _screen?.QueueFree();
        _desktop = null;
        _screen = screen;
        _layer.AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!Profile.Settings.ReducedMotion)
        {
            screen.Modulate = new Color(1, 1, 1, 0);
            CreateTween().TweenProperty(screen, "modulate:a", 1f, 0.25f);
        }
    }

    public void ShowDesktop()
    {
        var desktop = GD.Load<PackedScene>("res://Station/Desktop/Desktop.tscn").Instantiate<Control>();
        desktop.Set("session", _desktopSession);
        desktop.Set("done", Profile.Completed("OP-01"));
        desktop.Set("active", Profile.Active is not null);
        desktop.Set("level", Profile.Guidance.Label());
        desktop.Set("muted", Profile.Settings.Muted);
        desktop.Set("px", Profile.Settings.FontSize);
        desktop.Set("objective", NextStep());
        desktop.Set("calm", Profile.Settings.ReducedMotion);
        desktop.Connect("requested", Callable.From<string>(route =>
        {
            if (_screen != desktop || _overlay is not null) return;
            switch (route)
            {
                case "continue":
                    if (Profile.Active is not null) ResumeMission();
                    else if (!Profile.Completed("OP-01")) StartMission(NightShiftMission.Instance, Profile.Guidance);
                    else ShowHub();
                    break;
                case "missions": ShowHub(); break;
                case "board" when Profile.Completed("OP-01"): Show(new BoardScreen(this, ShowDesktop)); break;
                case "rules" when Profile.Completed("OP-01"): Show(new RulesScreen(this, ShowDesktop)); break;
                case "lab" when Profile.Completed("OP-01"): OpenLab(); break;
                case "settings": OpenSettings(); break;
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
    }

    /// <summary>The sentence of the desktop banner: the current question when a mission is paused, else what to open next.</summary>
    private string NextStep()
    {
        if (MissionRun.TryRestore(Profile.Active, out var run) && run is not null)
        {
            var next = run.Operation.Objectives().FirstOrDefault(o => !o.Solved);
            return run.Stage switch
            {
                MissionStage.Alerte or MissionStage.Contrat => "Reprends OP-01 : lis le mandat et accepte le contrat.",
                MissionStage.Enquete when next is not null => $"OP-01 · question {next.Id} : {next.Prompt}",
                MissionStage.Action => "OP-01 : applique les mesures de confinement autorisées.",
                MissionStage.Rapport => "OP-01 : termine et envoie ton rapport d'incident.",
                _ => "Reprends OP-01 là où tu t'es arrêté."
            };
        }
        return Profile.Completed("OP-01")
            ? "Revois l'incident dans le Miroir, puis rejoue OP-01 en Expert pour maîtriser ses compétences."
            : "Ouvre l'alerte de Kivu Systems, puis lis le mandat avant d'enquêter.";
    }

    private void SetDesktopInput()
    {
        _desktop?.SetProcessInput(_overlay is null);
        _desktop?.SetProcessUnhandledKeyInput(_overlay is null);
    }

    public void ShowHub() => Show(new HubScreen(this));

    public void StartMission(IMissionDefinition definition, GuidanceLevel guidance, ulong? seed = null)
    {
        var run = new MissionRun(definition, seed ?? (ulong)DateTime.UtcNow.Ticks, guidance);
        Profile.Active = run.Checkpoint();
        Save();
        Show(new Workstation(this, run));
    }

    public void ResumeMission()
    {
        if (MissionRun.TryRestore(Profile.Active, out var run)) Show(new Workstation(this, run!));
        else { Profile.Active = null; Save(); ShowHub(); }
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
        if (_desktop is not null) ShowDesktop();
        Save();
        Toast($"Taille du texte : {Profile.Settings.FontSize}");
    }

    public void ApplyTheme()
    {
        StationTheme.BaseSize = Profile.Settings.FontSize;
        Theme = StationTheme.Build();
        _backdrop.Animated = !Profile.Settings.ReducedMotion;
        _backdrop.QueueRedraw();
        if (_screen is IRefreshable refreshable) refreshable.Rebuild();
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
        if (scene.StartsWith("hub-done") || scene is "rules" or "board" or "lab" or "alert-rules")
        {
            Profile.Missions["OP-01"] = new MissionRecord { Runs = 1, Completions = 1, BestScore = 1420, BestGrade = "A" };
            Profile.Board.Add("OP-01");
            if (DetectionRule.TryParse("title: Force brute SSH\nkeywords: Failed password\nthreshold: 20", out var rule, out _)) Profile.Rules.Add(rule);
        }
        var run = new MissionRun(NightShiftMission.Instance, 20261219, Profile.Guidance);
        var f = run.Blueprint.Scenario.Facts;
        if (scene is "boot-choix" or "boot-retour")
        {
            Profile.Onboarded = scene == "boot-retour";
            var boot = new BootScreen(this);
            Show(boot);
            boot.Finish();
        }
        else if (scene.StartsWith("boot")) Show(new BootScreen(this));
        else if (scene.StartsWith("replay")) Show(new ReplayScreen(this, run.Blueprint, ShowHub, scene.Length > 6 ? scene[6] - '0' : 0));
        else if (scene == "desktop") ShowDesktop();
        else if (scene.StartsWith("hub")) ShowHub();
        else if (scene is "rules") Show(new RulesScreen(this, ShowHub));
        else if (scene is "board") Show(new BoardScreen(this, ShowHub));
        else if (scene is "lab") Show(new LabScreen(this));
        else
        {
            if (!scene.StartsWith("alert")) run.OpenAlert();
            if (!scene.StartsWith("alert") && scene is not "contract") run.AcceptContract();
            if (scene.StartsWith("enquete"))
            {
                run.Execute("cat brief.txt");
                if (!scene.Contains("recrue")) { run.Answer("1", f["attacker"]); run.Tick(300); }
            }
            if (scene is "action" or "report" or "debrief") foreach (var o in run.Blueprint.Scenario.Objectives) run.Answer(o.Id, o.Expected);
            if (scene is "action") run.Apply("block", f["attacker"]);
            if (scene is "report" or "debrief") { run.Apply("block", f["attacker"]); run.Apply("block-relay", f["relay"]); run.Apply("disable", f["victim"]); }
            if (scene is "debrief") run.SubmitReport(new[] { "keys", "mfa", "reboot" }, new[] { "T1110.001", "T1078" });
            var station = new Workstation(this, run);
            Show(station);
            if (scene == "journal-recrue") station.OpenJournal();
            if (scene.StartsWith("enquete")) station.CallDeferred(Workstation.MethodName.RunCommand, scene.Contains("recrue") ? "head -n 5 /var/log/auth.log" : "grep Failed /var/log/auth.log | grep -oE 'from [0-9.]+' | sort | uniq -c | sort -rn | head -n 3");
        }
        for (var i = 0; i < (scene.StartsWith("boot") ? 400 : 40); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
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
                failures.Add(returning ? "continue button off screen" : "first guidance choice off screen");
        }
        ShowDesktop();
        for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_desktop?.FindChild("OpenAlert", true, false) is Button openAlert && openAlert.IsVisibleInTree())
        {
            openAlert.EmitSignal(BaseButton.SignalName.Pressed);
            if (_screen is not Workstation || Profile.Active is null) failures.Add("desktop alert did not open OP-01");
            ShowDesktop();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (_desktop?.FindChild("Notification", true, false) is not Control { Visible: false })
                failures.Add("duplicate desktop alert on resume");
            _desktop?.Call("_continue");
            if (_screen is not Workstation) failures.Add("desktop did not resume the saved mission");
            Profile.Active = null;
        }
        else failures.Add("missing desktop alert");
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
        run.SetReportChoice("keys", true);
        if (!MissionRun.TryRestore(run.Checkpoint(), out var resumed) || !resumed!.IsChosen("keys"))
            failures.Add("report draft lost on resume");
        run.SubmitReport(run.Blueprint.Recommendations.Where(c => c.Correct).Select(c => c.Id), run.Blueprint.Techniques.Where(c => c.Correct).Select(c => c.Id));
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        station.Rebuild();
        ShowHub();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!Profile.Board.Contains("OP-01")) failures.Add("pinned signature missing from the board");
        // Every R4 screen opens on the sandbox profile.
        foreach (var screen in new Control[] { new RulesScreen(this, ShowHub), new BoardScreen(this, ShowHub), new LabScreen(this) })
        {
            Show(screen);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        ShowHub();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (ProfileFingerprint() != before) failures.Add("the real profile on disk changed");
        foreach (var f in failures) GD.PrintErr("GHOST_STATION_SELFTEST_FAILURE " + f);
        var outcome = run.Outcome();
        GD.Print(failures.Count == 0 ? $"GHOST_STATION_SELFTEST {outcome.Grade} {outcome.Total}/{outcome.Max}" : "GHOST_STATION_SELFTEST FAILED");
        GetTree().Quit(failures.Count == 0 ? 0 : 1);
    }

    private static string ProfileFingerprint() =>
        Godot.FileAccess.FileExists(ProfilePath) ? Godot.FileAccess.GetMd5(ProfilePath) + Godot.FileAccess.GetModifiedTime(ProfilePath) : "absent";
}

/// <summary>A screen that can rebuild itself after a theme change.</summary>
public interface IRefreshable
{
    void Rebuild();
}
