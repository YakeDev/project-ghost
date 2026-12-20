using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// Boot sequence: the workstation checks itself, joins the GHOST network, then Echo's canonical transmission.
/// On first launch, one question sets the level of guidance. Any key or click speeds it up.
/// </summary>
public partial class BootScreen : Control
{
    private static readonly string[] Checks =
    {
        "GHOST/OS 4.2 · poste opérateur · build 2026.12",
        "[ OK ] Intégrité du poste vérifiée",
        "[ OK ] Disque chiffré (AES-256-XTS)",
        "[ OK ] Tunnel vers le réseau GHOST établi · latence 23 ms",
        "[ OK ] Bac à sable d'entraînement isolé · aucune connexion réelle",
        "[ OK ] Flux SIEM, pare-feu et annuaire synchronisés",
        "[ OK ] Profil opérateur chargé"
    };

    private static readonly string[] Transmission =
    {
        "Bienvenue, opérateur.",
        "Il y a quelques jours, l'un de nos analystes a découvert une anomalie dans les systèmes d'une organisation partenaire.",
        "Peu après, certaines informations ont cessé d'être accessibles.",
        "Nous ignorons encore s'il s'agit d'un incident technique ou de quelque chose de beaucoup plus important.",
        "Avant de te donner accès au dossier, nous devons évaluer tes capacités.",
        "À partir de maintenant, observe tout. Ne suppose rien."
    };

    private const string Logo =
        " ██████╗ ██╗  ██╗ ██████╗ ███████╗████████╗\n" +
        "██╔════╝ ██║  ██║██╔═══██╗██╔════╝╚══██╔══╝\n" +
        "██║  ███╗███████║██║   ██║███████╗   ██║   \n" +
        "██║   ██║██╔══██║██║   ██║╚════██║   ██║   \n" +
        "╚██████╔╝██║  ██║╚██████╔╝███████║   ██║   \n" +
        " ╚═════╝ ╚═╝  ╚═╝ ╚═════╝ ╚══════╝   ╚═╝   ";

    private readonly StationApp _app;
    private ScrollContainer _scroll = null!;
    private Button _recruit = null!;
    private VBoxContainer _lines = null!;
    private Label _logo = null!;
    private RichTextLabel _echo = null!;
    private VBoxContainer _question = null!;
    private Label _skip = null!;
    private ProgressBar _bar = null!;
    private int _phase, _index;
    private double _timer;
    private float _typed;
    private bool _fast;
    private readonly bool _firstRun;

    public BootScreen(StationApp app)
    {
        _app = app;
        _firstRun = !app.Profile.Onboarded;
        _fast = app.Profile.Settings.ReducedMotion;
    }

    public override void _Ready()
    {
        _scroll = new ScrollContainer
        {
            FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(_scroll);
        _scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var margin = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _scroll.AddChild(margin);
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride("margin_" + side, 48);
        foreach (var side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 24);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        margin.AddChild(column);

        _lines = new VBoxContainer();
        _lines.AddThemeConstantOverride("separation", 4);
        column.AddChild(_lines);
        _bar = new ProgressBar { MaxValue = Checks.Length, ShowPercentage = false, CustomMinimumSize = new Vector2(420, 6), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        column.AddChild(_bar);

        _logo = Text(Logo, Math.Min(Large, 18), Accent, Bold, false);
        _logo.Modulate = new Color(1, 1, 1, 0);
        _logo.AddThemeConstantOverride("line_spacing", -6);
        column.AddChild(_logo);

        _echo = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, VisibleCharacters = 0,
            CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _echo.AddThemeFontSizeOverride("normal_font_size", Body);
        _echo.AddThemeFontSizeOverride("bold_font_size", Large);
        _echo.Text = $"[color=#{Hex(Accent)}][b]TRANSMISSION · ECHO[/b][/color]\n\n" + string.Join("\n", Transmission);
        column.AddChild(_echo);

        _question = new VBoxContainer { Visible = false };
        _question.AddThemeConstantOverride("separation", 12);
        column.AddChild(_question);
        _question.AddChild(Text("As-tu déjà utilisé un terminal Linux ?", Large, Ink, Bold));
        _question.AddChild(Text("Choisis ton niveau d’aide. Tu pourras le changer dans les réglages.", Body, Muted));
        var choices = new HBoxContainer();
        choices.AddThemeConstantOverride("separation", 14);
        _question.AddChild(choices);
        Choice(choices, "Jamais", GuidanceLevel.Recrue);
        Choice(choices, "Un peu", GuidanceLevel.Operateur);
        Choice(choices, "Tous les jours", GuidanceLevel.Expert);

        var spacer = new Control { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(spacer);
        _skip = Text("Appuie sur une touche pour accélérer", Small, Faint, wrap: false);
        column.AddChild(_skip);
        StationAudio.Play(Cue.Boot);
    }

    private void Choice(HBoxContainer row, string answer, GuidanceLevel level)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseDefaultCursorShape = CursorShape.PointingHand };
        card.AddThemeStyleboxOverride("panel", Box(PanelRaised, LineBright, padding: 16));
        var body = new VBoxContainer();
        card.AddChild(body);
        body.AddChild(Text(answer.ToUpperInvariant(), Large, Accent, Bold));
        body.AddChild(Text("Niveau " + level.Label(), Small, Muted, Bold));
        body.AddChild(Text(level.Description(), Body, Ink));
        void Choose()
        {
            _app.Profile.Guidance = level;
            _app.Profile.Onboarded = true;
            _app.Save();
            _app.ShowDesktop();
        }
        var go = Button("Choisir " + level.Label(), level == GuidanceLevel.Recrue ? ButtonKind.Primary : ButtonKind.Secondary, Choose);
        card.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            card.AcceptEvent();
            StationAudio.Play(Cue.Click);
            Choose();
        };
        // Align the buttons even when descriptions wrap onto different numbers of lines.
        body.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        body.AddChild(go);
        row.AddChild(card);
        if (level == GuidanceLevel.Recrue) _recruit = go;
    }

    public override void _Input(InputEvent e)
    {
        if (_phase >= 3) return;
        if (e is InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true })
        {
            if (_fast) Finish();
            _fast = true;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        _timer += delta * (_fast ? 6 : 1);
        switch (_phase)
        {
            case 0 when _timer > 0.32:
                _timer = 0;
                var line = Text(Checks[_index], Body, _index == 0 ? Muted : Ink, wrap: false);
                if (Checks[_index].StartsWith("[ OK ]")) line.AddThemeColorOverride("font_color", Ink);
                _lines.AddChild(line);
                _bar.Value = _index + 1;
                StationAudio.Play(Cue.Key);
                if (++_index >= Checks.Length) { _phase = 1; _timer = 0; }
                break;
            case 1:
                _logo.Modulate = new Color(1, 1, 1, Math.Min(1f, (float)_timer * 2));
                if (_timer > 0.8)
                {
                    _lines.Hide();
                    _bar.Hide();
                    _phase = 2;
                    _timer = 0;
                    StationAudio.Play(Cue.Message);
                }
                break;
            case 2:
                _typed += (float)delta * (_fast ? 400 : 55);
                _echo.VisibleCharacters = (int)_typed;
                if (_echo.VisibleRatio >= 1 && _typed > _echo.GetTotalCharacterCount() + 40) Finish();
                break;
        }
    }

    internal void Finish()
    {
        if (_phase >= 3) return;
        _lines.Hide();
        _bar.Hide();
        _logo.Modulate = Colors.White;
        _echo.VisibleCharacters = -1;
        _phase = 3;
        _skip.Visible = false;
        if (_firstRun)
        {
            _question.Show();
            Reveal(_recruit);
            StationAudio.Play(Cue.Open);
        }
        else
        {
            var go = Button("Ouvrir le bureau  ›", ButtonKind.Primary, _app.ShowDesktop, 280);
            go.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            _question.GetParent().AddChild(go);
            _question.GetParent().MoveChild(go, _question.GetIndex() + 1);
            Reveal(go);
        }
    }

    private async void Reveal(Button button)
    {
        // A hidden button cannot take focus. Wait for the newly visible cards to finish layout.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(button) || !button.IsVisibleInTree() || IsQueuedForDeletion()) return;
        button.GrabFocus();
        _scroll.EnsureControlVisible(button);
    }
}
