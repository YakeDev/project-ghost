using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The Paramètres application: personalization (backgrounds, ambiences), sound, display, guidance, session and system.
/// Every change applies at once and is saved; nothing needs a "save" button.
/// </summary>
public partial class SettingsView : PanelContainer
{
    public static readonly string[] Sections = { "Personnalisation", "Son", "Affichage", "Accompagnement", "Session", "Système" };
    private readonly StationApp _app;
    private string _section;
    private VBoxContainer _nav = null!;
    private VBoxContainer _page = null!;
    private ScrollContainer _scroll = null!;

    public SettingsView(StationApp app, string section = "Personnalisation")
    {
        _app = app;
        _section = Sections.Contains(section) ? section : Sections[0];
    }

    public string Section => _section;

    /// <summary>Path of a background image in the project.</summary>
    public static string BackgroundPath(string id) =>
        id == "lubumbashi" ? "res://Station/Desktop/lubumbashi.webp" : $"res://Station/Desktop/wallpapers/{id}.webp";

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 0));
        var split = new HBoxContainer();
        split.AddThemeConstantOverride("separation", 0);
        AddChild(split);
        var rail = new PanelContainer { CustomMinimumSize = new Vector2(220, 0) };
        rail.AddThemeStyleboxOverride("panel", Flat(Surface, 10));
        split.AddChild(rail);
        _nav = new VBoxContainer();
        _nav.AddThemeConstantOverride("separation", 4);
        rail.AddChild(_nav);
        _scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        split.AddChild(_scroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 22);
        _scroll.AddChild(margin);
        _page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _page.AddThemeConstantOverride("separation", 12);
        margin.AddChild(_page);
        Render();
    }

    /// <summary>Shows a section (also used by the desktop's right-click menu: "Changer le fond d'écran").</summary>
    public void Open(string section)
    {
        if (!Sections.Contains(section)) return;
        _section = section;
        Render();
    }

    private OperatorProfile P => _app.Profile;

    private void Render()
    {
        foreach (var child in _nav.GetChildren()) { _nav.RemoveChild(child); child.QueueFree(); }
        _nav.AddChild(Text("Paramètres", Large, Ink, Bold, false));
        foreach (var s in Sections)
        {
            var name = s;
            var b = Button(s, s == _section ? ButtonKind.Primary : ButtonKind.Quiet, () => Open(name));
            b.Name = "Section" + s;
            b.Alignment = HorizontalAlignment.Left;
            _nav.AddChild(b);
        }
        foreach (var child in _page.GetChildren()) { _page.RemoveChild(child); child.QueueFree(); }
        _page.AddChild(Text(_section, Title, Ink, Bold));
        switch (_section)
        {
            case "Personnalisation": Personalization(); break;
            case "Son": Sound(); break;
            case "Affichage": Display(); break;
            case "Accompagnement": Guidance(); break;
            case "Session": Session(); break;
            default: SystemPage(); break;
        }
        _scroll.ScrollVertical = 0;
    }

    private void Changed(bool desktop = false)
    {
        _app.Save();
        if (desktop) _app.RefreshDesktop();
        StationAudio.Play(Cue.Click);
    }

    private void Personalization()
    {
        _page.AddChild(Text("Fond d'écran", Large, Ink, Bold));
        _page.AddChild(Text("Clic droit sur le bureau, puis « Changer le fond d'écran », te ramène ici.", Small, Muted));
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        _page.AddChild(grid);
        var current = SystemProgress.CurrentBackground(P).Id;
        foreach (var bg in SystemProgress.Backgrounds)
        {
            var open = SystemProgress.Unlocked(P, bg.Version);
            var card = new VBoxContainer();
            card.AddThemeConstantOverride("separation", 4);
            var thumb = new TextureButton
            {
                Name = "Background" + bg.Id,
                TextureNormal = ResourceLoader.Exists(BackgroundPath(bg.Id)) ? GD.Load<Texture2D>(BackgroundPath(bg.Id)) : null,
                IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(176, 99), Disabled = !open, TooltipText = open ? bg.Description : SystemProgress.Requirement(bg.Version),
                Modulate = open ? Colors.White : new Color(1, 1, 1, 0.3f), MouseDefaultCursorShape = open ? CursorShape.PointingHand : CursorShape.Arrow,
            };
            var id = bg.Id;
            thumb.Pressed += () => { P.Settings.Background = id; Changed(desktop: true); Render(); };
            var frame = new PanelContainer();
            frame.AddThemeStyleboxOverride("panel", Box(Abyss, id == current ? Accent : Line, padding: 3));
            frame.AddChild(thumb);
            card.AddChild(frame);
            card.AddChild(Text((id == current ? "● " : "") + bg.Name, Small, id == current ? Accent : Ink, Bold, false));
            if (!open) card.AddChild(Text("Verrouillé · " + SystemProgress.Requirement(bg.Version), Small - 1 < 12 ? 12 : Small - 1, Faint));
            grid.AddChild(card);
        }

        _page.AddChild(Text("Ambiance (teinte du fond)", Large, Ink, Bold));
        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 8);
        _page.AddChild(row);
        var ambience = SystemProgress.CurrentAmbience(P).Name;
        var available = SystemProgress.Available(P).Select(a => a.Name).ToHashSet();
        foreach (var a in SystemProgress.Ambiences)
        {
            var name = a.Name;
            var open = available.Contains(name);
            var update = SystemProgress.Updates.FirstOrDefault(u => u.Ambience == name);
            var b = Button(open ? a.Name : a.Name + " (verrouillé)", name == ambience ? ButtonKind.Primary : ButtonKind.Secondary,
                () => { P.Settings.Wallpaper = name; Changed(desktop: true); Render(); });
            b.Name = "Ambience" + name;
            b.Disabled = !open;
            b.TooltipText = open ? a.Description : SystemProgress.Requirement(update?.Version);
            row.AddChild(b);
        }
    }

    private void Sound()
    {
        var volume = new HBoxContainer();
        volume.AddThemeConstantOverride("separation", 12);
        _page.AddChild(volume);
        volume.AddChild(Text("Volume", Body, Muted, wrap: false));
        var slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = P.Settings.Volume, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        slider.ValueChanged += v => { P.Settings.Volume = v; StationAudio.Apply(P.Settings); };
        slider.DragEnded += _ => { _app.Save(); StationAudio.Play(Cue.Confirm); };
        volume.AddChild(slider);
        Toggle("Couper le son", P.Settings.Muted, v => { P.Settings.Muted = v; StationAudio.Apply(P.Settings); _app.RefreshDesktop(); });
        Toggle("Ambiance sonore du poste (ronronnement de la salle serveur)", P.Settings.Ambience, v => { P.Settings.Ambience = v; StationAudio.Apply(P.Settings); });
        _page.AddChild(Text("Thème sonore", Large, Ink, Bold));
        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 8);
        _page.AddChild(row);
        var current = SystemProgress.CurrentSoundTheme(P).Name;
        foreach (var t in SystemProgress.SoundThemes)
        {
            var name = t.Name;
            var open = SystemProgress.Unlocked(P, t.Version);
            var b = Button(open ? t.Name : t.Name + " (verrouillé)", name == current ? ButtonKind.Primary : ButtonKind.Secondary, () =>
            {
                P.Settings.SoundTheme = name;
                StationAudio.Apply(P.Settings);
                _app.Save();
                StationAudio.Play(Cue.Success);
                Render();
            });
            b.Name = "SoundTheme" + name;
            b.Disabled = !open;
            b.TooltipText = open ? t.Description : SystemProgress.Requirement(t.Version);
            row.AddChild(b);
        }
        _page.AddChild(Text("Choisir un thème le fait entendre.", Small, Faint));
    }

    private void Display()
    {
        var size = new HBoxContainer();
        size.AddThemeConstantOverride("separation", 10);
        _page.AddChild(size);
        size.AddChild(Text($"Taille du texte : {P.Settings.FontSize}", Body, Muted, wrap: false));
        size.AddChild(Button("A−", ButtonKind.Secondary, () => { _app.ChangeFontSize(-1); Render(); }));
        size.AddChild(Button("A+", ButtonKind.Secondary, () => { _app.ChangeFontSize(+1); Render(); }));
        size.AddChild(Text("(Ctrl + / Ctrl −)", Small, Faint, wrap: false));
        Toggle("Réduire les animations", P.Settings.ReducedMotion, v => { P.Settings.ReducedMotion = v; _app.ApplyTheme(); });
        _page.AddChild(Text("Fenêtres", Large, Ink, Bold));
        _page.AddChild(Text("Agrandir remplit l'espace de travail entre la barre du haut et le bandeau. Plein écran (le bouton aux quatre coins, ou F11) cache aussi la barre et le bandeau ; Échap revient au bureau. Super + flèches ancre une fenêtre à gauche, à droite ou l'agrandit, Alt + Tab passe d'une fenêtre à l'autre.", Body, Ink));
    }

    private void Guidance()
    {
        _page.AddChild(Text("S'applique aux prochaines missions. La mission en cours garde son niveau.", Small, Muted));
        foreach (var level in Enum.GetValues<GuidanceLevel>())
        {
            var l = level;
            var b = Button(level.Label(), level == P.Guidance ? ButtonKind.Primary : ButtonKind.Secondary, () => { P.Guidance = l; Changed(desktop: true); Render(); });
            b.Name = "Guidance" + level;
            b.Alignment = HorizontalAlignment.Left;
            _page.AddChild(b);
            _page.AddChild(Text(level.Description(), Small, Muted));
        }
    }

    private void Session()
    {
        _page.AddChild(Text("Verrouillage automatique", Large, Ink, Bold));
        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 8);
        _page.AddChild(row);
        foreach (var minutes in new[] { 0, 5, 10, 20, 30 })
        {
            var m = minutes;
            var b = Button(m == 0 ? "Jamais" : $"{m} min", P.Settings.LockAfterMinutes == m ? ButtonKind.Primary : ButtonKind.Secondary,
                () => { P.Settings.LockAfterMinutes = m; Changed(); Render(); });
            b.Name = "Lock" + m;
            row.AddChild(b);
        }
        _page.AddChild(Text("Indicatif", Large, Ink, Bold));
        var name = new HBoxContainer();
        name.AddThemeConstantOverride("separation", 8);
        _page.AddChild(name);
        var field = new LineEdit { Text = P.Callsign, PlaceholderText = "KERA-7", MaxLength = 20, CustomMinimumSize = new Vector2(240, 0) };
        name.AddChild(field);
        var status = Text("", Small, Faint, wrap: false);
        name.AddChild(Button("Renommer", ButtonKind.Secondary, () =>
        {
            var clean = OperatorCard.CleanCallsign(field.Text);
            if (clean.Length < 2) { status.Text = "2 caractères au moins : lettres, chiffres, - ou _."; return; }
            P.Callsign = clean;
            Changed(desktop: true);
            status.Text = "Indicatif enregistré.";
        }));
        name.AddChild(status);
        _page.AddChild(Text("Ton indicatif nomme ton poste (poste-kera-7) et ta carte d'opérateur.", Small, Muted));
        _page.AddChild(Text("Clavier : " + P.Settings.Keyboard, Body, Muted));
        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 8);
        _page.AddChild(actions);
        actions.AddChild(Button("Verrouiller", ButtonKind.Secondary, _app.Lock));
        actions.AddChild(Button("Redémarrer", ButtonKind.Secondary, _app.Restart));
        actions.AddChild(Button("Éteindre", ButtonKind.Secondary, _app.ShutDown));
    }

    private void SystemPage()
    {
        _page.AddChild(Text($"GHOST/OS {P.OsVersion} « {SystemProgress.Latest(P).Title} » · poste-{(P.Callsign.Length > 0 ? P.Callsign.ToLowerInvariant() : "operateur")}", Body, Ink, Bold));
        _page.AddChild(Text("Mises à jour", Large, Ink, Bold));
        foreach (var u in SystemProgress.Updates)
        {
            var installed = SystemProgress.Unlocked(P, u.Version);
            _page.AddChild(Text($"{(installed ? "✓" : "○")} {u.Version} « {u.Title} »{(installed ? "" : $" · après {u.MissionsDone} dossier(s) clos")}", Body, installed ? Ok : Muted, wrap: false));
            _page.AddChild(Text(string.Join(" ", u.Notes), Small, Faint));
        }
        _page.AddChild(Text("Données", Large, Ink, Bold));
        _page.AddChild(Text("Ta progression est enregistrée automatiquement sur cet ordinateur. Rien n'est envoyé sur Internet.", Small, Muted));
        var confirm = new HBoxContainer { Visible = false };
        confirm.AddThemeConstantOverride("separation", 8);
        var reset = Button("Réinitialiser le profil…", ButtonKind.Quiet, () => confirm.Visible = true);
        _page.AddChild(reset);
        _page.AddChild(confirm);
        confirm.AddChild(Text("Compétences, scores et mission en cours seront effacés.", Small, Danger));
        confirm.AddChild(Button("Annuler", ButtonKind.Secondary, () => confirm.Visible = false));
        confirm.AddChild(Button("Tout effacer", ButtonKind.Danger, _app.ResetProfile));
    }

    private void Toggle(string label, bool value, Action<bool> set)
    {
        var box = new CheckBox { Text = label, ButtonPressed = value };
        box.AddThemeFontSizeOverride("font_size", Body);
        box.Toggled += v => { set(v); _app.Save(); };
        _page.AddChild(box);
    }
}
