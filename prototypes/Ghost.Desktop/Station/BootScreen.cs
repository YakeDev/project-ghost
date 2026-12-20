using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// Starting the station like a computer: firmware self-test, then on the very first run the installation of
/// GHOST/OS (language, keyboard, simulated disk, operator account, level of help, file copy while Echo's
/// transmission plays), a restart, the system boot log and the login screen. A returning operator sees a short
/// firmware screen, the boot log and the login screen. Any key speeds the sequence up; nothing is real.
/// </summary>
public partial class BootScreen : Control
{
    private enum Stage { Firmware, Install, BootLog, Login }

    private static readonly string[] Firmware =
    {
        "NÉON SYSTEMS · Micrologiciel GX-7 v2.07 · 2026-11-30",
        "Processeur : GHOST Core 8 cœurs @ 3,6 GHz",
        "Mémoire : {0} Mo OK",
        "Disque 0 : GHOST-SSD 256 Go (NVMe)",
        "Puce de sécurité TPM 2.0 : présente",
        "Démarrage sécurisé : activé",
        "Réseau : interface isolée · aucun accès extérieur",
        "F2 configuration · F12 menu de démarrage"
    };

    private static readonly string[] Checks =
    {
        "[ OK ] Montage du disque chiffré (AES-256-XTS)",
        "[ OK ] Démarrage du journal système",
        "[ OK ] Pare-feu local · politique « refuser par défaut »",
        "[ OK ] Tunnel vers le réseau GHOST · latence 23 ms",
        "[ OK ] Bac à sable d'entraînement isolé · aucune connexion réelle",
        "[ OK ] Agent SIEM, pare-feu et annuaire synchronisés",
        "[ OK ] Profil opérateur chargé",
        "[ OK ] Session graphique prête"
    };

    private static readonly string[] Copies =
    {
        "Création des partitions · EFI 512 Mo · système 64 Go · /home 191 Go",
        "Chiffrement du disque · clé scellée dans la puce TPM",
        "Copie du noyau GHOST 6.12",
        "Installation de coreutils, grep, sed, awk",
        "Installation de l'agent SIEM ghost-siem",
        "Installation de l'outil d'analyse réseau",
        "Installation du terminal et de l'éditeur de règles",
        "Configuration du pare-feu local",
        "Importation des certificats de l'organisation",
        "Création du compte opérateur",
        "Installation de la messagerie chiffrée",
        "Synchronisation de l'horloge",
        "Nettoyage des fichiers temporaires",
        "Installation terminée"
    };

    private static readonly string[] Transmission =
    {
        "Bienvenue, opérateur.",
        "Il y a quelques jours, l'un de nos analystes a découvert une anomalie dans les systèmes d'une organisation partenaire.",
        "Peu après, certaines informations ont cessé d'être accessibles.",
        "Nous ignorons encore s'il s'agit d'un incident technique ou de quelque chose de beaucoup plus important.",
        "Ce poste est le tien. Avant de te donner accès au dossier, nous devons évaluer tes capacités.",
        "À partir de maintenant, observe tout. Ne suppose rien."
    };

    private static readonly string[] Keyboards = { "AZERTY (France)", "AZERTY (Belgique)", "QWERTY (États-Unis)", "QWERTZ (Suisse)" };
    private static readonly string[] Steps = { "Langue", "Clavier", "Disque", "Compte", "Aide", "Installation" };

    private const string Logo =
        " ██████╗ ██╗  ██╗ ██████╗ ███████╗████████╗\n" +
        "██╔════╝ ██║  ██║██╔═══██╗██╔════╝╚══██╔══╝\n" +
        "██║  ███╗███████║██║   ██║███████╗   ██║   \n" +
        "██║   ██║██╔══██║██║   ██║╚════██║   ██║   \n" +
        "╚██████╔╝██║  ██║╚██████╔╝███████║   ██║   \n" +
        " ╚═════╝ ╚═╝  ╚═╝ ╚═════╝ ╚══════╝   ╚═╝   ";

    private readonly StationApp _app;
    private readonly bool _firstRun;
    private Stage _stage;
    private Control _root = null!;
    private VBoxContainer _lines = null!;
    private Label _skip = null!;
    private int _index, _step;
    private double _timer;
    private bool _fast;
    private bool _installed;

    // Installer
    private VBoxContainer _sidebar = null!;
    private VBoxContainer _page = null!;
    private Button? _primary;
    private ProgressBar? _copyBar;
    private VBoxContainer? _copyLines;
    private RichTextLabel? _echo;
    private float _typed;
    private string _keyboard = Keyboards[0];

    /// <summary>The operator's name on the account page of the installer (for tests).</summary>
    internal LineEdit? CallsignField { get; private set; }

    /// <summary>The button the sequence waits on (Continuer, Redémarrer, Ouvrir la session).</summary>
    internal Button? Primary => _primary;

    public BootScreen(StationApp app)
    {
        _app = app;
        _firstRun = !app.Profile.Onboarded;
        _fast = app.Profile.Settings.ReducedMotion;
        _keyboard = Keyboards.Contains(app.Profile.Settings.Keyboard) ? app.Profile.Settings.Keyboard : Keyboards[0];
    }

    public override void _Ready()
    {
        var black = new ColorRect { Color = new Color(0.01f, 0.015f, 0.025f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(black);
        black.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _root = new Control();
        AddChild(_root);
        _root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _skip = Text("Appuie sur une touche pour accélérer", Small, Faint, wrap: false);
        AddChild(_skip);
        _skip.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _skip.Position = new Vector2(48, -40);
        StartFirmware();
        StationAudio.Play(Cue.Boot);
    }

    // ---------- console stages (firmware, boot log) ----------

    private void Console(int top = 32)
    {
        foreach (var child in _root.GetChildren()) child.QueueFree();
        var margin = new MarginContainer();
        _root.AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride("margin_" + side, 48);
        margin.AddThemeConstantOverride("margin_top", top);
        margin.AddThemeConstantOverride("margin_bottom", 64);
        _lines = new VBoxContainer();
        _lines.AddThemeConstantOverride("separation", 4);
        margin.AddChild(_lines);
        _index = 0;
        _timer = 0;
    }

    private void StartFirmware()
    {
        _stage = Stage.Firmware;
        Console();
        _skip.Visible = true;
    }

    private void StartBootLog()
    {
        _stage = Stage.BootLog;
        _primary = null;
        Console(24);
        var logo = Text(Logo, Math.Min(Large, 18), Accent, Bold, false);
        logo.AddThemeConstantOverride("line_spacing", -6);
        _lines.AddChild(logo);
        _lines.AddChild(Text($"GHOST/OS 4.2 · {Host()} · noyau 6.12-ghost", Body, Muted, wrap: false));
        _lines.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        _skip.Visible = true;
    }

    private string Host() => "poste-" + (string.IsNullOrEmpty(_app.Profile.Callsign) ? "operateur" : _app.Profile.Callsign.ToLowerInvariant());

    public override void _Input(InputEvent e)
    {
        if (_stage is Stage.Install or Stage.Login && !(_step == 5 && !_installed)) return;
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
        switch (_stage)
        {
            case Stage.Firmware:
                var pace = _firstRun ? 0.2 : 0.07;
                if (_timer < pace) break;
                _timer = 0;
                if (_index < Firmware.Length)
                {
                    var text = string.Format(Firmware[_index], "32 768");
                    _lines.AddChild(Text(text, Body, _index == 0 ? Accent : _index == Firmware.Length - 1 ? Faint : Ink, _index == 0 ? Bold : null, false));
                    StationAudio.Play(Cue.Key);
                    _index++;
                }
                else if (++_index > Firmware.Length + 3) AfterFirmware();
                break;
            case Stage.BootLog:
                if (_timer < (_firstRun ? 0.22 : 0.12)) break;
                _timer = 0;
                if (_index < Checks.Length)
                {
                    var line = Text(Checks[_index], Body, Ink, wrap: false);
                    _lines.AddChild(line);
                    StationAudio.Play(Cue.Key);
                    _index++;
                }
                else if (++_index > Checks.Length + 3) ShowLogin();
                break;
            case Stage.Install when _step == 5 && !_installed:
                Copying(delta);
                break;
        }
    }

    private void AfterFirmware()
    {
        if (_firstRun && !_installed) ShowInstaller(0);
        else StartBootLog();
    }

    /// <summary>Skips to the next point where the player has something to do, and focuses its button.</summary>
    internal void Finish()
    {
        switch (_stage)
        {
            case Stage.Firmware:
                AfterFirmware();
                if (_stage == Stage.BootLog) ShowLogin();
                break;
            case Stage.BootLog:
                ShowLogin();
                break;
            case Stage.Install when _step == 5 && !_installed:
                _typed = 1e6f;
                _index = Copies.Length;
                Copying(0);
                break;
        }
    }

    // ---------- installer ----------

    /// <summary>Opens one page of the installer (screenshots).</summary>
    internal void ShowStep(int step) => ShowInstaller(Math.Clamp(step, 0, Steps.Length - 1));

    private void ShowInstaller(int step)
    {
        _stage = Stage.Install;
        _skip.Visible = false;
        foreach (var child in _root.GetChildren()) child.QueueFree();
        var center = new CenterContainer();
        _root.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var size = GetViewportRect().Size;
        var window = new PanelContainer
        {
            CustomMinimumSize = new Vector2(Math.Min(980, size.X - 48), Math.Min(600, size.Y - 48))
        };
        window.AddThemeStyleboxOverride("panel", Box(Surface, LineBright, padding: 0));
        center.AddChild(window);
        var frame = new VBoxContainer();
        frame.AddThemeConstantOverride("separation", 0);
        window.AddChild(frame);

        var title = new PanelContainer();
        title.AddThemeStyleboxOverride("panel", Flat(PanelRaised, 10));
        frame.AddChild(title);
        var titleRow = new HBoxContainer();
        title.AddChild(titleRow);
        titleRow.AddChild(Text("Installation de GHOST/OS 4.2", Body, Ink, Bold, false));
        titleRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        titleRow.AddChild(Text("support d'installation · simulé", Small, Faint, wrap: false));

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 0);
        frame.AddChild(body);
        var side = new PanelContainer { CustomMinimumSize = new Vector2(220, 0) };
        side.AddThemeStyleboxOverride("panel", Flat(Abyss, 20));
        body.AddChild(side);
        _sidebar = new VBoxContainer();
        _sidebar.AddThemeConstantOverride("separation", 10);
        side.AddChild(_sidebar);
        var mark = Text("GHOST", Large, Accent, Bold, false);
        _sidebar.AddChild(mark);
        _sidebar.AddChild(new Control { CustomMinimumSize = new Vector2(0, 6) });
        for (var i = 0; i < Steps.Length; i++)
        {
            var done = i < step;
            var current = i == step;
            var label = Text($"{(done ? "✓" : current ? "›" : "·")}  {Steps[i]}", Body, done ? Ok : current ? Accent : Faint, current ? Bold : Regular, false);
            _sidebar.AddChild(label);
        }

        var content = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var s in new[] { "left", "right", "top", "bottom" }) content.AddThemeConstantOverride("margin_" + s, 28);
        body.AddChild(content);
        _page = new VBoxContainer();
        _page.AddThemeConstantOverride("separation", 14);
        content.AddChild(_page);

        _step = step;
        _primary = null;
        CallsignField = null;
        switch (step)
        {
            case 0: LanguagePage(); break;
            case 1: KeyboardPage(); break;
            case 2: DiskPage(); break;
            case 3: AccountPage(); break;
            case 4: GuidancePage(); break;
            default: CopyPage(); break;
        }
        if (_primary is not null) Reveal(_primary);
        StationAudio.Play(Cue.Open);
    }

    private void Heading(string title, string intro)
    {
        _page.AddChild(Text(title, Large, Ink, Bold));
        _page.AddChild(Text(intro, Body, Muted));
    }

    private void Footer(string label, Action next, bool back = true)
    {
        _page.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _page.AddChild(row);
        if (back && _step > 0) row.AddChild(Button("‹ Retour", ButtonKind.Quiet, () => ShowInstaller(_step - 1)));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _primary = Button(label, ButtonKind.Primary, next, 200);
        row.AddChild(_primary);
    }

    private Button Option(Container parent, string text, string detail, bool selected, Action pick, bool enabled = true)
    {
        var b = Button((selected ? "◉  " : "○  ") + text + (detail.Length > 0 ? "   ·  " + detail : ""), selected ? ButtonKind.Secondary : ButtonKind.Quiet, pick);
        b.Alignment = HorizontalAlignment.Left;
        b.Disabled = !enabled;
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        parent.AddChild(b);
        return b;
    }

    private void LanguagePage()
    {
        var logo = Text(Logo, 12, Accent, Bold, false);
        logo.AddThemeConstantOverride("line_spacing", -5);
        _page.AddChild(logo);
        Heading("Bienvenue", "Ce support va installer GHOST/OS sur ton poste d'analyste. Choisis la langue du système.");
        Option(_page, "Français", "France, Belgique, Canada, Afrique francophone", true, () => { });
        Option(_page, "English", "bientôt disponible", false, () => { }, enabled: false);
        Footer("Continuer  ›", () => ShowInstaller(1));
    }

    private void KeyboardPage()
    {
        Heading("Disposition du clavier", "Choisis la disposition qui correspond à ton clavier. Le terminal l'utilisera pour les raccourcis.");
        foreach (var layout in Keyboards)
            Option(_page, layout, "", layout == _keyboard, () => { _keyboard = layout; ShowInstaller(1); });
        var test = new LineEdit { PlaceholderText = "Tape ici pour essayer ton clavier : é è à ç @ | ~", CustomMinimumSize = new Vector2(0, 38) };
        _page.AddChild(test);
        Footer("Continuer  ›", () =>
        {
            _app.Profile.Settings.Keyboard = _keyboard;
            ShowInstaller(2);
        });
    }

    private void DiskPage()
    {
        Heading("Disque d'installation", "GHOST/OS utilisera tout le disque virtuel du poste. Rien n'est écrit sur ton vrai disque : tout est simulé.");
        var disk = new PanelContainer();
        disk.AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 14));
        _page.AddChild(disk);
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        disk.AddChild(col);
        col.AddChild(Text("Disque 0 · GHOST-SSD · 256 Go · NVMe", Body, Ink, Bold, false));
        var bar = new HBoxContainer { CustomMinimumSize = new Vector2(0, 26) };
        bar.AddThemeConstantOverride("separation", 2);
        col.AddChild(bar);
        foreach (var (ratio, color, name) in new[] { (1, Muted, "EFI"), (25, Accent, "système"), (74, Ok, "/home") })
        {
            var part = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
            part.AddThemeStyleboxOverride("panel", Flat(color.Darkened(0.45f), 4));
            part.AddChild(Text(ratio > 5 ? name : "", Small, Ink, wrap: false));
            bar.AddChild(part);
        }
        col.AddChild(Text("EFI 512 Mo  ·  système 64 Go  ·  /home 191 Go (tes dossiers et tes preuves)", Small, Muted));
        var encrypt = new CheckBox { Text = "Chiffrer le disque (obligatoire sur un poste d'analyste)", ButtonPressed = true, Disabled = true };
        _page.AddChild(encrypt);
        _page.AddChild(Text("Pourquoi ? Un poste d'analyste contient des preuves et des identifiants de clients. S'il est volé, le chiffrement les protège.", Small, Faint));
        Footer("Installer sur ce disque  ›", () => ShowInstaller(3));
    }

    private void AccountPage()
    {
        Heading("Compte opérateur", "Choisis ton indicatif. Il signe tes rapports, apparaît sur ta carte d'opérateur et nomme ton poste.");
        _page.AddChild(Text("Indicatif", Small, Muted, Bold));
        var field = new LineEdit
        {
            PlaceholderText = "ex. KERA-7", MaxLength = OperatorCard.MaxCallsign, CustomMinimumSize = new Vector2(0, 40),
            Text = _app.Profile.Callsign
        };
        field.AddThemeFontSizeOverride("font_size", Large);
        _page.AddChild(field);
        CallsignField = field;
        var host = Text("", Body, Faint, wrap: false);
        _page.AddChild(host);
        _page.AddChild(Text("Lettres, chiffres, tiret. Pas ton vrai nom : un analyste protège aussi sa propre identité.", Small, Faint));
        Footer("Créer le compte  ›", () =>
        {
            var clean = OperatorCard.CleanCallsign(field.Text);
            if (clean.Length < 2) { field.GrabFocus(); StationAudio.Play(Cue.Error); return; }
            _app.Profile.Callsign = clean;
            ShowInstaller(4);
        });
        void Update(string text)
        {
            var clean = OperatorCard.CleanCallsign(text);
            host.Text = clean.Length < 2 ? "Au moins 2 caractères." : $"Nom du poste : poste-{clean.ToLowerInvariant()}";
            if (_primary is not null) _primary.Disabled = clean.Length < 2;
        }
        field.TextChanged += Update;
        field.TextSubmitted += _ => _primary?.EmitSignal(BaseButton.SignalName.Pressed);
        Update(field.Text);
        field.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void GuidancePage()
    {
        Heading("As-tu déjà utilisé un terminal Linux ?", "Choisis ton niveau d'aide. Tu pourras le changer dans les réglages.");
        var choices = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        choices.AddThemeConstantOverride("separation", 12);
        _page.AddChild(choices);
        foreach (var (answer, level) in new[] { ("Jamais", GuidanceLevel.Recrue), ("Un peu", GuidanceLevel.Operateur), ("Tous les jours", GuidanceLevel.Expert) })
        {
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", Box(PanelRaised, LineBright, padding: 14));
            var col = new VBoxContainer();
            card.AddChild(col);
            col.AddChild(Text(answer.ToUpperInvariant(), Large, Accent, Bold));
            col.AddChild(Text("Niveau " + level.Label(), Small, Muted, Bold));
            col.AddChild(Text(level.Description(), Small, Ink));
            col.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
            var go = Button("Choisir " + level.Label(), level == GuidanceLevel.Recrue ? ButtonKind.Primary : ButtonKind.Secondary, () =>
            {
                _app.Profile.Guidance = level;
                ShowInstaller(5);
            });
            col.AddChild(go);
            choices.AddChild(card);
            if (level == GuidanceLevel.Recrue) _primary = go;
        }
        var back = Button("‹ Retour", ButtonKind.Quiet, () => ShowInstaller(3));
        back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _page.AddChild(back);
    }

    private void CopyPage()
    {
        Heading("Installation en cours", "Ne coupe pas ton poste. Pendant ce temps, un message t'attend.");
        _copyBar = new ProgressBar { MaxValue = Copies.Length, ShowPercentage = true, CustomMinimumSize = new Vector2(0, 18) };
        _page.AddChild(_copyBar);
        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 16);
        _page.AddChild(split);
        var log = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1f, ClipContents = true };
        log.AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 10));
        split.AddChild(log);
        _copyLines = new VBoxContainer();
        _copyLines.AddThemeConstantOverride("separation", 2);
        log.AddChild(_copyLines);
        var message = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.2f };
        message.AddThemeStyleboxOverride("panel", Box(PanelRaised, AccentDim, padding: 14));
        split.AddChild(message);
        _echo = new RichTextLabel { BbcodeEnabled = true, FitContent = false, ScrollActive = false, VisibleCharacters = 0,
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _echo.AddThemeFontSizeOverride("normal_font_size", Small + 1);
        _echo.AddThemeFontSizeOverride("bold_font_size", Body);
        _echo.Text = $"[color=#{Hex(Accent)}][b]TRANSMISSION · ECHO[/b][/color]\n\n" + string.Join("\n\n", Transmission);
        message.AddChild(_echo);
        _page.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        _skip.Visible = true;
        _index = 0;
        _typed = 0;
        _timer = 0;
        _installed = false;
    }

    private void Copying(double delta)
    {
        if (_copyBar is null || _copyLines is null || _echo is null) return;
        _typed += (float)delta * (_fast ? 500 : 45);
        _echo.VisibleCharacters = (int)_typed;
        // The copy follows the message, so the player has time to read it, and ends a moment after it.
        var target = Math.Min(Copies.Length, (int)(Copies.Length * Math.Min(1f, _typed / Math.Max(1, _echo.GetTotalCharacterCount() + 60))));
        while (_index < target)
        {
            var copied = Text((_index == Copies.Length - 1 ? "✓ " : "  ") + Copies[_index], Small, _index == Copies.Length - 1 ? Ok : Muted, wrap: false);
            copied.ClipText = true;
            copied.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            _copyLines.AddChild(copied);
            while (_copyLines.GetChildCount() > 14) _copyLines.GetChild(0).Free();
            StationAudio.Play(Cue.Key);
            _index++;
        }
        _copyBar.Value = _index;
        if (_index < Copies.Length) return;
        _echo.VisibleCharacters = -1;
        _installed = true;
        _skip.Visible = false;
        _app.Profile.Onboarded = true;
        _app.Save();
        var row = new HBoxContainer();
        _page.AddChild(row);
        row.AddChild(Text("GHOST/OS est installé. Retire le support et redémarre.", Body, Ok, Bold));
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _primary = Button("Redémarrer maintenant  ›", ButtonKind.Primary, Restart, 260);
        row.AddChild(_primary);
        StationAudio.Play(Cue.Success);
        Reveal(_primary);
    }

    private void Restart()
    {
        StationAudio.Play(Cue.Boot);
        _fast = _app.Profile.Settings.ReducedMotion;
        StartBootLog();
    }

    // ---------- login ----------

    private void ShowLogin()
    {
        _stage = Stage.Login;
        _skip.Visible = false;
        foreach (var child in _root.GetChildren()) child.QueueFree();
        var login = new SessionScreen(_app, locked: false, _app.ShowDesktop);
        _root.AddChild(login);
        login.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _primary = login.Open;
    }

    private async void Reveal(Button button)
    {
        // A hidden button cannot take focus. Wait for the new page to finish layout.
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(button) || !button.IsVisibleInTree() || IsQueuedForDeletion()) return;
        if (CallsignField is null || !CallsignField.HasFocus()) button.GrabFocus();
    }
}

/// <summary>
/// The login screen after boot, and the lock screen after a pause: clock, date, the operator's account and one
/// button to open (or unlock) the session. No password: the station is a game, not a vault.
/// </summary>
public partial class SessionScreen : Control
{
    private readonly StationApp _app;
    private readonly bool _locked;
    private readonly Action _open;
    private Label _clock = null!;
    private Label _date = null!;
    private double _tick;

    public Button Open { get; private set; } = null!;

    public SessionScreen(StationApp app, bool locked, Action open)
    {
        _app = app;
        _locked = locked;
        _open = open;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var shade = new ColorRect { Color = new Color(0.015f, 0.025f, 0.045f, _locked ? 0.975f : 1f), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var col = new VBoxContainer { CustomMinimumSize = new Vector2(380, 0) };
        col.AddThemeConstantOverride("separation", 10);
        center.AddChild(col);
        _clock = Text("", Title + 26, Ink, Light, false);
        _clock.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(_clock);
        _date = Text("", Body, Muted, wrap: false);
        _date.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(_date);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 28) });

        var callsign = string.IsNullOrEmpty(_app.Profile.Callsign) ? "Opérateur" : _app.Profile.Callsign;
        var avatar = new PanelContainer { CustomMinimumSize = new Vector2(84, 84), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        var round = Box(PanelRaised, Accent, 2, 42, 0);
        round.SetCornerRadiusAll(42);
        avatar.AddThemeStyleboxOverride("panel", round);
        var initial = Text(callsign[..1], Title, Accent, Bold, false);
        initial.HorizontalAlignment = HorizontalAlignment.Center;
        initial.VerticalAlignment = VerticalAlignment.Center;
        avatar.AddChild(initial);
        col.AddChild(avatar);
        var name = Text(callsign, Large, Ink, Bold, false);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(name);
        var host = Text($"{(_locked ? "Session verrouillée" : "Niveau " + _app.Profile.Guidance.Label())} · poste-{(string.IsNullOrEmpty(_app.Profile.Callsign) ? "operateur" : _app.Profile.Callsign.ToLowerInvariant())}", Small, Faint, wrap: false);
        host.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(host);
        col.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        Open = Button(_locked ? "Déverrouiller  ›" : "Ouvrir la session  ›", ButtonKind.Primary, () =>
        {
            StationAudio.Play(Cue.Confirm);
            _open();
        }, 260);
        Open.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        col.AddChild(Open);
        var hint = Text("Entrée pour continuer", Small, Faint, wrap: false);
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        col.AddChild(hint);

        var power = new HBoxContainer();
        AddChild(power);
        power.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        power.GrowHorizontal = GrowDirection.Begin;
        power.GrowVertical = GrowDirection.Begin;
        power.Position += new Vector2(-24, -24);
        power.AddChild(Button("Éteindre", ButtonKind.Quiet, _app.ShutDown));
        UpdateClock();
        Open.CallDeferred(Control.MethodName.GrabFocus);
    }

    public override void _Process(double delta)
    {
        if ((_tick += delta) < 1) return;
        _tick = 0;
        UpdateClock();
    }

    private static readonly string[] Days = { "dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi" };
    private static readonly string[] Months = { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };

    /// <summary>"dimanche 20 décembre 2026", without depending on the system's culture data.</summary>
    public static string FrenchDate(DateTime date) => $"{Days[(int)date.DayOfWeek]} {date.Day} {Months[date.Month - 1]} {date.Year}";

    private void UpdateClock()
    {
        var now = DateTime.Now;
        _clock.Text = now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        _date.Text = FrenchDate(now);
    }
}
