using System.Globalization;
using Godot;
using Ghost.Core.Mentor;
using Ghost.Core.Shell;
using Ghost.Core.Station;
using Ghost.Mentor.Claude;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The mission workstation, always the same four zones: mission bar on top, the mission on the left,
/// the active tool in the centre, evidence and Echo on the right. The centre changes with the stage:
/// alert queue, contract, terminal and actions, report form, debrief.
/// </summary>
public partial class Workstation : Control, IRefreshable
{
    private readonly StationApp _app;
    private readonly MissionRun _run;
    private static HybridMentor? _mentor;
    private TerminalView _terminal = null!;
    private VBoxContainer _left = null!, _center = null!, _right = null!;
    private StageStepper _stepper = null!;
    private KillChainBar _chain = null!;
    private Label _score = null!, _status = null!;
    private Sparkline _traffic = null!;
    private RichTextLabel? _live;
    private readonly List<LineEdit> _targets = new();
    private LineEdit? _lastTarget;
    private bool IsNightShift => _run.Blueprint.Id == NightShiftMission.Instance.Id;
    private bool _compact;
    private Control? _panorama;
    private Button? _panoramaToggle;
    private LineEdit? _answer;
    private string _answerDraft = "", _draftQuestion = "";
    private enum Tool { Terminal, Journal, Activity, Actions }
    private Tool _selectedTool;
    private readonly Dictionary<Tool, (Button Button, Control Page)> _tools = new();
    private string _echoReply = "";
    private string _lastHint = "";
    private double _saveTimer, _liveTimer;
    private int _liveTick;
    private string? _phaseSeen;
    private bool _recorded;
    private IReadOnlyList<(SkillDefinition Skill, SkillLevel Before, SkillLevel After)> _skillChanges = Array.Empty<(SkillDefinition, SkillLevel, SkillLevel)>();

    public Workstation(StationApp app, MissionRun run)
    {
        _app = app;
        _run = run;
        _phaseSeen = run.CurrentPhase?.Id;
        _recorded = run.Finished;
    }

    public override void _Ready()
    {
        _mentor ??= new HybridMentor(ClaudeMentor.FromEnvironment());
        _terminal = new TerminalView(_run.Execute, Complete, Prompt);
        _terminal.CommandRun += OnCommand;
        _terminal.Print($"GHOST/OS · session analyste sur {Host()} · lecture seule", Faint);
        _terminal.Print("Tape help pour la liste des commandes, objectives pour les questions. Tab complète, ↑ rappelle.", Faint);
        _run.StageChanged += OnStage;
        Rebuild();
        if (_run.Finished && !_recorded) Record();
    }

    public override void _ExitTree()
    {
        _run.StageChanged -= OnStage;
        if (_terminal.GetParent() is null) _terminal.QueueFree();
    }

    public LineEdit TerminalInput => _terminal.Input;

    /// <summary>Runs a command as if typed (used by screenshots and tests).</summary>
    public void RunCommand(string command) => _terminal.Run(command);

    private string Host() => _run.Blueprint.Scenario.Files.FirstOrDefault(f => f.Path == "/etc/hostname")?.Content.Trim() ?? "cible";
    private string Prompt() => $"operator@{Host()}:{(_run.Operation.WorkingDirectory == "/home/operator" ? "~" : _run.Operation.WorkingDirectory)}$";
    private Completion Complete(string text) =>
        ShellCompletion.Complete(text, _run.Operation.CommandNames, _run.Operation.VisiblePaths(), _run.Operation.WorkingDirectory);

    // ---------- frame ----------

    public void Rebuild()
    {
        if (_terminal.GetParent() is { } parent) parent.RemoveChild(_terminal);
        foreach (var child in GetChildren()) child.QueueFree();
        _targets.Clear();
        _live = null;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var title = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        title.AddThemeConstantOverride("separation", 0);
        title.AddChild(Text($"{_run.Blueprint.Code} · {_run.Blueprint.Title.ToUpperInvariant()}", Body, Ink, Bold, false));
        title.AddChild(Text($"{Chrome.SideName(_run.Side)} · {_run.Blueprint.Client}", Small, _run.Side == MissionSide.Defense ? Ok : Danger, Bold, false));
        var top = new HBoxContainer();
        top.AddChild(title);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        root.AddChild(Chrome.TopBar(_app, top, Rebuild, Leave, "Bureau"));
        if (IsNightShift)
        {
            _panorama = GD.Load<PackedScene>("res://Station/NightShiftBanner.tscn").Instantiate<Control>();
            root.AddChild(_panorama);
            _panoramaToggle = Button("", ButtonKind.Quiet, () =>
            {
                _compact = !_compact;
                UpdatePanorama();
            });
            top.AddChild(_panoramaToggle);
        }

        // Mission bar: where the mission stands, the incident clock, the score.
        var missionBar = new PanelContainer();
        missionBar.AddThemeStyleboxOverride("panel", Box(Abyss, Line, chamfer: 0, padding: 14));
        root.AddChild(missionBar);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 24);
        missionBar.AddChild(bar);
        _stepper = new StageStepper { Steps = Stages.All.Select(s => s.Label(_run.Side)).ToArray(), Current = (int)_run.Stage,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2.2f, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(420, 34) };
        bar.AddChild(_stepper);
        _chain = new KillChainBar { Phases = _run.Blueprint.KillChain.Where(p => p.AtSecond > 0).Select(p => (p.Label, p.AtSecond)).ToArray(),
            SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = _run.Blueprint.KillChain.Count > 0 };
        bar.AddChild(_chain);
        _score = Text("", Large, Accent, Bold, false);
        _score.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        bar.AddChild(_score);

        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 14);
        root.AddChild(margin);
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 14);
        margin.AddChild(body);

        _left = Column(body, Body > 18 ? 334 : 300);
        _center = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _center.AddThemeConstantOverride("separation", 12);
        body.AddChild(_center);
        _right = Column(body, Body > 18 ? 350 : 314);

        root.AddChild(Chrome.StatusStrip($"{_run.Blueprint.Client} · {Host()} · graine {_run.Seed}", out _traffic, out _status));
        _traffic.Alarm = !_run.ActionsDone && _run.Side == MissionSide.Defense;
        Render();
    }

    private static VBoxContainer Column(HBoxContainer body, int width)
    {
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(width, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true,
            SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(scroll);
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(column);
        return column;
    }

    private void Render()
    {
        _tools.Clear();
        _answer = null;
        _lastTarget = null;
        UpdatePanorama();
        foreach (var column in new[] { _left, _center, _right })
            foreach (var child in column.GetChildren())
                if (child != _terminal) child.QueueFree();
        if (_terminal.GetParent() is { } p) p.RemoveChild(_terminal);
        _targets.Clear();
        _live = null;
        _signature = Signature();
        _stepper.Current = (int)_run.Stage;
        _stepper.QueueRedraw();
        _left.GetParent<ScrollContainer>().ScrollVertical = 0;
        RenderLeft();
        RenderCenter();
        RenderRight();
        UpdateBar();
    }

    private void UpdateBar()
    {
        var report = _run.Operation.Report();
        _score.Text = $"{report.Solved}/{report.Total} · {report.Score} pts";
        _chain.Elapsed = _run.ElapsedSeconds;
        _chain.Stopped = _run.ActionsDone;
        _chain.Paused = _run.TutorialActive || _run.Stage < MissionStage.Enquete;
        _chain.QueueRedraw();
        _status.Text = $"niveau {_run.Guidance.Label()} · erreurs {report.WrongAttempts} · indices {report.HintsUsed} · temps {TimeSpan.FromSeconds(_run.ElapsedSeconds):mm\\:ss}";
    }

    // ---------- left: the mission ----------

    private void RenderLeft()
    {
        var (now, body) = Section("01", "Objectif en cours", Accent, Color.FromHtml("#211F1B"));
        _left.AddChild(now);
        switch (_run.Stage)
        {
            case MissionStage.Alerte:
                body.AddChild(Text($"Une alerte {_run.Blueprint.Alert.Severity.ToLowerInvariant()} vient d'arriver dans la file du SOC.", Large, Ink, Bold));
                body.AddChild(Text("Ouvre-la pour voir ce que le SIEM a détecté.", Body, Muted));
                break;
            case MissionStage.Contrat:
                body.AddChild(Text("Lis le contrat avant d'agir.", Large, Ink, Bold));
                body.AddChild(Text("Il dit ce que tu as le droit de faire. Accepte-le pour ouvrir le terminal.", Body, Muted));
                break;
            case MissionStage.Enquete:
                CurrentObjective(body);
                break;
            case MissionStage.Action:
                body.AddChild(Text(_run.Side == MissionSide.Defense ? "Contiens la menace." : "Exploite l'accès autorisé.", Large, Ink, Bold));
                foreach (var a in _run.VisibleActions())
                    body.AddChild(Text($"{(_run.IsApplied(a.Id) ? "✓" : "○")} {a.Label}", Body, _run.IsApplied(a.Id) ? Ok : Ink));
                body.AddChild(Text("Utilise les actions sous le terminal, ou tape la commande. Une mauvaise cible coûte des points.", Small, Muted));
                break;
            case MissionStage.Rapport:
                body.AddChild(Text("Rédige le rapport.", Large, Ink, Bold));
                body.AddChild(Text($"{_run.Blueprint.Client} va s'en servir pour corriger. Choisis les techniques et les recommandations justes.", Body, Muted));
                break;
            default:
                body.AddChild(Text(_run.Burned || _run.OutOfScope ? "Mission interrompue." : "Mission terminée.", Large, Ink, Bold));
                body.AddChild(Text("Lis le débriefing : c'est là que tout s'explique.", Body, Muted));
                break;
        }

        if (_run.Stage >= MissionStage.Enquete)
        {
            var (questions, list) = Section("02", "Questions");
            _left.AddChild(questions);
            foreach (var o in _run.Operation.Objectives())
            {
                var row = new HBoxContainer();
                list.AddChild(row);
                var mark = Text(o.Solved ? "✓" : o.Id, Body, o.Solved ? Ok : Accent, Bold, false);
                mark.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                row.AddChild(mark);
                row.AddChild(Text(o.Prompt, Body, o.Solved ? Muted : Ink));
            }
        }

        var (contract, terms) = Section(_run.Stage >= MissionStage.Enquete ? "03" : "02", "Contrat et périmètre");
        _left.AddChild(contract);
        terms.AddChild(Text(_run.Blueprint.Client.ToUpperInvariant(), Small, Muted, Bold));
        foreach (var line in _run.Blueprint.Scope)
            terms.AddChild(Text((line.StartsWith("Interdit") ? "✕ " : "✓ ") + line, Small, line.StartsWith("Interdit") ? Danger : Ink));
        if (_run.Blueprint.Techniques.Count > 0 && _run.Stage == MissionStage.Debrief)
            terms.AddChild(Text("MITRE ATT&CK : " + string.Join(", ", _run.Blueprint.Techniques.Where(t => t.Correct).Select(t => t.Id)), Small, Muted));
    }

    private void CurrentObjective(VBoxContainer body)
    {
        var next = _run.Operation.Objectives().FirstOrDefault(o => !o.Solved);
        if (next is null) return;
        body.AddChild(Text($"QUESTION {next.Id} / {_run.Operation.Objectives().Count}", Small, Accent, Bold));
        body.AddChild(Text(next.Prompt, Large, Ink, Bold));
        var answer = new LineEdit { PlaceholderText = "Ta réponse", CustomMinimumSize = new Vector2(0, 40), MaxLength = 120 };
        if (_draftQuestion != next.Id) { _draftQuestion = next.Id; _answerDraft = ""; }
        _answer = answer;
        answer.Text = _answerDraft;
        answer.TextChanged += text => _answerDraft = text;
        body.AddChild(answer);
        var row = new HBoxContainer();
        body.AddChild(row);
        var feedback = Text("", Small, Muted);
        void Submit()
        {
            if (answer.Text.Trim().Length == 0) return;
            var result = _run.Answer(next.Id, answer.Text.Trim());
            var ok = _run.Operation.IsSolved(next.Id);
            StationAudio.Play(ok ? Cue.Success : Cue.Error);
            _terminal.Print($"submit {next.Id} {answer.Text.Trim()}", Faint);
            _terminal.Print(result.Output, ok ? Ok : Warning);
            Save();
            if (ok) { _selectedTool = Tool.Terminal; Render(); }
            else { feedback.Text = result.Output; feedback.AddThemeColorOverride("font_color", Warning); answer.SelectAll(); }
        }
        answer.TextSubmitted += _ => Submit();
        row.AddChild(Button("Valider  ›", ButtonKind.Primary, Submit));
        if (_run.Guidance == GuidanceLevel.Operateur)
        {
            var used = next.HintsUsed;
            var total = _run.Blueprint.Scenario.Objectives.First(o => o.Id == next.Id).Hints.Count;
            var tiers = new[] { "Rappel", "Piste", "Démonstration" };
            if (used < total)
                body.AddChild(Button($"{tiers[Math.Min(used, 2)]} (−50)", ButtonKind.Quiet, () =>
                {
                    _lastHint = _run.Hint(next.Id).Output;
                    StationAudio.Play(Cue.Message);
                    Save();
                    Render();
                }));
        }
        body.AddChild(feedback);
        if (next.WrongAttempts > 0)
            body.AddChild(Text($"{next.WrongAttempts} réponse(s) non confirmée(s) pour cette question.", Small, Warning));
    }

    // ---------- centre: the active tool ----------

    private void RenderCenter()
    {
        switch (_run.Stage)
        {
            case MissionStage.Alerte: ScrollingBrief(AlertQueue); break;
            case MissionStage.Contrat: ScrollingBrief(ContractView); break;
            case MissionStage.Enquete when IsNightShift && _run.Guidance == GuidanceLevel.Recrue:
                InvestigationTools();
                break;
            case MissionStage.Enquete or MissionStage.Action:
                _terminal.Show();
                _terminal.RefreshType();
                _center.AddChild(_terminal);
                ActionBar();
                _terminal.Focus();
                break;
            case MissionStage.Rapport: _center.AddChild(new ReportView(_run, () => { Save(); })); break;
            default: _center.AddChild(new DebriefView(_app, _run, _skillChanges)); break;
        }
    }

    // The illustration never takes space from containment controls or a large-font layout.
    private void UpdatePanorama()
    {
        if (_panorama is null || _panoramaToggle is null) return;
        var available = Body <= 18 && (_run.Stage != MissionStage.Action) &&
            (_run.Stage != MissionStage.Enquete || _run.Guidance == GuidanceLevel.Recrue);
        _panoramaToggle.Visible = available;
        _panorama.Visible = available && !_compact;
        _panoramaToggle.Text = _compact ? "Afficher le décor" : "Masquer le décor";
    }

    private void ScrollingBrief(Action<VBoxContainer> populate)
    {
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true
        };
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _center.AddChild(scroll);
        scroll.AddChild(content);
        populate(content);
    }

    private void InvestigationTools()
    {
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 5);
        _center.AddChild(tabs);
        void AddTool(Tool tool, string label, Control page)
        {
            var button = Button(label, ButtonKind.Quiet, () => SelectTool(tool));
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AddThemeFontSizeOverride("font_size", Math.Min(Body, 16));
            tabs.AddChild(button);
            page.Visible = tool == _selectedTool;
            _center.AddChild(page);
            _tools[tool] = (button, page);
        }

        _terminal.RefreshType();
        AddTool(Tool.Terminal, "Terminal", _terminal);
        // The interactive journal reads OP-01's SSH log; other missions keep the terminal and their own chart.
        if (NightShiftJournal.Read(_run.Blueprint.Scenario).Count > 0)
        {
        var journal = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        journal.AddChild(Text("auth.log · Sélectionne une heure, un compte ou une adresse, puis valide ta réponse à gauche.", Small, Muted));
        journal.AddChild(JournalView.Build(_run.Blueprint, value =>
        {
            if (_answer is null || !IsInstanceValid(_answer)) return;
            _answer.Text = _answerDraft = value;
        }));
        AddTool(Tool.Journal, "Journal", journal);
        }
        if (AlertChart() is { } graph)
        {
            var spec = _run.Blueprint.Chart;
            var (panel, body) = Section(_run.Blueprint.Code,
                spec is null ? "Activité de la nuit" : $"{spec.Unit} · {System.IO.Path.GetFileName(spec.File)}");
            panel.SizeFlagsVertical = SizeFlags.ExpandFill;
            graph.SizeFlagsVertical = SizeFlags.ExpandFill;
            body.AddChild(graph);
            body.AddChild(Text($"Une barre correspond à {spec?.SlotMinutes ?? 30} minutes du journal de cette nuit.", Small, Muted));
            AddTool(Tool.Activity, "Activité", panel);
        }
        var actions = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        actions.AddChild(column);
        ActionBar(column);
        AddTool(Tool.Actions, "Actions", actions);
        SelectTool(_tools.ContainsKey(_selectedTool) ? _selectedTool : Tool.Terminal);
    }

    private void SelectTool(Tool tool)
    {
        if (!_tools.ContainsKey(tool)) return;
        _selectedTool = tool;
        foreach (var (key, tab) in _tools)
        {
            tab.Page.Visible = key == tool;
            tab.Button.AddThemeColorOverride("font_color", key == tool ? Accent : Muted);
            tab.Button.AddThemeStyleboxOverride("normal", Box(key == tool ? AccentDim : Surface,
                key == tool ? Accent : Line, padding: 8));
        }
        if (tool == Tool.Terminal) _terminal.Focus();
    }

    internal void OpenJournal() => SelectTool(Tool.Journal);
    internal void OpenTerminal() => SelectTool(Tool.Terminal);
    internal string PendingAnswer => _answer?.Text ?? "";

    private void AlertQueue(VBoxContainer content)
    {
        var (queue, list) = Section("SIEM", "File d'alertes", Danger);
        content.AddChild(queue);
        var alert = _run.Blueprint.Alert;
        var hot = new PanelContainer();
        hot.AddThemeStyleboxOverride("panel", Box(DangerDim, Danger, padding: 14));
        list.AddChild(hot);
        var row = new HBoxContainer();
        hot.AddChild(row);
        var dot = new Pulse { Tint = Danger, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(dot);
        row.AddChild(Text(alert.Severity, Body, Danger, Bold, false));
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 2);
        row.AddChild(text);
        text.AddChild(Text(alert.Title, Large, Ink, Bold));
        text.AddChild(Text($"{alert.Source} · première occurrence {alert.Time} · {_run.Blueprint.Client}", Small, Muted));
        row.AddChild(Button("Prendre l'alerte  ›", ButtonKind.Danger, () => { _run.OpenAlert(); Save(); }));

        foreach (var (level, title) in _run.Blueprint.QuietAlerts)
        {
            var quiet = new HBoxContainer();
            list.AddChild(quiet);
            quiet.AddChild(Text(level, Small, Faint, Bold, false));
            quiet.AddChild(Text(title, Small, Faint));
        }

        RuleResults(content);

        var (detail, body) = Section("ANALYSE", "Ce que le SIEM a vu");
        detail.SizeFlagsVertical = SizeFlags.ExpandFill;
        content.AddChild(detail);
        body.AddChild(Text(alert.Detail, Body, Ink));
        var chart = AlertChart();
        if (chart is not null) { chart.SizeFlagsVertical = SizeFlags.ExpandFill; body.AddChild(chart); }
        if (_run.Blueprint.Chart is { } spec) body.AddChild(Text(spec.Caption, Small, Muted));
    }

    private void RuleResults(VBoxContainer content)
    {
        if (_app.Profile.Rules.Count == 0) return;
        var reports = RuleEngine.Run(_app.Profile.Rules, _run.Blueprint.Scenario);
        var (panel, body) = Section("RÈGLES", $"Tes règles de détection · {reports.Count} déclenchée(s)", reports.Count > 0 ? Warning : Line);
        content.AddChild(panel);
        if (reports.Count == 0) body.AddChild(Text("Aucune de tes règles ne s'est déclenchée sur cette nuit.", Small, Faint));
        foreach (var report in reports.Take(4))
        {
            var sources = string.Join(", ", report.Hits.Take(3).Select(h => $"{h.Source} ({h.Count})"));
            body.AddChild(Text($"{report.Rule.Title} · {report.File} · {sources}{(report.Hits.Count > 3 ? " …" : "")}", Small, Ink));
        }
    }

    private static readonly System.Text.RegularExpressions.Regex ClockPattern = new(@"(?<!\d)(\d\d):(\d\d):(\d\d)(?!\d)");

    private ActivityChart? AlertChart()
    {
        if (_run.Blueprint.Chart is not { } spec) return null;
        var log = _run.Blueprint.Scenario.Files.FirstOrDefault(f => f.Path == spec.File)?.Content;
        if (log is null) return null;
        var slots = new int[12];
        foreach (var line in log.Split('\n'))
        {
            if (!line.Contains(spec.Keyword, StringComparison.Ordinal)) continue;
            var match = ClockPattern.Match(line);
            if (!match.Success) continue;
            var minutes = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * 60 + int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            var slot = (minutes - spec.StartHour * 60 + 1440) % 1440 / spec.SlotMinutes;
            if (slot is >= 0 and < 12) slots[slot]++;
        }
        var max = slots.Max();
        var perLabel = Math.Max(1, 60 / spec.SlotMinutes);
        return new ActivityChart
        {
            Values = slots,
            Labels = Enumerable.Range(0, 12).Select(i =>
            {
                var at = spec.StartHour * 60 + i * spec.SlotMinutes;
                return i % perLabel == 0 ? $"{at / 60 % 24:00}h{(at % 60 == 0 ? "" : $"{at % 60:00}")}" : "";
            }).ToArray(),
            Highlight = slots.Select(v => max > 0 && v >= max * 0.6).ToArray(),
            Unit = spec.Unit,
            CustomMinimumSize = new Vector2(0, 190)
        };
    }

    private void ContractView(VBoxContainer content)
    {
        var (panel, body) = Section("CONTRAT", $"Mandat · {_run.Blueprint.Client}", Accent);
        panel.SizeFlagsVertical = SizeFlags.ExpandFill;
        content.AddChild(panel);
        body.AddChild(Text(_run.Blueprint.Contract, Large, Ink));
        body.AddChild(Caption("A", "Périmètre"));
        foreach (var line in _run.Blueprint.Scope)
            body.AddChild(Text((line.StartsWith("Interdit") ? "✕  " : "✓  ") + line, Body, line.StartsWith("Interdit") ? Danger : Ink));
        body.AddChild(Caption("B", "Ce qu'on attend de toi"));
        foreach (var o in _run.Blueprint.Scenario.Objectives)
            body.AddChild(Text($"{o.Id}.  {o.Prompt}", Body, Ink));
        body.AddChild(Text($"{_run.Blueprint.Scenario.Objectives.Count + 1}.  {(_run.Side == MissionSide.Defense ? "Contenir la menace" : "Démontrer l'accès")} : " +
                           string.Join(", ", _run.Blueprint.Actions.Where(a => a.RevealedBy is null).Select(a => a.Label.ToLowerInvariant())) + ".", Body, Ink));
        body.AddChild(Text($"{_run.Blueprint.Scenario.Objectives.Count + 2}.  Rendre un rapport.", Body, Ink));
        body.AddChild(Text("Chaque réponse doit venir d'une preuve. Le moteur vérifie tout contre les événements simulés.", Small, Muted));
        var accept = Button("Accepter et ouvrir le terminal  ›", ButtonKind.Primary, () => { _run.AcceptContract(); Save(); }, 0);
        accept.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        body.AddChild(accept);
        accept.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void ActionBar(VBoxContainer? targetColumn = null)
    {
        var highlight = _run.Stage == MissionStage.Action;
        var (panel, body) = Section("ACTIONS", _run.Side == MissionSide.Defense ? _run.Blueprint.ActionsTitle : "Outils autorisés", highlight ? Accent : Line);
        (targetColumn ?? _center).AddChild(panel);
        foreach (var action in _run.VisibleActions())
        {
            var row = new HBoxContainer();
            body.AddChild(row);
            var name = Text(action.Label, Body, _run.IsApplied(action.Id) ? Ok : Ink, Bold, false);
            name.CustomMinimumSize = new Vector2(230, 0);
            name.TooltipText = action.Help;
            name.MouseFilter = MouseFilterEnum.Pass;
            row.AddChild(name);
            if (_run.IsApplied(action.Id))
            {
                row.AddChild(Text("✓ " + action.Success, Small, Ok));
                continue;
            }
            var target = new LineEdit { PlaceholderText = action.Placeholder, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 38), MaxLength = 64 };
            _targets.Add(target);
            target.FocusEntered += () => _lastTarget = target;
            row.AddChild(target);
            var a = action;
            void Go()
            {
                var result = _run.Apply(a.Id, target.Text);
                _terminal.Print($"{a.Verb} {target.Text.Trim()}", Faint);
                _terminal.Print(result.Output, result.IsSuccess ? Ok : Danger);
                StationAudio.Play(result.IsSuccess ? Cue.Confirm : Cue.Error);
                Save();
                var first = result.Output.Split('\n')[^1];
                if (!result.IsSuccess || result.Output.Contains('\n')) _app.Toast(first.Length > 110 ? first[..110] + "…" : first);
                if (result.Output.Contains('\n')) StationAudio.Play(Cue.Alert);
                Render();
            }
            target.TextSubmitted += _ => Go();
            row.AddChild(Button(action.Button, ButtonKind.Danger, Go));
        }
        _lastTarget ??= _targets.FirstOrDefault();
        if (highlight || _run.Blueprint.Actions.Any(a => _run.IsApplied(a.Id)))
        {
            body.AddChild(Caption("◉", "Journal en direct"));
            _live = new RichTextLabel { FitContent = true, ScrollActive = false, CustomMinimumSize = new Vector2(0, 70), BbcodeEnabled = false };
            _live.AddThemeFontSizeOverride("normal_font_size", Small);
            body.AddChild(_live);
            for (var i = 0; i < 3; i++) PushLive();
        }
    }

    private void PushLive()
    {
        if (_live is null) return;
        var line = _run.LiveLine(_run.Blueprint.LiveStart + _liveTick++ * 3);
        var lines = (_live.GetParsedText() + line).Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(4).ToArray();
        _live.Clear();
        foreach (var l in lines)
        {
            _live.PushColor(l.Contains("DROP") || l.Contains("locked") ? Ok : Danger);
            _live.AddText(l + "\n");
            _live.Pop();
        }
    }

    // ---------- right: Echo, messages, evidence ----------

    private void RenderRight()
    {
        if (_run.TutorialActive) Tutorial();
        else if (_run.ShellOpen) EchoBox();

        if (_run.Stage >= MissionStage.Enquete)
        {
            var (evidence, cards) = Section("▣", $"Carnet de preuves · {_run.Evidence().Count}/{_run.Blueprint.Scenario.Objectives.Count}");
            _right.AddChild(evidence);
            if (_run.Evidence().Count == 0)
                cards.AddChild(Text("Chaque réponse confirmée devient une fiche ici, avec la ligne qui la prouve.", Small, Faint));
            foreach (var card in _run.Evidence())
            {
                var item = new PanelContainer { MouseDefaultCursorShape = CursorShape.PointingHand,
                    TooltipText = "Clique pour copier la valeur dans le champ d'action" };
                item.AddThemeStyleboxOverride("panel", Box(Abyss, AccentDim, padding: 10));
                cards.AddChild(item);
                var v = new VBoxContainer();
                v.AddThemeConstantOverride("separation", 4);
                item.AddChild(v);
                v.AddChild(Text($"{card.ObjectiveId} · {card.Question}", Small, Muted));
                v.AddChild(Text(card.Answer, Large, Ok, Bold));
                if (card.Proof.Length > 0) v.AddChild(Text(card.Proof, Small, Faint));
                var value = card.Answer;
                item.GuiInput += e =>
                {
                    if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
                    if (_lastTarget is not null && IsInstanceValid(_lastTarget)) { _lastTarget.Text = value; _lastTarget.GrabFocus(); }
                    else { DisplayServer.ClipboardSet(value); _app.Toast("Copié : " + value); }
                };
            }
        }
        if (_run.Blueprint.Anomaly is not null && _run.ShellOpen) AnomalyPin();
        var (messages, inbox) = Section("◆", "Messages");
        _right.AddChild(messages);
        var echoes = _run.Stage >= MissionStage.Contrat ? Dilemmas.Echoes(_app.Profile, _run.Blueprint.Id) : Enumerable.Empty<StoryMessage>();
        foreach (var m in _run.Messages().Concat(echoes).Reverse().Take(_run.ShellOpen ? 2 : 3))
        {
            var row = new VBoxContainer();
            row.AddThemeConstantOverride("separation", 2);
            inbox.AddChild(row);
            row.AddChild(Text(m.From, Small, m.From == "ECHO" ? Ok : m.From == "MIRA" ? Warning : Ok, Bold, false));
            row.AddChild(Text(m.Text, Body, Ink));
        }

    }

    private void AnomalyPin()
    {
        var (panel, body) = Section("◇", "Tableau d'enquête", StationTheme.Null);
        _right.AddChild(panel);
        if (_run.AnomalyPinned)
        {
            body.AddChild(Text("Détail anormal épinglé. Il rejoindra ton tableau d'enquête à la fin de la mission.", Small, StationTheme.Null));
            return;
        }
        body.AddChild(Text("Quelque chose d'anormal, sans rapport avec l'alerte ? Colle la ligne ou la valeur ici pour l'épingler.", Small, Muted));
        var row = new HBoxContainer();
        body.AddChild(row);
        var input = new LineEdit { PlaceholderText = "ligne ou valeur suspecte", SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = 160 };
        row.AddChild(input);
        void Pin()
        {
            if (_run.PinAnomaly(input.Text.Trim()))
            {
                StationAudio.Play(Cue.Confirm);
                _app.Toast("Épinglé au tableau d'enquête.");
                Save();
                Render();
            }
            else { StationAudio.Play(Cue.Error); _app.Toast("Rien d'anormal dans ce que tu as épinglé."); }
        }
        input.TextSubmitted += _ => Pin();
        row.AddChild(Button("Épingler", ButtonKind.Secondary, Pin));
    }

    private void Tutorial()
    {
        var step = _run.CurrentTutorial!;
        var (panel, body) = Section("ECHO", $"Pas à pas · étape {_run.TutorialIndex + 1}/{_run.Blueprint.Tutorial.Count}", Ok, Color.FromHtml("#0F1E26"));
        _right.AddChild(panel);
        body.AddChild(Text(step.Instruction, Large, Ink, Bold));
        var chip = Button(step.Example, ButtonKind.Secondary, () =>
        {
            SelectTool(Tool.Terminal);
            _terminal.Paste(step.Example.Replace("<adresse>", _run.Evidence().FirstOrDefault()?.Answer ?? "<adresse>"));
        });
        chip.AddThemeFontOverride("font", Regular);
        chip.AddThemeFontSizeOverride("font_size", Small);
        chip.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        chip.AddThemeColorOverride("font_color", Ok);
        chip.TooltipText = "Clique pour la mettre dans le terminal, puis appuie sur Entrée";
        body.AddChild(chip);
        body.AddChild(Text(step.Explanation, Body, Muted));
        body.AddChild(Text("L'horloge de l'incident est en pause pendant les explications.", Small, Faint));
        var row = new HBoxContainer();
        body.AddChild(row);
        row.AddChild(Button("Passer cette étape", ButtonKind.Quiet, () => { _run.SkipTutorialStep(); Save(); Render(); }));
    }

    private void EchoBox()
    {
        var (panel, body) = Section("ECHO", "Mentor", Ok, Color.FromHtml("#0F1E26"));
        _right.AddChild(panel);
        if (_lastHint.Length > 0) body.AddChild(Text(_lastHint, Body, Warning));
        body.AddChild(Text(_run.Guidance == GuidanceLevel.Expert
            ? "Mode Expert : je t'explique les commandes, pas l'enquête."
            : "Pose-moi une question : une commande, une notion, ou « que faire ? ». Je ne donne jamais les réponses.", Small, Muted));
        var question = new LineEdit { PlaceholderText = "ex. comment marche uniq ?", CustomMinimumSize = new Vector2(0, 38), MaxLength = 500 };
        body.AddChild(question);
        var reply = Text(_echoReply, Body, Ink);
        async void Ask()
        {
            var text = question.Text.Trim();
            if (text.Length == 0) return;
            reply.Text = "Echo réfléchit…";
            var answer = await _mentor!.AskAsync(_run.MentorContext(text));
            if (!IsInstanceValid(reply)) return;
            _echoReply = (answer.Notice is null ? "" : "(" + answer.Notice + ")\n") + answer.Text;
            reply.Text = _echoReply;
            StationAudio.Play(Cue.Message);
            question.Clear();
        }
        question.TextSubmitted += _ => Ask();
        body.AddChild(Button("Demander à Echo", ButtonKind.Secondary, Ask));
        body.AddChild(reply);
    }

    // ---------- events ----------

    private string _signature = "";

    private string Signature()
    {
        var r = _run.Operation.Report();
        return $"{_run.Stage}|{_run.TutorialIndex}|{r.Solved}|{r.WrongAttempts}|{r.HintsUsed}|{_run.ActionJournal.Count}";
    }

    private void OnCommand(string command, ShellResult result)
    {
        Save();
        var signature = Signature();
        if (signature == _signature) return;
        _signature = signature;
        if (_run.Stage is MissionStage.Enquete or MissionStage.Action) Render();
    }

    private void OnStage(MissionStage stage)
    {
        StationAudio.Play(stage switch { MissionStage.Debrief => Cue.Success, MissionStage.Action => Cue.Alert, _ => Cue.Open });
        _traffic.Alarm = !_run.ActionsDone && _run.Side == MissionSide.Defense;
        if (stage == MissionStage.Debrief) Record();
        CallDeferred(MethodName.Render);
    }

    private void Record()
    {
        if (_recorded) return;
        _recorded = true;
        _skillChanges = _app.Profile.Record(_run.Blueprint, _run.Outcome());
        HubExtensions.OnMissionRecorded(_app.Profile, _run);
        _app.Save();
    }

    public override void _Process(double delta)
    {
        if (_run.ShellOpen)
        {
            _run.Tick(delta, paused: _run.TutorialActive);
            UpdateBar();
            var phase = _run.CurrentPhase?.Id;
            if (phase != _phaseSeen)
            {
                _phaseSeen = phase;
                if (_run.CurrentPhase is { AtSecond: > 0 } reached)
                {
                    StationAudio.Play(Cue.Alert);
                    _app.Toast($"L'attaquant progresse : {reached.Label}");
                }
            }
            if ((_saveTimer += delta) > 10) { _saveTimer = 0; Save(); }
        }
        if (_live is not null && (_liveTimer += delta) > 1.4) { _liveTimer = 0; PushLive(); }
    }

    private void Save()
    {
        if (!_run.Finished) _app.Profile.Active = _run.Checkpoint();
        _app.Save();
        _app.RefreshDesktop();
    }

    public string Code => _run.Blueprint.Code;

    /// <summary>The mission window was closed: keep the checkpoint so the mission resumes where it stopped.</summary>
    public void Pause() => Save();

    private void Leave()
    {
        Save();
        _app.ShowDesktop();
    }
}
