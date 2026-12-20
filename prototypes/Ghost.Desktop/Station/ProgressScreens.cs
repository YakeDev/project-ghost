using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>Detection rules: write one, test it on a real night, save it; saved rules run on every mission.</summary>
public partial class RulesScreen : Control, IRefreshable
{
    private readonly StationApp _app;
    private readonly Action _back;
    private string _draft = "title: Force brute SSH\nkeywords: Failed password\nexclude: 10.20.0.\nthreshold: 20";
    private ulong _seed = 1;

    public RulesScreen(StationApp app, Action back) { _app = app; _back = back; }

    public override void _Ready() => Rebuild();

    public void Rebuild()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        var root = Frame(this, _app, "RÈGLES DE DÉTECTION", "Inspirées de Sigma : des mots-clés, des exclusions, un seuil par source", _back);
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 14);
        root.AddChild(body);

        var (editor, eb) = Section("01", "Éditeur", Accent, PanelRaised);
        editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(editor);
        eb.AddChild(Text("Une ligne par clé. keywords : tous doivent être présents dans la ligne. exclude : aucun ne doit l'être. " +
                         "threshold : nombre de lignes d'une même adresse source pour lever une alerte.", Small, Muted));
        var text = new TextEdit { Text = _draft, CustomMinimumSize = new Vector2(0, 170), WrapMode = TextEdit.LineWrappingMode.Boundary };
        text.AddThemeFontSizeOverride("font_size", Body);
        text.TextChanged += () => _draft = text.Text;
        eb.AddChild(text);
        var row = new HBoxContainer();
        eb.AddChild(row);
        var result = new VBoxContainer();
        result.AddThemeConstantOverride("separation", 4);
        row.AddChild(Button("Tester sur la nuit d'OP-01", ButtonKind.Secondary, () => Test(result)));
        row.AddChild(Button("Enregistrer la règle", ButtonKind.Primary, () =>
        {
            if (!DetectionRule.TryParse(_draft, out var rule, out var error)) { Say(result, error, Danger); return; }
            var (saved, message) = RuleEngine.Save(_app.Profile, rule, Reference());
            _app.Save();
            StationAudio.Play(saved ? Cue.Confirm : Cue.Error);
            Rebuild();
            _app.Toast(message.Length > 110 ? message[..110] + "…" : message);
        }));
        eb.AddChild(result);

        var (saved, sb) = Section("02", $"Tes règles · {_app.Profile.Rules.Count}/32");
        saved.CustomMinimumSize = new Vector2(420, 0);
        body.AddChild(saved);
        sb.AddChild(Text("Elles tournent seules au début de chaque mission et apparaissent avec l'alerte.", Small, Muted));
        if (_app.Profile.Rules.Count == 0) sb.AddChild(Text("Aucune règle pour l'instant.", Body, Faint));
        foreach (var rule in _app.Profile.Rules.ToArray())
        {
            var item = new PanelContainer();
            item.AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 10));
            sb.AddChild(item);
            var v = new VBoxContainer();
            item.AddChild(v);
            v.AddChild(Text(rule.Title, Body, Accent, Bold));
            v.AddChild(Text(rule.Format(), Small, Muted));
            var r = rule;
            var actions = new HBoxContainer();
            v.AddChild(actions);
            actions.AddChild(Button("Modifier", ButtonKind.Quiet, () => { _draft = r.Format(); Rebuild(); }));
            actions.AddChild(Button("Supprimer", ButtonKind.Quiet, () => { _app.Profile.Rules.Remove(r); _app.Save(); Rebuild(); }));
        }
        root.AddChild(Chrome.StatusStrip("Moteur de règles · " + Chrome.LevelName(_app.Profile.Skill(RuleEngine.RuleSkill.Id)), out _, out _));
    }

    private Ghost.Core.Operations.OperationScenario Reference() => NightShiftMission.Instance.Build(_seed).Scenario;

    private void Test(VBoxContainer result)
    {
        foreach (var c in result.GetChildren()) c.QueueFree();
        if (!DetectionRule.TryParse(_draft, out var rule, out var error)) { Say(result, error, Danger); return; }
        _seed = (ulong)Random.Shared.Next(1, 100000);
        var scenario = Reference();
        var reports = RuleEngine.Run(new[] { rule }, scenario);
        var (catches, falsePositives) = RuleEngine.Grade(rule, scenario);
        Say(result, $"Nuit de test : graine {_seed}. " + (catches ? "L'attaquant est détecté." : "L'attaquant passe inaperçu."), catches ? Ok : Danger);
        if (falsePositives > 0) Say(result, $"{falsePositives} faux positif(s) : des sources légitimes ou du bruit de fond déclenchent aussi la règle.", Warning);
        foreach (var report in reports)
            foreach (var hit in report.Hits.Take(6))
                Say(result, $"{report.File} · {hit.Source} · {hit.Count} ligne(s)", Ink);
        if (reports.Count == 0) Say(result, "Aucune alerte.", Muted);
    }

    private static void Say(VBoxContainer box, string text, Color color) => box.AddChild(Text(text, Small, color));

    /// <summary>Top bar plus margins, shared by the progress screens.</summary>
    public static VBoxContainer Frame(Control host, StationApp app, string title, string subtitle, Action back)
    {
        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 0);
        host.AddChild(outer);
        outer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var head = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        head.AddThemeConstantOverride("separation", 0);
        head.AddChild(Text(title, Body, Ink, Bold, false));
        head.AddChild(Text(subtitle, Small, Muted, wrap: false));
        outer.AddChild(Chrome.TopBar(app, head, null, back));
        var margin = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 18);
        outer.AddChild(margin);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        margin.AddChild(scroll);
        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(root);
        return root;
    }
}

/// <summary>The investigation board: every NULL signature pinned, and what they add up to.</summary>
public partial class BoardScreen : Control, IRefreshable
{
    private readonly StationApp _app;
    private readonly Action _back;

    public BoardScreen(StationApp app, Action back) { _app = app; _back = back; }

    public override void _Ready() => Rebuild();

    public void Rebuild()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        var found = NullBoard.Found(_app.Profile);
        var root = RulesScreen.Frame(this, _app, "TABLEAU D'ENQUÊTE", $"{found.Count}/{NullBoard.Clues.Count} indices · une signature qui revient", _back);
        root.AddChild(Text("Dans certaines missions, un détail n'a rien à faire là. Rien ne le signale. Si tu le remarques, épingle-le pendant la mission.", Body, Muted));
        var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        root.AddChild(grid);
        foreach (var clue in NullBoard.Clues)
        {
            var known = found.Contains(clue);
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 170) };
            card.AddThemeStyleboxOverride("panel", Box(known ? PanelRaised : Abyss, known ? StationTheme.Null : Line, padding: 12));
            grid.AddChild(card);
            var v = new VBoxContainer();
            card.AddChild(v);
            v.AddChild(Text(clue.MissionId, Small, known ? StationTheme.Null : Faint, Bold, false));
            v.AddChild(Text(known ? clue.Where : "???", Small, known ? Muted : Faint, Bold));
            v.AddChild(Text(known ? clue.Observation : "Aucun indice épinglé pour cette mission.", Body, known ? Ink : Faint));
        }
        var (deductions, db) = Section("∅", "Ce que le tableau dit", StationTheme.Null, PanelRaised);
        root.AddChild(deductions);
        var any = false;
        foreach (var d in NullBoard.Deductions(_app.Profile)) { db.AddChild(Text("› " + d, Body, Ink)); any = true; }
        if (!any) db.AddChild(Text("Rien encore. Observe tout. Ne suppose rien.", Body, Faint));
        root.AddChild(Chrome.StatusStrip("Tableau d'enquête · dossier personnel", out _, out _));
    }
}
