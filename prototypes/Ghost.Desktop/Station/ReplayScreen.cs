using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The Miroir: an interactive, fictional reconstruction of an incident. Step through the night, see what each
/// step left in the logs and how a defender spots it. ← / → move between steps, Espace plays.
/// </summary>
public partial class ReplayScreen : Control, IRefreshable
{
    private readonly StationApp _app;
    private readonly MissionBlueprint _blueprint;
    private readonly Action _back;
    private int _index;
    private bool _playing;
    private double _timer;
    private VBoxContainer _detail = null!, _list = null!;
    private ReplayTrack _track = null!;

    public ReplayScreen(StationApp app, MissionBlueprint blueprint, Action back, int start = 0)
    {
        _app = app; _blueprint = blueprint; _back = back; _index = Math.Clamp(start, 0, Math.Max(0, blueprint.Reconstruction.Count - 1));
    }

    public override void _Ready() => Rebuild();

    public void Rebuild()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        var steps = _blueprint.Reconstruction;
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var title = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        title.AddThemeConstantOverride("separation", 0);
        title.AddChild(Text($"MIROIR · {_blueprint.Code} {_blueprint.Title.ToUpperInvariant()}", Body, Ink, Bold, false));
        title.AddChild(Text("Reconstitution fictive de l'incident · ce que chaque étape laisse dans les journaux", Small, StationTheme.Null, Bold, false));
        root.AddChild(Chrome.TopBar(_app, title, Rebuild, _back));

        var bar = new PanelContainer();
        bar.AddThemeStyleboxOverride("panel", Box(Abyss, Line, chamfer: 0, padding: 14));
        root.AddChild(bar);
        var row = new HBoxContainer();
        bar.AddChild(row);
        row.AddChild(Button("‹ Précédent", ButtonKind.Secondary, () => Go(_index - 1)));
        _track = new ReplayTrack { Steps = steps, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _track.Picked += Go;
        row.AddChild(_track);
        row.AddChild(Button("Suivant ›", ButtonKind.Secondary, () => Go(_index + 1)));
        row.AddChild(Button(_playing ? "Pause" : "Lecture", ButtonKind.Quiet, () => { _playing = !_playing; Rebuild(); }));

        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 14);
        root.AddChild(margin);
        var body = new HBoxContainer();
        body.AddThemeConstantOverride("separation", 14);
        margin.AddChild(body);
        var (listPanel, list) = Section("◆", "Étapes");
        listPanel.CustomMinimumSize = new Vector2(320, 0);
        body.AddChild(listPanel);
        _list = list;
        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        _detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _detail.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(_detail);
        root.AddChild(Chrome.StatusStrip("Miroir · reconstitution fictive, rien n'est rejoué sur un vrai système", out _, out var status));
        status.Text = "← → pour naviguer · Espace pour la lecture";
        Render();
    }

    private void Go(int index)
    {
        var count = _blueprint.Reconstruction.Count;
        if (count == 0) return;
        _index = Math.Clamp(index, 0, count - 1);
        StationAudio.Play(Cue.Open);
        Render();
    }

    private void Render()
    {
        foreach (var c in _list.GetChildren()) if (c.GetIndex() > 0) c.QueueFree();
        foreach (var c in _detail.GetChildren()) c.QueueFree();
        var steps = _blueprint.Reconstruction;
        _track.Current = _index;
        _track.QueueRedraw();
        for (var i = 0; i < steps.Count; i++)
        {
            var i1 = i;
            var b = Button($"{i + 1}. {steps[i].Title}", i == _index ? ButtonKind.Primary : ButtonKind.Quiet, () => Go(i1));
            b.Alignment = HorizontalAlignment.Left;
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _list.AddChild(b);
        }
        if (steps.Count == 0) { _detail.AddChild(Text("Pas de reconstitution pour cette mission.", Body, Muted)); return; }
        var step = steps[_index];
        var color = step.Actor switch { TimelineActor.Attaquant => Danger, TimelineActor.Defense => Ok, _ => Muted };
        var (head, hb) = Section($"{_index + 1}/{steps.Count}", step.Actor switch
        {
            TimelineActor.Attaquant => "Côté attaquant", TimelineActor.Defense => "Côté défense", _ => "Contexte"
        }, color, PanelRaised);
        _detail.AddChild(head);
        hb.AddChild(Text(step.Time == "+" ? "pendant ta mission" : step.Time, Small, color, Bold, false));
        hb.AddChild(Text(step.Title, Title, Ink, Bold));
        hb.AddChild(Text(step.Narrative, Large, Ink));
        if (step.Technique != "—") hb.AddChild(Text("Technique : " + step.Technique, Body, StationTheme.Null, Bold));

        var (traces, tb) = Section("▣", "Les traces dans les journaux");
        _detail.AddChild(traces);
        var box = new PanelContainer();
        box.AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 12));
        tb.AddChild(box);
        var lines = new VBoxContainer();
        box.AddChild(lines);
        foreach (var line in step.Traces) lines.AddChild(Text(line, Body, color == Muted ? Ink : color));

        var (detect, db) = Section("◉", "Comment le repérer", Accent);
        _detail.AddChild(detect);
        db.AddChild(Text(step.Detection, Body, Ink));
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true } key) return;
        if (key.Keycode == Key.Right) { Go(_index + 1); AcceptEvent(); }
        else if (key.Keycode == Key.Left) { Go(_index - 1); AcceptEvent(); }
        else if (key.Keycode == Key.Space) { _playing = !_playing; AcceptEvent(); }
    }

    public override void _Process(double delta)
    {
        if (!_playing) return;
        if ((_timer += delta) < 7) return;
        _timer = 0;
        if (_index >= _blueprint.Reconstruction.Count - 1) { _playing = false; return; }
        Go(_index + 1);
    }
}

/// <summary>The reconstruction's time track: one marker per step, coloured by side, clickable.</summary>
public partial class ReplayTrack : Control
{
    public IReadOnlyList<ReplayStep> Steps = Array.Empty<ReplayStep>();
    public int Current;
    public event Action<int>? Picked;

    public override void _Ready() { CustomMinimumSize = new Vector2(300, 40); MouseDefaultCursorShape = CursorShape.PointingHand; }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click || Steps.Count == 0) return;
        Picked?.Invoke(Math.Clamp((int)(click.Position.X / Size.X * Steps.Count), 0, Steps.Count - 1));
    }

    public override void _Draw()
    {
        if (Steps.Count == 0) return;
        var w = Size.X / Steps.Count;
        var y = Size.Y / 2;
        DrawLine(new Vector2(w / 2, y), new Vector2(Size.X - w / 2, y), StationTheme.Line, 2);
        DrawLine(new Vector2(w / 2, y), new Vector2(w / 2 + w * Current, y), StationTheme.Accent, 2);
        for (var i = 0; i < Steps.Count; i++)
        {
            var c = Steps[i].Actor switch { TimelineActor.Attaquant => StationTheme.Danger, TimelineActor.Defense => StationTheme.Ok, _ => StationTheme.Muted };
            var center = new Vector2(w * i + w / 2, y);
            DrawCircle(center, i == Current ? 9 : 6, i <= Current ? c : StationTheme.Surface);
            DrawArc(center, i == Current ? 12 : 7, 0, Mathf.Tau, 24, c, 2);
            DrawString(StationTheme.Regular, new Vector2(w * i, Size.Y), Steps[i].Time == "+" ? "toi" : Steps[i].Time.Split(' ')[0],
                HorizontalAlignment.Center, w, StationTheme.Small - 1, StationTheme.Faint);
        }
    }
}
