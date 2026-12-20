using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>Incident report: pre-filled by the evidence; the operator picks techniques and recommendations.</summary>
public partial class ReportView : ScrollContainer
{
    private readonly MissionRun _run;
    private readonly Action _saved;

    public ReportView(MissionRun run, Action saved) { _run = run; _saved = saved; }

    public override void _Ready()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        HorizontalScrollMode = ScrollMode.Disabled;
        var (panel, body) = Section("RAPPORT", $"Rapport d'incident · {_run.Blueprint.Client}", Accent);
        panel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddChild(panel);

        Button? send = null;
        if (_run.Dilemma is { } dilemma)
        {
            body.AddChild(Caption("!", "Décision"));
            var box = new PanelContainer();
            box.AddThemeStyleboxOverride("panel", Box(Abyss, Warning, padding: 12));
            body.AddChild(box);
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 6);
            box.AddChild(v);
            v.AddChild(Text(dilemma.From, Small, dilemma.From == "NULL" ? StationTheme.Null : Warning, Bold, false));
            v.AddChild(Text(dilemma.Situation, Body, Ink));
            v.AddChild(Text("Aucun point en jeu : tu choisis ce que tu assumes. Les conséquences suivront.", Small, Muted));
            var group = new ButtonGroup();
            foreach (var option in dilemma.Options)
            {
                var choice = new CheckBox { Text = option.Label, ButtonGroup = group, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill, ButtonPressed = _run.Decision == option.Id, MouseDefaultCursorShape = CursorShape.PointingHand };
                choice.AddThemeFontSizeOverride("font_size", Body);
                var id = option.Id;
                choice.Toggled += on =>
                {
                    if (!on) return;
                    _run.Decide(id);
                    StationAudio.Play(Cue.Click);
                    _saved();
                    if (send is not null) { send.Disabled = false; send.TooltipText = ""; }
                };
                v.AddChild(choice);
            }
        }

        body.AddChild(Caption("1", "Constat (pré-rempli par tes preuves)"));
        foreach (var card in _run.Evidence())
        {
            var row = new HBoxContainer();
            body.AddChild(row);
            row.AddChild(Text("▣", Body, Accent, Bold, false));
            var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            v.AddThemeConstantOverride("separation", 0);
            row.AddChild(v);
            v.AddChild(Text($"{card.Question}  →  {card.Answer}", Body, Ink));
            if (card.Proof.Length > 0) v.AddChild(Text("source : " + card.Proof, Small, Faint));
        }
        foreach (var action in _run.Blueprint.Actions.Where(a => _run.IsApplied(a.Id)))
            body.AddChild(Text($"✓ {action.Label} : {action.Expected}", Body, Ok));

        body.AddChild(Caption("2", "Techniques MITRE ATT&CK observées"));
        body.AddChild(Text("Coche seulement ce que les preuves montrent.", Small, Muted));
        var techniques = Checks(body, _run, _run.Blueprint.Techniques, _saved);

        body.AddChild(Caption("3", "Recommandations"));
        body.AddChild(Text("Coche les mesures utiles. Une mauvaise recommandation coûte autant qu'une bonne rapporte.", Small, Muted));
        var recommendations = Checks(body, _run, _run.Blueprint.Recommendations, _saved);

        send = Button("Envoyer le rapport  ›", ButtonKind.Primary, () =>
        {
            if (_run.Dilemma is not null && _run.Decision is null) return;
            _run.SubmitReport(recommendations.Where(c => c.Box.ButtonPressed).Select(c => c.Id),
                techniques.Where(c => c.Box.ButtonPressed).Select(c => c.Id));
            _saved();
        });
        send.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        if (_run.Dilemma is not null && _run.Decision is null) { send.Disabled = true; send.TooltipText = "Prends d'abord ta décision, en haut du rapport."; }
        body.AddChild(send);
    }

    private static List<(string Id, CheckBox Box)> Checks(VBoxContainer body, MissionRun run, IReadOnlyList<ReportChoice> choices, Action saved)
    {
        var list = new List<(string, CheckBox)>();
        // Stable but not "correct first": order by text so the answer is not given by position.
        foreach (var choice in choices.OrderBy(c => c.Text, StringComparer.Ordinal))
        {
            var box = new CheckBox { Text = choice.Text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                MouseDefaultCursorShape = CursorShape.PointingHand, ButtonPressed = run.IsChosen(choice.Id) };
            box.AddThemeFontSizeOverride("font_size", Body);
            var id = choice.Id;
            box.Toggled += on => { StationAudio.Play(Cue.Click); run.SetReportChoice(id, on); saved(); };
            body.AddChild(box);
            list.Add((choice.Id, box));
        }
        return list;
    }
}

/// <summary>The debrief: grade, score, what happened minute by minute, what an expert would have typed, skills, next step.</summary>
public partial class DebriefView : ScrollContainer
{
    private readonly StationApp _app;
    private readonly MissionRun _run;
    private readonly IReadOnlyList<(SkillDefinition Skill, SkillLevel Before, SkillLevel After)> _skills;

    public DebriefView(StationApp app, MissionRun run, IReadOnlyList<(SkillDefinition, SkillLevel, SkillLevel)> skills)
    {
        _app = app; _run = run; _skills = skills;
    }

    public override void _Ready()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        HorizontalScrollMode = ScrollMode.Disabled;
        var outcome = _run.Outcome();
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 12);
        AddChild(page);

        var failed = outcome.Grade == "ÉCHEC";
        var (head, top) = Section("DÉBRIEF", $"{_run.Blueprint.Code} · {_run.Blueprint.Title}", failed ? Danger : Accent, PanelRaised);
        page.AddChild(head);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 24);
        top.AddChild(row);
        var ring = new Ring { Value = outcome.Max == 0 ? 0 : (float)outcome.Total / outcome.Max, Center = outcome.Grade, Tint = failed ? Danger : Accent,
            CustomMinimumSize = new Vector2(120, 120) };
        row.AddChild(ring);
        var summary = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(summary);
        summary.AddChild(Text(failed ? (_run.OutOfScope ? "HORS PÉRIMÈTRE" : "ACCÈS PERDU") : "MISSION RÉUSSIE", Title, failed ? Danger : Ok, Bold, false));
        summary.AddChild(Text($"{outcome.Total} / {outcome.Max} points · niveau {outcome.Guidance.Label()} · {TimeSpan.FromSeconds(outcome.ElapsedSeconds):mm\\:ss} d'incident · " +
                              $"{outcome.HintsUsed} indice(s) · {outcome.WrongAttempts} erreur(s)", Body, Muted));
        foreach (var line in outcome.Score)
        {
            var r = new HBoxContainer();
            summary.AddChild(r);
            var name = Text(line.Label, Small, Ink, wrap: false);
            name.CustomMinimumSize = new Vector2(220, 0);
            r.AddChild(name);
            var bar = new ProgressBar { MaxValue = Math.Max(1, line.Max), Value = line.Points, ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, 10), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            r.AddChild(bar);
            r.AddChild(Text($"{line.Points}/{line.Max}", Small, Muted, wrap: false));
        }

        var (timeline, tl) = Section("1", "L'incident, minute par minute");
        page.AddChild(timeline);
        foreach (var entry in _run.Blueprint.Timeline)
        {
            var r = new HBoxContainer();
            tl.AddChild(r);
            var time = Text(entry.Time == "+" ? "toi" : entry.Time, Small, Muted, Bold, false);
            time.CustomMinimumSize = new Vector2(90, 0);
            r.AddChild(time);
            r.AddChild(Text(entry.Actor switch { TimelineActor.Attaquant => "ATTAQUANT", TimelineActor.Defense => "DÉFENSE", _ => "SYSTÈME" },
                Small, entry.Actor == TimelineActor.Attaquant ? Danger : entry.Actor == TimelineActor.Defense ? Ok : Muted, Bold, false));
            r.AddChild(Text(entry.Text, Body, Ink));
        }
        if (outcome.Damage.Count + outcome.Prevented.Count > 0)
        {
            tl.AddChild(Caption("◉", "Ce que ta vitesse a changé"));
            foreach (var d in outcome.Damage) tl.AddChild(Text("✕ " + d, Body, Danger));
            foreach (var p in outcome.Prevented) tl.AddChild(Text("✓ Empêché : " + p, Body, Ok));
        }

        if (outcome.Recommendations.Count + outcome.Techniques.Count > 0)
        {
            var (report, rb) = Section("2", "Ton rapport, corrigé");
            page.AddChild(report);
            foreach (var f in outcome.Techniques.Concat(outcome.Recommendations).Where(f => f.Selected || f.Choice.Correct))
            {
                var r = new HBoxContainer();
                rb.AddChild(r);
                r.AddChild(Text(f.Right ? "✓" : "✕", Body, f.Right ? Ok : Danger, Bold, false));
                var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                v.AddThemeConstantOverride("separation", 0);
                r.AddChild(v);
                v.AddChild(Text(f.Choice.Text + (f.Selected ? "" : "  (oubliée)"), Body, Ink));
                v.AddChild(Text(f.Choice.Explanation, Small, Muted));
            }
        }

        if (_run.Dilemma is { } dilemma && dilemma.Options.FirstOrDefault(o => o.Id == _run.Decision) is { } decision)
        {
            var (choice, cb) = Section("◆", "Ta décision", Warning);
            page.AddChild(choice);
            cb.AddChild(Text(decision.Label, Body, Ink, Bold));
            cb.AddChild(Text(decision.Consequence, Body, Ink));
            cb.AddChild(Text(string.Join("   ", decision.Effects.Where(e => e.Value != 0)
                .Select(e => $"{Dilemmas.Name(e.Key)} {(e.Value > 0 ? "+" : "")}{e.Value}")), Small, Muted));
        }

        var (expert, eb) = Section("3", "Ce qu'un analyste expérimenté aurait tapé");
        page.AddChild(expert);
        foreach (var c in _run.Blueprint.ExpertCommands) eb.AddChild(Text("$ " + c, Small, Accent));

        var (skills, sb) = Section("4", "Compétences");
        page.AddChild(skills);
        if (_skills.Count == 0) sb.AddChild(Text(failed ? "Mission échouée : aucune compétence validée cette fois." : "Compétences enregistrées.", Body, Muted));
        foreach (var (skill, before, after) in _skills)
            sb.AddChild(Text($"{Chrome.Pips(after)}  {skill.Name} · {Chrome.LevelName(before)} → {Chrome.LevelName(after)}", Body, after > before ? Ok : Ink));
        sb.AddChild(Text("Pour aller plus loin :", Small, Muted, Bold));
        foreach (var r in _run.Blueprint.Resources) sb.AddChild(Text("› " + r, Small, Muted));

        var (next, nb) = Section("ECHO", "La suite", Accent, PanelRaised);
        page.AddChild(next);
        nb.AddChild(Text(_run.Blueprint.NextHook, Large, Ink));
        var buttons = new HFlowContainer();
        buttons.AddThemeConstantOverride("h_separation", 8);
        buttons.AddThemeConstantOverride("v_separation", 8);
        nb.AddChild(buttons);
        var hub = Button("Retour au bureau  ›", ButtonKind.Primary, _app.ShowDesktop, 240);
        buttons.AddChild(hub);
        if (_run.Blueprint.Reconstruction.Count > 0)
            buttons.AddChild(Button("Miroir : revoir l'incident pas à pas", ButtonKind.Secondary,
                () => _app.Show(new ReplayScreen(_app, _run.Blueprint, _app.ShowHub))));
        if (MissionCatalog.TryGet(_run.Blueprint.Id, out var definition))
            buttons.AddChild(Button("Rejouer (nouvelle graine)", ButtonKind.Secondary, () => _app.StartMission(definition!, _app.Profile.Guidance)));
        hub.CallDeferred(Control.MethodName.GrabFocus);
    }
}

/// <summary>Free lab: a finished mission's environment, no score, no clock, any seed.</summary>
public partial class LabScreen : Control, IRefreshable
{
    private readonly StationApp _app;
    private IMissionDefinition _definition;
    private MissionRun _run;
    private ulong _seed;

    public LabScreen(StationApp app)
    {
        _app = app;
        _definition = Environments(app.Profile).LastOrDefault() ?? NightShiftMission.Instance;
        _seed = (ulong)DateTime.UtcNow.Ticks % 100000;
        _run = Open(_definition, _seed);
    }

    /// <summary>Every finished mission leaves its environment in the lab.</summary>
    public static IReadOnlyList<IMissionDefinition> Environments(OperatorProfile profile) =>
        MissionCatalog.All.Where(d => profile.Completed(d.Id)).ToArray();

    private static MissionRun Open(IMissionDefinition definition, ulong seed)
    {
        var run = new MissionRun(definition, seed, GuidanceLevel.Expert);
        run.OpenAlert(); run.AcceptContract();
        return run;
    }

    public override void _Ready() => Rebuild();

    private void Load(IMissionDefinition definition, ulong seed)
    {
        _definition = definition; _seed = seed; _run = Open(definition, seed); Rebuild();
    }

    public void Rebuild()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var host = _run.Blueprint.Scenario.Files.FirstOrDefault(f => f.Path == "/etc/hostname")?.Content.Trim() ?? "labo";
        var title = Text($"LABO LIBRE · {_definition.Code} · {host} · graine {_seed}", Body, Ink, Bold, false);
        title.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        root.AddChild(Chrome.TopBar(_app, title, Rebuild, _app.ShowHub));
        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 14);
        root.AddChild(margin);
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 14);
        margin.AddChild(body);
        var terminal = new TerminalView(_run.Execute,
            t => Ghost.Core.Shell.ShellCompletion.Complete(t, _run.Operation.CommandNames, _run.Operation.VisiblePaths(), _run.Operation.WorkingDirectory),
            () => $"lab@{host}$");
        terminal.Print("Labo libre : aucun score, aucune horloge. Essaie, casse, recommence.", Faint);
        body.AddChild(terminal);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(330, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var tools = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tools.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(tools);

        var environments = Environments(_app.Profile);
        if (environments.Count > 1)
        {
            var (envPanel, eb) = Section("LABO", "Environnement");
            tools.AddChild(envPanel);
            foreach (var d in environments)
            {
                var definition = d;
                eb.AddChild(Button($"{d.Code} · {d.Title}", d.Id == _definition.Id ? ButtonKind.Primary : ButtonKind.Quiet, () => Load(definition, _seed)));
            }
        }
        var (panel, b) = Section("LABO", "Graine");
        tools.AddChild(panel);
        b.AddChild(Text("Chaque graine génère une autre nuit : autres adresses, autres comptes, autres horaires.", Small, Muted));
        var seed = new LineEdit { Text = _seed.ToString(), CustomMinimumSize = new Vector2(0, 38) };
        b.AddChild(seed);
        b.AddChild(Button("Charger cette graine", ButtonKind.Secondary, () =>
        {
            if (!ulong.TryParse(seed.Text.Trim(), out var s)) { _app.Toast("La graine doit être un nombre."); return; }
            Load(_definition, s);
        }));
        b.AddChild(Button("Graine au hasard", ButtonKind.Quiet, () => Load(_definition, (ulong)Random.Shared.Next(1, 1_000_000))));

        foreach (var extra in HubExtensions.LabTools(_app, _run)) tools.AddChild(extra);
        var (equip, qb) = Section("POSTE", "Équipement");
        tools.AddChild(equip);
        foreach (var item in LabEquipment.All.Where(i => LabEquipment.Unlocked(i, _app.Profile)))
        {
            var label = Text("■ " + item.Name, Small, Accent, Bold, false);
            label.TooltipText = item.Description;
            label.MouseFilter = MouseFilterEnum.Pass;
            qb.AddChild(label);
        }
        var locked = LabEquipment.All.Count(i => !LabEquipment.Unlocked(i, _app.Profile));
        if (locked > 0) qb.AddChild(Text($"□ {locked} outil(s) à débloquer avec les prochaines missions", Small, Faint));
        root.AddChild(Chrome.StatusStrip("Labo isolé · rien ne sort du bac à sable", out _, out _));
        terminal.Focus();
    }
}

/// <summary>Settings: guidance level, sound, text size, motion, profile reset.</summary>
public partial class SettingsPanel : PanelContainer
{
    private readonly StationApp _app;
    private readonly Action? _changed;

    public SettingsPanel(StationApp app, Action? changed) { _app = app; _changed = changed; }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(720, 0);
        AddThemeStyleboxOverride("panel", Box(PanelRaised, Accent, padding: 20));
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 12);
        AddChild(body);
        body.AddChild(Caption("⚙", "Réglages"));
        var p = _app.Profile;

        body.AddChild(Text("Niveau d'accompagnement", Body, Ink, Bold));
        body.AddChild(Text("S'applique aux prochaines missions. La mission en cours garde son niveau.", Small, Muted));
        var levels = new HBoxContainer();
        body.AddChild(levels);
        foreach (var level in Enum.GetValues<GuidanceLevel>())
        {
            var l = level;
            var b = Button(level.Label(), level == p.Guidance ? ButtonKind.Primary : ButtonKind.Secondary, () => { p.Guidance = l; Commit(); Reopen(); });
            b.TooltipText = level.Description();
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            levels.AddChild(b);
        }
        body.AddChild(Text(p.Guidance.Description(), Small, Muted));

        body.AddChild(Text("Son", Body, Ink, Bold));
        var volume = new HBoxContainer();
        body.AddChild(volume);
        volume.AddChild(Text("Volume", Body, Muted, wrap: false));
        var slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = p.Settings.Volume, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter };
        slider.ValueChanged += v => { p.Settings.Volume = v; StationAudio.Apply(p.Settings); };
        slider.DragEnded += _ => { Commit(); StationAudio.Play(Cue.Confirm); };
        volume.AddChild(slider);
        Toggle(body, "Couper le son", p.Settings.Muted, v => { p.Settings.Muted = v; StationAudio.Apply(p.Settings); });
        Toggle(body, "Ambiance sonore du poste", p.Settings.Ambience, v => { p.Settings.Ambience = v; StationAudio.Apply(p.Settings); });

        body.AddChild(Text("Affichage", Body, Ink, Bold));
        var size = new HBoxContainer();
        body.AddChild(size);
        size.AddChild(Text($"Taille du texte : {p.Settings.FontSize}", Body, Muted, wrap: false));
        size.AddChild(Button("A−", ButtonKind.Secondary, () => { _app.ChangeFontSize(-1); Reopen(); }));
        size.AddChild(Button("A+", ButtonKind.Secondary, () => { _app.ChangeFontSize(+1); Reopen(); }));
        size.AddChild(Text("(Ctrl + / Ctrl −)", Small, Faint, wrap: false));
        Toggle(body, "Réduire les animations", p.Settings.ReducedMotion, v => { p.Settings.ReducedMotion = v; _app.ApplyTheme(); });
        var ambiences = new HBoxContainer();
        ambiences.AddThemeConstantOverride("separation", 8);
        body.AddChild(ambiences);
        ambiences.AddChild(Text("Ambiance du bureau", Body, Muted, wrap: false));
        foreach (var a in SystemProgress.Available(p))
        {
            var name = a.Name;
            var b = Button(a.Name, a.Name == SystemProgress.CurrentAmbience(p).Name ? ButtonKind.Primary : ButtonKind.Secondary, () =>
            {
                p.Settings.Wallpaper = name;
                Commit();
                _app.RefreshDesktop();
                Reopen();
            });
            b.TooltipText = a.Description;
            ambiences.AddChild(b);
        }
        var locked = SystemProgress.Ambiences.Count - SystemProgress.Available(p).Count;
        if (locked > 0) ambiences.AddChild(Text($"+{locked} avec les mises à jour", Small, Faint, wrap: false));
        body.AddChild(Text($"GHOST/OS {p.OsVersion} · poste-{(p.Callsign.Length > 0 ? p.Callsign.ToLowerInvariant() : "operateur")} · clavier {p.Settings.Keyboard}", Small, Faint));

        var bottom = new HBoxContainer();
        body.AddChild(bottom);
        bottom.AddChild(Button("Fermer", ButtonKind.Primary, () => { _app.CloseOverlay(); _changed?.Invoke(); }, 160));
        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bottom.AddChild(spacer);
        bottom.AddChild(Button("Réinitialiser le profil…", ButtonKind.Quiet, () =>
        {
            var (panel, b) = Section("!", "Réinitialiser le profil", Danger, PanelRaised);
            panel.CustomMinimumSize = new Vector2(520, 0);
            b.AddChild(Text("Tes compétences, tes scores et la mission en cours seront effacés. Tes réglages sont conservés.", Body, Ink));
            var r = new HBoxContainer();
            b.AddChild(r);
            r.AddChild(Button("Annuler", ButtonKind.Secondary, () => _app.OpenSettings(_changed)));
            r.AddChild(Button("Tout effacer", ButtonKind.Danger, _app.ResetProfile));
            _app.OpenOverlay(panel);
        }));
    }

    private void Toggle(VBoxContainer body, string label, bool value, Action<bool> set)
    {
        var box = new CheckBox { Text = label, ButtonPressed = value };
        box.AddThemeFontSizeOverride("font_size", Body);
        box.Toggled += v => { set(v); Commit(); };
        body.AddChild(box);
    }

    private void Commit() => _app.Save();

    private void Reopen() => _app.OpenSettings(_changed);
}
