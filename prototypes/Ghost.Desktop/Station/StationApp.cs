using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The GHOST workstation: boot sequence, then two places only, the hub between missions and the mission
/// workstation. Owns the operator profile, which is saved automatically after every meaningful change.
/// </summary>
public partial class StationApp : Control
{
    private const string ProfilePath = "user://ghost-operator.json";
    public OperatorProfile Profile { get; private set; } = new();
    private Control? _screen;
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
        _screen = screen;
        _layer.AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!Profile.Settings.ReducedMotion)
        {
            screen.Modulate = new Color(1, 1, 1, 0);
            CreateTween().TweenProperty(screen, "modulate:a", 1f, 0.25f);
        }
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
        if (earned.Count > 0) Toast("Certification obtenue : " + string.Join(", ", earned.Select(c => $"{c.Code} {c.Name}")));
    }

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
        StationAudio.Play(Cue.Open);
    }

    public void CloseOverlay()
    {
        _overlay?.QueueFree();
        _overlay = null;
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
        if (scene.StartsWith("boot")) Show(new BootScreen(this));
        else if (scene.StartsWith("replay")) Show(new ReplayScreen(this, run.Blueprint, ShowHub, scene.Length > 6 ? scene[6] - '0' : 0));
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
            if (scene.StartsWith("enquete")) station.CallDeferred(Workstation.MethodName.RunCommand, scene.Contains("recrue")
                ? run.Blueprint.Tutorial[Math.Min(2, run.Blueprint.Tutorial.Count - 1)].Example
                : run.Blueprint.ExpertCommands[0].Replace("<adresse>", run.Blueprint.Scenario.Objectives[0].Expected).Replace("<domaine>", run.Blueprint.Scenario.Objectives[0].Expected));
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
