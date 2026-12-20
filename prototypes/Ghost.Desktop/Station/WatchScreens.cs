using Godot;
using Ghost.Core.Operations;
using Ghost.Core.Shell;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// Garde de nuit: alerts one after another; E escalates, C closes. Three mistakes end the shift.
/// The answer and its explanation show after each verdict, so every alert teaches something.
/// </summary>
public partial class NightWatchScreen : Control, IRefreshable
{
    private readonly StationApp _app;
    private NightWatch _watch;
    private (bool Right, string Explanation, WatchCase Case)? _last;
    private bool _recorded;

    public NightWatchScreen(StationApp app, ulong? seed = null)
    {
        _app = app;
        _watch = new NightWatch(seed ?? (ulong)Random.Shared.Next(1, int.MaxValue));
    }

    public NightWatch Watch => _watch;

    public override void _Ready() => Rebuild();

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } key || _watch.Over) return;
        if (key.Keycode == Key.E) { Judge(Verdict.Escalader); AcceptEvent(); }
        else if (key.Keycode == Key.C) { Judge(Verdict.Clore); AcceptEvent(); }
    }

    /// <summary>Gives a verdict on the current alert (keys E/C, buttons, selftest).</summary>
    public void Judge(Verdict verdict)
    {
        var current = _watch.Current;
        var (right, explanation) = _watch.Judge(verdict);
        _last = (right, explanation, current);
        StationAudio.Play(right ? Cue.Confirm : Cue.Error);
        if (_watch.Over && !_recorded)
        {
            _recorded = true;
            if (_watch.Score > _app.Profile.NightWatchBest) { _app.Profile.NightWatchBest = _watch.Score; _app.Toast("Nouveau record de garde !"); }
            _app.Save();
        }
        Rebuild();
    }

    public void Rebuild()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        var root = RulesScreen.Frame(this, _app, "GARDE DE NUIT",
            (_watch.Over ? "Garde terminée · " : $"Alerte {_watch.Index + 1} · ") + $"{_watch.Score} pts · série {_watch.Streak} · {NightWatch.Lives - _watch.Mistakes} vie(s) · record {_app.Profile.NightWatchBest}", _app.ShowHub);
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 14);
        root.AddChild(body);
        var main = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 12);
        body.AddChild(main);

        if (_watch.Over)
        {
            var (end, eb) = Section("FIN", "Relève", Warning, PanelRaised);
            main.AddChild(end);
            eb.AddChild(Text($"{_watch.Score} points · {_watch.Index} alertes traitées · meilleure série {_watch.BestStreak}", Large, Ink, Bold));
            eb.AddChild(Text("Trois erreurs : la relève arrive. Relis les explications à droite, puis reprends une garde.", Body, Muted));
            var again = Button("Nouvelle garde  ›", ButtonKind.Primary, () => { _watch = new NightWatch((ulong)Random.Shared.Next(1, int.MaxValue)); _last = null; _recorded = false; Rebuild(); });
            again.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            eb.AddChild(again);
            again.CallDeferred(Control.MethodName.GrabFocus);
        }
        else
        {
            var c = _watch.Current;
            var (alert, ab) = Section("SIEM", $"{c.Title} · {c.Source}", Danger);
            main.AddChild(alert);
            foreach (var line in c.Evidence)
            {
                var l = Text(line, Body, Ink);
                l.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
                ab.AddChild(l);
            }
            ab.AddChild(Caption("i", "Contexte"));
            ab.AddChild(Text(c.Context, Body, Accent));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            ab.AddChild(row);
            row.AddChild(Button("Escalader (E)", ButtonKind.Danger, () => Judge(Verdict.Escalader)));
            row.AddChild(Button("Clore, faux positif (C)", ButtonKind.Secondary, () => Judge(Verdict.Clore)));
            main.AddChild(Text("Escalade un vrai incident, clos un faux positif. Le titre ne dit jamais la réponse : lis les lignes et le contexte.", Small, Muted));
        }

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(380, 0) };
        side.AddThemeConstantOverride("separation", 12);
        body.AddChild(side);
        if (_last is { } last)
        {
            var (verdict, vb) = Section(last.Right ? "✓" : "✕", last.Right ? "Bonne décision" : "Erreur", last.Right ? Ok : Danger, PanelRaised);
            side.AddChild(verdict);
            vb.AddChild(Text($"{last.Case.Title} : {(last.Case.Truth == Verdict.Escalader ? "vrai incident" : "faux positif")}", Body, Ink, Bold));
            vb.AddChild(Text(last.Explanation, Body, Ink));
        }
        var (history, hb) = Section("◷", "Cette garde");
        side.AddChild(history);
        if (_watch.History.Count == 0) hb.AddChild(Text("Première alerte. Respire, lis, décide.", Small, Faint));
        foreach (var h in _watch.History.Reverse().Take(8))
            hb.AddChild(Text($"{(h.Right ? "✓" : "✕")} {h.Case.Title}", Small, h.Right ? Ok : Danger));
        root.AddChild(Chrome.StatusStrip("Garde de nuit · E escalader · C clore", out _, out _));
    }
}

/// <summary>Chasse: hypotheses, a day of logs, a terminal. Nothing has fired: the operator looks anyway.</summary>
public partial class HuntScreen : Control, IRefreshable
{
    private readonly StationApp _app;
    private ulong _seed;
    private OperationSession _hunt;
    private TerminalView? _terminal;

    public HuntScreen(StationApp app, ulong? seed = null)
    {
        _app = app;
        _seed = seed ?? (ulong)Random.Shared.Next(1, 1_000_000);
        _hunt = Hunt.Open(_seed);
    }

    public override void _Ready() => Rebuild();

    public override void _ExitTree() { if (_terminal is { } t && t.GetParent() is null) t.QueueFree(); }

    public void Rebuild()
    {
        // The terminal survives rebuilds so its scrollback and history stay after each proof.
        _terminal?.GetParent()?.RemoveChild(_terminal);
        foreach (var child in GetChildren()) child.QueueFree();
        var report = _hunt.Report();
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var title = Text($"CHASSE · graine {_seed} · {report.Solved}/{report.Total} hypothèses · {report.Score} pts · record {_app.Profile.HuntBest}", Body, Ink, Bold, false);
        title.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        root.AddChild(Chrome.TopBar(_app, title, Rebuild, _app.ShowHub));
        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 14);
        root.AddChild(margin);
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 14);
        margin.AddChild(body);

        if (_terminal is null)
        {
            _terminal = new TerminalView(Run,
                t => Ghost.Core.Shell.ShellCompletion.Complete(t, _hunt.CommandNames, _hunt.VisiblePaths(), _hunt.WorkingDirectory),
                () => "chasse@ghost$");
            _terminal.Print("Chasse : aucune alerte, trois hypothèses. Commence par cat brief.txt.", Faint);
        }
        body.AddChild(_terminal);

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(360, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var tools = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tools.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(tools);
        var (panel, pb) = Section("H", "Hypothèses", Accent, PanelRaised);
        tools.AddChild(panel);
        foreach (var view in _hunt.Objectives())
        {
            pb.AddChild(Text((view.Solved ? "✓ " : "") + view.Prompt, Body, view.Solved ? Ok : Ink));
            if (view.Solved) continue;
            var row = new HBoxContainer();
            pb.AddChild(row);
            var input = new LineEdit { PlaceholderText = "réponse", SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = 120 };
            row.AddChild(input);
            var id = view.Id;
            void Submit()
            {
                var result = _hunt.Submit(id, input.Text.Trim());
                StationAudio.Play(result.IsSuccess ? Cue.Confirm : Cue.Error);
                _terminal?.Print(result.Output, result.IsSuccess ? Ok : Danger);
                if (result.IsSuccess) Done();
                Rebuild();
            }
            input.TextSubmitted += _ => Submit();
            row.AddChild(Button("Prouver", ButtonKind.Secondary, Submit));
            row.AddChild(Button("Indice", ButtonKind.Quiet, () => { _terminal?.Print(_hunt.Hint(id).Output, Warning); Rebuild(); }));
        }
        var (other, ob) = Section("LABO", "Autre journée");
        tools.AddChild(other);
        ob.AddChild(Text("Chaque graine génère une autre entreprise, d'autres comptes, une autre balise.", Small, Muted));
        ob.AddChild(Button("Nouvelle chasse", ButtonKind.Quiet, () => { _seed = (ulong)Random.Shared.Next(1, 1_000_000); _hunt = Hunt.Open(_seed); _terminal?.QueueFree(); _terminal = null; Rebuild(); }));
        root.AddChild(Chrome.StatusStrip("Chasse · aucune alerte n'a sonné", out _, out _));
        _terminal.Focus();
    }

    public OperationSession Session => _hunt;

    /// <summary>Types a command into the hunt terminal (selftest and screenshots).</summary>
    public void Type(string input) => _terminal?.Run(input);

    private ShellResult Run(string input)
    {
        var result = _hunt.Execute(input);
        if (input.TrimStart().StartsWith("submit", StringComparison.Ordinal) && result.IsSuccess) { Done(); CallDeferred(MethodName.Rebuild); }
        return result;
    }

    private void Done()
    {
        if (!_hunt.Completed) return;
        var score = _hunt.Report().Score;
        if (score > _app.Profile.HuntBest) { _app.Profile.HuntBest = score; _app.Toast("Chasse terminée : nouveau record !"); }
        else _app.Toast("Chasse terminée : les trois hypothèses sont prouvées.");
        _app.Save();
    }
}
