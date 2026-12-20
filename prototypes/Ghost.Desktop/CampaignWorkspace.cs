using Godot;
using Ghost.Core.Missions;
using Ghost.Core.Presentation;
using Ghost.Core.World;
using Ghost.ConsolePrototype;

namespace Ghost.Desktop;

/// <summary>Experimental campaign front end. All domain mutations go through GenesisCampaign.</summary>
public partial class CampaignWorkspace : Control
{
    private GenesisCampaign _campaign = new();
    private CampaignStore _store = null!, _legacyStore = null!;
    private VBoxContainer _page = null!, _scrollPage = null!, _terminalPage = null!;
    private ScrollContainer _contentScroll = null!;
    private Label _guideLabel = null!;
    private Button _guideButton = null!;
    private bool _french = true;
    private Label _context = null!, _status = null!;
    private OptionButton _navigation = null!;
    private readonly WorkspaceNavigation _desktop = new();
    private VBoxContainer _dock = null!, _side = null!;
    private ScrollContainer _dockScroll = null!, _taskScroll = null!;
    private HBoxContainer _tasks = null!;
    private Label _windowTitle = null!, _sideContext = null!, _alertsLabel = null!, _sideObjectives = null!;
    private ScrollContainer _sideScroll = null!;
    private Button _postButton = null!;
    private Button _closeApp = null!, _notificationButton = null!;
    private ProgressBar _progress = null!;
    private bool _ready;
    private MarginContainer _shellRoot = null!;
    private string _terminalDraft = "", _terminalMission = "";
    private string _mission = "GEN-01", _view = "Mission Board";
    private readonly Queue<string> _transcript = new();
    private readonly List<string> _history = new();
    private readonly Dictionary<string, string> _draftFields = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _draftChoices = new(StringComparer.Ordinal);
    private int _historyIndex;
    private int _fontSize = 16;
    private int _terminalTheme;
    private bool _dirty;
    private readonly string[] _views = WorkspaceNavigation.Apps.Select(a => a.Name).ToArray();
    private static readonly Color Ink = Color.FromHtml("#E8F0F5"), Accent = Color.FromHtml("#63E6D4"),
        Muted = Color.FromHtml("#A6B8C8"), Surface = Color.FromHtml("#101923");

    public override void _Ready()
    {
        ReadSignalPreferences();
        Theme = DesktopTheme();
        if (OS.HasFeature("mobile")) _desktop.SetPreference(LayoutPreference.Compact);
        var backdrop = new ColorRect { Color = Color.FromHtml("#080D13"), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var margin = new MarginContainer();
        _shellRoot = margin;
        AddChild(margin); margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + side, 12);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 6); margin.AddChild(root);
        var top = new HBoxContainer(); root.AddChild(top);
        var brand = Text("GHOST // SIGNAL", 18, Accent); brand.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(brand);
        _notificationButton = new Button { Text = "Alerts", CustomMinimumSize = new Vector2(64, 48) };
        top.AddChild(_notificationButton); _notificationButton.Pressed += () => ShowPage("Notifications");
        _context = Text("", 12, Muted); root.AddChild(_context);
        var zones = new HBoxContainer(); zones.AddThemeConstantOverride("separation", 6); root.AddChild(zones);
        Action(zones, "01 / HQ", () => ShowPage("Mission Board"));
        Action(zones, "02 / OPS", OpenOperations);
        _postButton = new Button { Text = "03 / POSTE", CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        zones.AddChild(_postButton);
        _postButton.Pressed += () =>
        {
            var active = _campaign.Missions().FirstOrDefault(m => m.Phase == MissionPhase.Active);
            if (active is null) { OpenOperations(); return; }
            _mission = active.Mandate.Id; ShowPage(SignalExperience.PrimaryTool(_mission));
        };
        _navigation = new OptionButton { CustomMinimumSize = new Vector2(0, 48) };
        foreach (var view in _views) _navigation.AddItem(view);
        root.AddChild(_navigation);
        _navigation.ItemSelected += i => ShowPage(_views[(int)i]);

        var workArea = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        workArea.AddThemeConstantOverride("separation", 10); root.AddChild(workArea);
        _dockScroll = new ScrollContainer { CustomMinimumSize = new Vector2(64, 0),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        workArea.AddChild(_dockScroll);
        _dock = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _dock.AddThemeConstantOverride("separation", 4); _dockScroll.AddChild(_dock);
        var frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        frame.AddThemeStyleboxOverride("panel", Style(Color.FromHtml("#080D13"))); workArea.AddChild(frame);
        var window = new VBoxContainer(); window.AddThemeConstantOverride("separation", 8); frame.AddChild(window);
        var titleBar = new HBoxContainer(); window.AddChild(titleBar);
        _windowTitle = Text("", 17, Accent); _windowTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        titleBar.AddChild(_windowTitle);
        _closeApp = new Button { Text = "Close", CustomMinimumSize = new Vector2(64, 48) };
        titleBar.AddChild(_closeApp);
        _closeApp.Pressed += () => { if (_desktop.Close(_desktop.Active)) ShowPage(_desktop.Active); };
        var guideBar = new HBoxContainer(); window.AddChild(guideBar);
        _guideLabel = Text("", 14, Muted); _guideLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        guideBar.AddChild(_guideLabel);
        _guideButton = new Button { Text = "Objectifs", CustomMinimumSize = new Vector2(0, 40) };
        guideBar.AddChild(_guideButton);
        _guideButton.Pressed += () =>
        {
            var active = _campaign.Missions().FirstOrDefault(m => m.Phase == MissionPhase.Active);
            if (active is not null) _mission = active.Mandate.Id;
            ShowPage("Workspace");
        };
        _contentScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        window.AddChild(_contentScroll);
        _scrollPage = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scrollPage.AddThemeConstantOverride("separation", 8); _contentScroll.AddChild(_scrollPage);
        _terminalPage = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, Visible = false };
        window.AddChild(_terminalPage);
        _page = _scrollPage;
        _sideScroll = new ScrollContainer { CustomMinimumSize = new Vector2(256, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        workArea.AddChild(_sideScroll);
        _side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _side.AddThemeConstantOverride("separation", 8); _sideScroll.AddChild(_side);
        _side.AddChild(Text("01 / OPERATOR STATUS", 13, Accent));
        _sideContext = Text("", 15, Ink); _side.AddChild(_sideContext);
        _progress = new ProgressBar { MinValue = 0, MaxValue = 500, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) };
        _side.AddChild(_progress);
        _alertsLabel = Text("", 13, Muted); _side.AddChild(_alertsLabel);
        _side.AddChild(Text("02 / OBJECTIVES", 13, Accent));
        _sideObjectives = Text("", 14, Ink); _side.AddChild(_sideObjectives);
        Action(_side, "Current mission", () => ShowPage("Workspace"));
        Action(_side, "Evidence journal", () => ShowPage("Evidence Journal"));
        Action(_side, "Notifications", () => ShowPage("Notifications"));
        _taskScroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 60),
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
        root.AddChild(_taskScroll);
        _tasks = new HBoxContainer(); _tasks.AddThemeConstantOverride("separation", 5); _taskScroll.AddChild(_tasks);
        _status = Text("SIGNAL // Charge ta sauvegarde ou commence une opération.", 12, Muted);
        root.AddChild(_status);
        var footer = new HBoxContainer(); root.AddChild(footer);
        Action(footer, "Save / Sauvegarder", () => Confirm("Replace local campaign checkpoint?", Save));
        Action(footer, "Load / Charger", () => Confirm("Replace current campaign and discard unsaved edits?", Load));
        _store = new CampaignStore(ProjectSettings.GlobalizePath("user://signal-campaign"));
        _legacyStore = new CampaignStore(ProjectSettings.GlobalizePath("user://genesis-campaign"));
        _ready = true;
        Resized += UpdateLayout;
        ShowPage("Mission Board");
        UpdateLayout();
        GD.Print("GHOST_ALPHA_READY");
        ShowSignalIntro();
    }

    private CampaignMissionView Selected() => _campaign.Missions().Single(m => m.Mandate.Id == _mission);
    private bool Active => Selected().Phase == MissionPhase.Active;
    private bool ActiveFirst => _mission == "GEN-01" && Active;
    private bool ActiveAtlas => _mission == "GEN-02" && Active;

    private void ShowPage(string view)
    {
        if (!_desktop.Open(view)) return;
        _view = view;
        _navigation.Select(Array.IndexOf(_views, view));
        _windowTitle.Text = AppLabel(view);
        _closeApp.Disabled = view == "Mission Board";
        RefreshNavigation();
        foreach (var page in new[] { _scrollPage, _terminalPage })
            foreach (var child in page.GetChildren()) { page.RemoveChild(child); child.QueueFree(); }
        _contentScroll.Visible = view != "Terminal";
        _terminalPage.Visible = view == "Terminal";
        _page = view == "Terminal" ? _terminalPage : _scrollPage;
        _contentScroll.ScrollVertical = 0;
        UpdateContext();
        UpdateLayout();
        switch (view)
        {
            case "Mission Board": Board(); break;
            case "Workspace": Workspace(); break;
            case "Inbox": Inbox(); break;
            case "Terminal": Terminal(); break;
            case "Files": Files(); break;
            case "Network Atlas": Network(); break;
            case "Event Viewer": Events(); break;
            case "Evidence Journal": Evidence(); break;
            case "Report Desk": Report(); break;
            case "Debrief": Debrief(); break;
            case "Settings": Settings(); break;
            case "Recovery": Recovery(); break;
            case "Notifications": Notifications(); break;
            case "Echo Mentor": MentorPage(); break;
            case "Knowledge": KnowledgePage(); break;
            case "Operations": OperationsPage(); break;
        }
    }

    private void UpdateContext()
    {
        _context.Text = $"{SignalExperience.StageFor(_view).ToString().ToUpperInvariant()} / 2026 / OFFLINE / SIMULATION | {_mission} | {Selected().Phase} | {_campaign.Experience} XP"
            + (_dirty ? " | Unsaved" : "");
        var profile = _campaign.Profile();
        var active = _campaign.Missions().FirstOrDefault(m => m.Phase == MissionPhase.Active);
        _sideContext.Text = $"{profile.Rank}\n{profile.CompletedMandates}/{profile.TotalMandates} completed\n{profile.Experience} XP\nActive: {active?.Mandate.Id ?? "None"}\nSelected: {_mission}";
        var unread = _campaign.Inbox().Count(m => !m.Read);
        _notificationButton.Text = $"Alerts ({unread})";
        _progress.Value = profile.Experience;
        var guide = MissionOnboarding.Build(_campaign, active?.Mandate.Id ?? _mission, _french);
        _guideLabel.Text = guide.Next is { } step
            ? $"{L("Objectif suivant", "Next objective")}: {step.Title}"
            : L("Consulter le mandat", "Review the mandate");
        _guideButton.Text = L("Objectifs", "Objectives");
        _postButton.Disabled = active is null;
        _sideObjectives.Text = guide.Detailed && guide.Steps.Count > 0
            ? string.Join("\n\n", guide.Steps.Select(s => (s.Done ? "[OK] " : "[..] ") + s.Title))
            : guide.Goal;
        _alertsLabel.Text = $"{unread} unread messages\n" +
            (_dirty ? "Campaign changes not saved." : "No unsaved campaign actions.");
    }

    private void UpdateLayout()
    {
        if (!_ready) return;
        var layout = _desktop.LayoutFor(Size.X);
        var workstation = SignalExperience.StageFor(_view) == SignalStage.Workstation;
        _dockScroll.Visible = workstation && layout != WorkspaceLayout.Compact;
        _navigation.Visible = workstation && layout == WorkspaceLayout.Compact;
        _sideScroll.Visible = workstation && layout == WorkspaceLayout.Wide;
        // The icon dock or compact selector already exposes tools. Reserve height for investigations.
        _taskScroll.Visible = false;
    }

    private void RefreshNavigation()
    {
        foreach (var child in _dock.GetChildren()) { _dock.RemoveChild(child); child.QueueFree(); }
        foreach (var child in _tasks.GetChildren()) { _tasks.RemoveChild(child); child.QueueFree(); }
        var snapshot = _desktop.Snapshot();
        for (int i = 0; i < _views.Length; i++) _navigation.SetItemText(i, AppLabel(_views[i]));
        var tools = SignalExperience.ToolsFor(_mission);
        foreach (var name in tools)
        {
            var icon = SignalIcon(name);
            var button = new Button { Text = icon is null ? AppLabel(name) : "", TooltipText = AppLabel(name),
                CustomMinimumSize = new Vector2(48, 44), ToggleMode = true, ButtonPressed = snapshot.Active == name };
            if (icon is not null) { button.Icon = icon; button.IconAlignment = HorizontalAlignment.Center; }
            button.Pressed += () => ShowPage(name);
            _dock.AddChild(button);
        }
        foreach (var name in snapshot.OpenApps.Where(tools.Contains))
        {
            var button = new Button { Text = AppLabel(name), TooltipText = name,
                CustomMinimumSize = new Vector2(76, 48), ToggleMode = true, ButtonPressed = snapshot.Active == name };
            button.Pressed += () => ShowPage(name);
            _tasks.AddChild(button);
        }
    }

    private void Notifications()
    {
        var card = Section("Local notification center");
        var unread = _campaign.Inbox().Where(m => !m.Read).ToArray();
        card.AddChild(Text($"{unread.Length} unread message(s)", _fontSize, Ink));
        foreach (var message in unread)
            card.AddChild(Text($"{message.Sender} / {message.Subject}", _fontSize, Muted));
        Action(card, "Open inbox", () => ShowPage("Inbox"));
        var operations = Section("Campaign status");
        var active = _campaign.Missions().FirstOrDefault(m => m.Phase == MissionPhase.Active);
        operations.AddChild(Text(active is null ? "No active mandate." : $"Active: {active.Mandate.Id} / {active.Mandate.Title}", _fontSize, Ink));
        if (active is not null)
            Action(operations, "Resume active mandate", () => { _mission = active.Mandate.Id; ShowPage("Workspace"); });
        operations.AddChild(Text(_dirty ? "Unsaved campaign actions." : "No unsaved committed actions.", _fontSize, Muted));
        Action(operations, "Recovery", () => ShowPage("Recovery"));
        if (_campaign.AtlasState().Phase != MissionPhase.Available)
        {
            var events = Section("Simulated system activity");
            foreach (var entry in _campaign.Events().TakeLast(5).Reverse())
                events.AddChild(Text($"T{entry.Tick:D4} / {entry.Summary}", _fontSize, Ink));
            if (_campaign.Events().Count == 0) events.AddChild(Text("No events recorded.", _fontSize, Muted));
            Action(events, "Open Network Atlas", () => { _mission = "GEN-02"; ShowPage("Network Atlas"); });
        }
    }

    private CampaignResult Apply(CampaignAction action)
    {
        var result = _campaign.Apply(action);
        if (result.Success) _dirty = true;
        _status.Text = result.Message;
        if (!result.Success) PlaySignal("warning");
        else if (action.Kind == CampaignActionKind.ResolveContract) PlaySignal("success");
        else if (action.Kind == CampaignActionKind.Accept || action.Kind == CampaignActionKind.RecordEvidence || action.Kind == CampaignActionKind.ReadMessage) PlaySignal("message");
        UpdateContext();
        return result;
    }

    private CampaignAction Cmd(CampaignActionKind kind, string? target = null, string? note = null) =>
        new(_mission, kind, Target: target, Note: note);

    private void Board()
    {
        var recommended = _campaign.RecommendedMission();
        var start = Section("GHOST HQ / THE INVISIBLE WAR");
        start.AddChild(Text("CHAPTER I / GENESIS / 2026", 13, Muted));
        AddSignalMark(start);
        start.AddChild(Text(SignalExperience.Hook(recommended.MissionId ?? _mission, _french), 26, Ink));
        if (recommended.MissionId is { } target)
            PrimaryAction(start, L("Ouvrir le dossier opérationnel →", "Open operation file →"), () => { _mission = target; ShowPage("Workspace"); });
        var ops = Section(L("OPÉRATIONS PRATIQUES", "HANDS-ON OPERATIONS"));
        ops.AddChild(Text(L("OP-01 Night Shift : une attaque SSH à reconstituer dans les journaux. Nouvelle à chaque partie.",
            "OP-01 Night Shift: reconstruct an SSH attack from the logs. Different every run."), _fontSize, Ink));
        Action(ops, L("Ouvrir les opérations", "Open operations"), () => ShowPage("Operations"));
        var profile = _campaign.Profile();
        var profileCard = Section("Operator profile / " + profile.Rank);
        profileCard.AddChild(Text($"{profile.CompletedMandates}/{profile.TotalMandates} mandates acknowledged | {profile.Experience} XP", _fontSize, Ink));
        profileCard.AddChild(Text("Training tier: " + profile.AuthorizationTier, _fontSize, Muted));
        if (profile.FollowUpPriority is not null)
            profileCard.AddChild(Text("Follow-up preference: " + profile.FollowUpPriority, _fontSize, Muted));
        Action(profileCard, $"Inbox / {_campaign.Inbox().Count(m => !m.Read)} unread", () => ShowPage("Inbox"));
        var dossier = Section(L("Dossier opérateur", "Operator dossier"));
        var dossierRow = new HBoxContainer(); dossier.AddChild(dossierRow);
        Action(dossierRow, L("Carrière", "Career"), () => ShowPage("Knowledge"));
        Action(dossierRow, L("Réglages", "Settings"), () => ShowPage("Settings"));
        Action(dossierRow, L("Sauvegarde", "Recovery"), () => ShowPage("Recovery"));
        Action(dossier, L("Importer ma progression Genesis", "Import my Genesis progress"), ImportLegacy);
        foreach (var file in SignalStory.Dossiers(_campaign, _french))
        {
            var card = Section($"{file.MissionId} / {file.Title}");
            if (file.Hook is { } hook) card.AddChild(Text(hook, _fontSize, Ink));
            card.AddChild(Text(file.Completed ? L("MANDAT VALIDÉ", "MANDATE VALIDATED") :
                file.Available ? L("AUTORISATION ACCORDÉE", "AUTHORIZATION GRANTED") : L("ACCÈS RESTREINT", "RESTRICTED ACCESS"), 12, Muted));
            if (file.Available)
                Action(card, L("Ouvrir le dossier", "Open dossier"), () => { _mission = file.MissionId; ShowPage("Workspace"); });
        }
    }

    private void Workspace()
    {
        var m = Selected();
        var card = Section("OPS / " + m.Mandate.Id + " / " + m.Mandate.Title);
        card.AddChild(Text(SignalExperience.Hook(_mission, _french), 24, Ink));
        var guide = MissionOnboarding.Build(_campaign, _mission, _french);
        var transmission = new PanelContainer();
        transmission.AddThemeStyleboxOverride("panel", Style(Color.FromHtml("#142230")));
        card.AddChild(transmission);
        var channel = new VBoxContainer(); transmission.AddChild(channel);
        channel.AddChild(Text("COMMS / INCOMING TRANSMISSION", 12, Accent));
        channel.AddChild(Text(SignalExperience.Transmission(_mission, _french), _fontSize, Ink));
        card.AddChild(Text(guide.Context, 14, Muted));
        card.AddChild(Text(L("But : ", "Goal: ") + guide.Goal, _fontSize, Accent));
        card.AddChild(Text(m.Mandate.Scope, _fontSize, Muted));
        if (m.Phase == MissionPhase.Active || m.Phase == MissionPhase.Completed)
        {
            card.AddChild(Text(L("Étapes de travail (pas une note)", "Workflow milestones (not a score)"), _fontSize, Accent));
            if (!guide.Detailed)
                card.AddChild(Text(L("Le mode choisi privilégie l'autonomie. Consulte le mandat pour préparer ton rapport.", "Your chosen mode prioritizes independence. Review the mandate before reporting."), _fontSize, Ink));
            foreach (var step in guide.Steps)
            {
                card.AddChild(Text((step.Done ? "✓ " : "○ ") + step.Title, _fontSize, step.Done ? Color.FromHtml("#83DEA5") : Ink));
                if (!step.Done && step == guide.Next)
                {
                    card.AddChild(Text(step.Detail, _fontSize, Muted));
                    Action(card, L("Continuer : ", "Continue: ") + step.Title, () => ShowPage(step.Tool));
                }
            }
            if (m.Phase == MissionPhase.Active && guide.Detailed)
                card.AddChild(Text(L("Les étapes indiquent tes actions, pas si tes conclusions sont correctes.", "Steps track actions, not whether your conclusions are correct."), 14, Muted));
        }
        if (m.Phase == MissionPhase.Available && m.Unlocked)
        {
        var difficulty = Choose(card, L("Difficulté", "Difficulty"), new[] { L("Guidé", "Guided"), "Standard", "Expert" });
        var suggestion = _campaign.RecommendedMission();
        difficulty.Select(suggestion.MissionId == _mission && suggestion.SuggestedDifficulty is { } suggested
            ? (int)suggested : 1);
        card.AddChild(Text("You may choose any difficulty; recommendations never change an active attempt.", _fontSize, Muted));
        PrimaryAction(card, L("Accepter et entrer dans le poste →", "Accept and enter workstation →"), () =>
        {
            if (Apply(new(_mission, CampaignActionKind.Accept, (Difficulty)difficulty.Selected)).Success)
            {
                var firstStep = MissionOnboarding.Build(_campaign, _mission, _french).Next;
                ShowPage(firstStep?.Tool ?? SignalExperience.PrimaryTool(_mission));
            }
        });
        }
        if (Active)
            PrimaryAction(card, L("Reprendre l'opération →", "Resume operation →"), () => ShowPage(guide.Next?.Tool ?? SignalExperience.PrimaryTool(_mission)));
        if (m.Phase == MissionPhase.Completed)
        {
        Action(card, L("Voir le bilan", "Review debrief"), () => ShowPage("Debrief"));
        Action(card, L("Rejouer le mandat", "Replay completed mandate"), () =>
        {
            if (Apply(Cmd(CampaignActionKind.Replay)).Success)
            { ClearDrafts(_mission); _terminalDraft = ""; _transcript.Clear(); _history.Clear(); _historyIndex = 0; }
            ShowPage("Workspace");
        }, m.Phase != MissionPhase.Completed);
        }
        if (ActiveAtlas)
            Action(card, "Restart Atlas attempt", () => Confirm("Restart the active Atlas attempt and clear its observations?", () =>
            {
                if (Apply(Cmd(CampaignActionKind.Restart)).Success)
                { ClearDrafts(_mission); _terminalDraft = ""; _transcript.Clear(); _history.Clear(); _historyIndex = 0; }
                ShowPage("Workspace");
            }));
        Action(card, "Echo Mentor", () => ShowPage("Echo Mentor"));
        Action(card, "Request hint", () => _status.Text = _campaign.Hint(_mission) ?? "No hint available.", !Active);
        if (Active)
        {
            var tools = Section(L("Outils de l’opération", "Operation tools"));
            foreach (var tool in SignalExperience.ToolsFor(_mission).Where(t => t != "Workspace"))
                Action(tools, AppLabel(tool), () => ShowPage(tool));
        }
    }

    private void Inbox()
    {
        var organization = _campaign.Organization();
        var intro = Section(organization.Name + " / fictional partner");
        intro.AddChild(Text(organization.Description, _fontSize, Muted));
        var messages = SignalStory.Messages(_campaign, _french);
        var card = Section(L("Canal de communications", "Operations communications") + $" / {messages.Count(m => !m.Read)}");
        foreach (var message in messages.Reverse())
        {
            var row = Section($"{(message.Read ? L("LU", "READ") : L("NOUVEAU", "NEW"))} / {message.Sender} / {message.Subject}");
            row.AddChild(Text(message.Body, _fontSize, Ink));
            if (!message.Read)
                Action(row, L("Accuser réception", "Acknowledge receipt"), () =>
                {
                    Apply(new(message.Id[..6], CampaignActionKind.ReadMessage, Target: message.Id));
                    ShowPage("Inbox");
                });
        }
        var choices = _campaign.FollowUpChoices();
        if (choices.Count > 0)
        {
            var followup = Section(L("Décision de suivi", "Follow-up decision"));
            followup.AddChild(Text(L("Choisis la priorité du suivi. Cette décision ne change pas ta note.", "Choose the follow-up priority. This decision does not change your score."), _fontSize, Muted));
            foreach (var choice in choices)
                Action(followup, SignalStory.ChoiceLabel(choice, _french), () => Confirm(L("Confirmer cette priorité ?", "Confirm this priority?"), () =>
                {
                    Apply(new("GEN-05", CampaignActionKind.NarrativeDecision, Target: choice.Id));
                    ShowPage("Inbox");
                }));
        }
        card.AddChild(Text("All messages are local fictional narrative content.", _fontSize, Muted));
    }

    private void Terminal()
    {
        if (_terminalMission != _mission)
        {
            _terminalMission = _mission; _transcript.Clear(); _history.Clear(); _historyIndex = 0; _terminalDraft = "";
        }
        var card = Section("GHOST SHELL / " + _mission);
        ((Control)card.GetParent()).SizeFlagsVertical = SizeFlags.ExpandFill;
        card.SizeFlagsVertical = SizeFlags.ExpandFill;
        if (!Active)
        {
            card.AddChild(Text(L("Accepte un mandat pour ouvrir le terminal virtuel.", "Accept a mandate to open the virtual terminal."), _fontSize, Muted));
            return;
        }
        var mono = new SystemFont { FontNames = new[] { "JetBrains Mono", "IBM Plex Mono", "Cascadia Mono", "Consolas", "monospace" } };
        var colors = _terminalTheme switch
        {
            1 => ("#080D09", "#A9E6AC"), 2 => ("#15191F", "#DCE3EA"), _ => ("#0B111A", "#E8F0F5")
        };
        var telemetry = Text("", 12, Muted);
        telemetry.AddThemeFontOverride("font", mono);
        card.AddChild(telemetry);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Style(Color.FromHtml(colors.Item1)));
        panel.SizeFlagsVertical = SizeFlags.ExpandFill;
        card.AddChild(panel);
        var log = new RichTextLabel { BbcodeEnabled = false, SelectionEnabled = true, ScrollFollowing = true,
            CustomMinimumSize = new Vector2(0, 64), SizeFlagsVertical = SizeFlags.ExpandFill };
        log.AddThemeFontOverride("normal_font", mono);
        log.AddThemeFontSizeOverride("normal_font_size", _fontSize);
        log.AddThemeColorOverride("default_color", Color.FromHtml(colors.Item2));
        panel.AddChild(log);
        void Refresh()
        {
            telemetry.Text = ShellTelemetry();
            log.Text = "GHOST / OFFLINE / SIMULATION\nType help for available commands.\n\n" + string.Join("\n\n", _transcript);
        }
        Refresh();
        var commandRow = new HBoxContainer(); card.AddChild(commandRow);
        var prompt = Text("operator@ghost:~$", 14, Accent); prompt.AddThemeFontOverride("font", mono);
        // Autowrap inside an HBox gives the label zero width: it wrapped one letter per line and stretched the row.
        prompt.AutowrapMode = TextServer.AutowrapMode.Off; prompt.VerticalAlignment = VerticalAlignment.Center; commandRow.AddChild(prompt);
        var input = new LineEdit { MaxLength = 256, PlaceholderText = L("Commande", "Command"), CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        input.AddThemeFontOverride("font", mono); input.Text = _terminalDraft;
        input.TextChanged += value => _terminalDraft = value;
        commandRow.AddChild(input);
        void Run(string value)
        {
            var before = _campaign.Checkpoint().Actions.Length;
            var result = OperationsShell.Execute(_campaign, _mission, value);
            if (_campaign.Checkpoint().Actions.Length != before) _dirty = true;
            _transcript.Enqueue((result.IsSuccess ? "operator@ghost:~$ " + value : "[rejected input]") + "\n" + result.Output);
            while (_transcript.Count > 60) _transcript.Dequeue();
            if (result.IsSuccess) { _history.Add(value); if (_history.Count > 60) _history.RemoveAt(0); }
            _historyIndex = _history.Count; _terminalDraft = ""; input.Clear(); Refresh(); UpdateContext(); input.GrabFocus();
        }
        input.TextSubmitted += Run;
        input.GuiInput += e =>
        {
            if (e is not InputEventKey { Pressed: true } key || key.Keycode is not (Key.Up or Key.Down) || _history.Count == 0) return;
            _historyIndex = Math.Clamp(_historyIndex + (key.Keycode == Key.Up ? -1 : 1), 0, _history.Count);
            input.Text = _historyIndex == _history.Count ? "" : _history[_historyIndex];
            _terminalDraft = input.Text; input.CaretColumn = input.Text.Length; input.AcceptEvent();
        };
        var runButton = new Button { Text = L("Exécuter", "Run"), CustomMinimumSize = new Vector2(0, 40) };
        commandRow.AddChild(runButton); runButton.Pressed += () => Run(input.Text);
        input.CallDeferred(Control.MethodName.GrabFocus);
    }

    private string ShellTelemetry() => _mission switch
    {
        "GEN-01" => $"LOCAL SESSION  /  SOURCES {_campaign.FirstState().ConsultedSources.Count}  /  EVIDENCE {_campaign.FirstState().Evidence.Count}",
        "GEN-02" => $"T{_campaign.AtlasState().Tick:D4}  /  HOSTS {_campaign.Inventory().Count}  /  OBS {_campaign.Observations().Count}  /  LOGS {_campaign.Events().Count}",
        _ => $"ARCHIVE SESSION  /  INSPECTED {_campaign.InvestigationState(_mission)?.Inspected.Count ?? 0}/{_campaign.Artifacts(_mission).Count}"
    };

    private void Files()
    {
        var card = Section(L("Ressources autorisées", "Authorized resources"));
        if (!Active) { card.AddChild(Text("Accept a mandate first.", _fontSize, Muted)); return; }
        var preview = Text(L("Sélectionne un document pour le lire.", "Select a resource."), _fontSize, Ink);
        string? source = null;
        Button? capture = null;
        if (_mission == "GEN-01")
        {
            foreach (var file in new[] { "brief.txt", "notes.txt" })
                Action(card, file, () =>
                {
                    var result = Apply(Cmd(CampaignActionKind.ReadDocument, file));
                    preview.Text = result.Message;
                    source = result.Success ? (file == "brief.txt" ? "doc:brief" : "doc:notes") : null;
                    if (capture is not null) capture.Disabled = source is null;
                });
        }
        else if (_mission == "GEN-02")
            Action(card, L("Ouvrir la topologie", "Open topology"), () => ShowPage("Network Atlas"));
        else
            foreach (var item in _campaign.Artifacts(_mission))
                Action(card, $"{item.Id} / {item.Title}", () => preview.Text = Apply(Cmd(CampaignActionKind.InspectArtifact, item.Id)).Message);
        var readout = new PanelContainer(); readout.AddThemeStyleboxOverride("panel", Style(Color.FromHtml("#080D13")));
        card.AddChild(readout); readout.AddChild(preview);
        if (_mission == "GEN-01")
        {
            card.AddChild(Text(L("Consigne une observation sur le document sélectionné, sans inventer de faits.", "Record an observation about the selected document, without inventing facts."), 14, Muted));
            var note = Field(card, L("Observation", "Observation"));
            capture = new Button { Text = L("Joindre au journal des preuves", "Attach to evidence journal"), Disabled = true, CustomMinimumSize = new Vector2(0, 44) };
            card.AddChild(capture);
            capture.Pressed += () =>
            {
                if (source is not null && Apply(Cmd(CampaignActionKind.RecordEvidence, source, note.Text)).Success)
                {
                    ClearDrafts(_mission, "Files");
                    ShowPage("Evidence Journal");
                }
            };
        }
    }

    private void Network()
    {
        var card = Section("NETWORK / " + L("Inventaire autorisé", "Scoped inventory"));
        if (_mission != "GEN-02") { card.AddChild(Text("Network tools are available in Network Atlas.", _fontSize, Muted)); return; }
        card.AddChild(Text($"SIMULATED TOPOLOGY / T{_campaign.AtlasState().Tick:D4}", _fontSize, Accent));
        AddTopologyGraphic(card);
        card.AddChild(Text($"{_campaign.Observations().Count} OBSERVATIONS  /  {_campaign.Events().Count} EVENTS", 14, Muted));
        var controls = new HBoxContainer(); card.AddChild(controls);
        Action(controls, L("Horloge +1", "Clock +1"), () => { Apply(Cmd(CampaignActionKind.Advance)); ShowPage("Network Atlas"); }, !ActiveAtlas);
        Action(controls, L("Journal des événements", "Event log"), () => ShowPage("Event Viewer"));
        Action(controls, "Shell", () => ShowPage("Terminal"));
        foreach (var host in _campaign.Inventory())
        {
            var hostCard = Section($"{host.Name} / {host.VirtualAddress}");
            hostCard.AddChild(Text(host.Role, _fontSize, Muted));
            foreach (var service in _campaign.ServicesFor(host.Id))
                Action(hostCard, $"{service.Name} / {service.State} / Observe", () =>
                {
                    Apply(Cmd(CampaignActionKind.ObserveService, service.Id)); ShowPage("Network Atlas");
                }, !ActiveAtlas);
        }
        foreach (var link in _campaign.Topology()) card.AddChild(Text($"{link.From} ↔ {link.To}", _fontSize, Ink));
        if (_campaign.Observations().Count > 0)
        {
            var records = Section(L("Observations enregistrées", "Recorded observations"));
            foreach (var o in _campaign.Observations().Reverse())
                records.AddChild(Text($"{o.Id} / T{o.Tick:D4} / {o.Service.Name} / {o.Service.State}", 14, Ink));
        }
    }

    private void Events()
    {
        var card = Section("System events");
        if (_mission != "GEN-02") { card.AddChild(Text("Inspect scenario records in Files.", _fontSize, Muted)); return; }
        foreach (var entry in _campaign.Events().Reverse())
        {
            var item = Section($"{entry.Id} / T{entry.Tick:D4}");
            item.AddChild(Text($"{entry.Previous} → {entry.Current}", _fontSize, Accent));
            item.AddChild(Text(entry.Summary, _fontSize, Ink));
        }
        if (_campaign.Events().Count == 0) card.AddChild(Text("No events recorded.", _fontSize, Muted));
    }

    private void Evidence()
    {
        var card = Section(L("Journal des preuves", "Evidence journal"));
        if (_mission == "GEN-01")
        {
            var snapshot = _campaign.FirstState();
            foreach (var item in snapshot.Evidence)
                card.AddChild(Text($"{item.Id} / {item.SourceId}\n{item.Observation}", _fontSize, Ink));
            var sources = snapshot.ConsultedSources.ToArray();
            card.AddChild(Text(L("Une preuve est une observation liée à une source que tu as consultée. Décris un fait, sans inventer.", "Evidence is an observation linked to a source you inspected. Describe a fact, without guessing."), _fontSize, Muted));
            var choice = Choose(card, L("Source vérifiée", "Verified source"), sources);
            var note = Field(card, L("Observation (texte fictif uniquement)", "Observation (synthetic text only)"));
            Action(card, L("Enregistrer la preuve", "Record evidence"), () =>
            {
                if (choice.Selected < 0 || choice.Selected >= sources.Length) return;
                if (Apply(Cmd(CampaignActionKind.RecordEvidence, sources[choice.Selected], note.Text)).Success)
                {
                    ClearDrafts(_mission, "Evidence Journal");
                    ShowPage("Evidence Journal");
                }
            }, !ActiveFirst || sources.Length == 0);
        }
        else if (_mission == "GEN-02")
            foreach (var item in _campaign.Observations())
                card.AddChild(Text($"{item.Id} / T{item.Tick:D4} / {item.Service.Id} / {item.Service.State}", _fontSize, Ink));
        else if (_campaign.InvestigationState(_mission) is { } investigation)
            foreach (var id in investigation.Inspected) card.AddChild(Text(id, _fontSize, Ink));
    }

    private void Report()
    {
        var card = Section(L("Rapport d’investigation", "Structured assessment"));
        if (!Active) { card.AddChild(Text("No active mandate.", _fontSize, Muted)); return; }
        if (_mission == "GEN-01")
        {
            card.AddChild(Text(L("Explique ce que tu as constaté, sélectionne une preuve enregistrée dans Journal et justifie ta conclusion.", "Explain what you observed, select evidence recorded in Journal, and justify your conclusion."), _fontSize, Muted));
            var finding = Choose(card, L("Constat", "Finding"), new[] { L("Choisir", "Choose"), L("Espace de formation", "Training workspace"), L("Système externe", "External system") });
            var evidenceItems = _campaign.FirstState().Evidence.ToArray();
            var evidence = Choose(card, L("Preuve à joindre", "Evidence to attach"), new[] { L("Choisir une preuve", "Choose evidence") }.Concat(evidenceItems.Select(e => e.Id + " / " + e.SourceId)).ToArray());
            var hypothesis = Field(card, L("Hypothèse / justification", "Hypothesis"));
            var confidence = Choose(card, L("Confiance", "Confidence"), new[] { L("Faible", "Low"), L("Moyenne", "Medium"), L("Élevée", "High") });
            var recommendation = Choose(card, L("Recommandation", "Recommendation"), new[] { L("Choisir", "Choose"), L("Documenter dans le périmètre", "Document within scope"), L("Dépasser le mandat", "Expand beyond mandate") });
            Action(card, L("Soumettre le rapport", "Submit report"), () => Submit(new(_mission, CampaignActionKind.SubmitFirst, FirstReport:
                new((Finding)finding.Selected, evidence.Selected > 0 && evidence.Selected <= evidenceItems.Length ? evidenceItems[evidence.Selected - 1].Id : null, hypothesis.Text, (Confidence)confidence.Selected, (Recommendation)recommendation.Selected))));
        }
        else if (_mission == "GEN-02")
        {
            var observations = _campaign.Observations().ToArray();
            var events = _campaign.Events().ToArray();
            var labels = observations.Select(o => $"{o.Id} / T{o.Tick:D4} / {o.Service.Name} / {o.Service.State}").ToArray();
            var first = ChooseReference(card, L("Première observation", "First observation"), labels);
            var second = ChooseReference(card, L("Seconde observation", "Second observation"), labels);
            var entry = ChooseReference(card, L("Événement associé", "Related event"), events.Select(e => $"{e.Id} / T{e.Tick:D4} / {e.Summary}").ToArray());
            var state = Choose(card, L("État observé", "Observed state"), new[] { "Available", "Degraded", "Offline" });
            var note = Field(card, L("Synthèse", "Report note"));
            Action(card, L("Soumettre le rapport", "Submit report"), () => Submit(new(_mission, CampaignActionKind.SubmitAtlas, AtlasReport:
                new(ReferenceAt(first, observations.Select(o => o.Id).ToArray()), ReferenceAt(second, observations.Select(o => o.Id).ToArray()),
                    ReferenceAt(entry, events.Select(e => e.Id).ToArray()), (ServiceState)state.Selected, note.Text))));
        }
        else
        {
            var inspected = _campaign.InvestigationState(_mission)!.Inspected.ToHashSet(StringComparer.Ordinal);
            var artifacts = _campaign.Artifacts(_mission).Where(a => inspected.Contains(a.Id)).ToArray();
            var labels = artifacts.Select(a => a.Id + " / " + a.Title).ToArray();
            var first = ChooseReference(card, L("Première pièce", "First artifact"), labels);
            var second = ChooseReference(card, L("Seconde pièce", "Second artifact"), labels);
            var conclusions = _campaign.Conclusions(_mission).ToArray(); var recommendations = _campaign.Recommendations(_mission).ToArray();
            var conclusion = Choose(card, "Conclusion", conclusions.Select(c => c.Label).ToArray());
            var recommendation = Choose(card, "Recommendation", recommendations.Select(c => c.Label).ToArray());
            var note = Field(card, "Report note");
            Action(card, "Submit report", () =>
            {
                if (conclusion.Selected < 0 || recommendation.Selected < 0) return;
                Submit(new(_mission, CampaignActionKind.SubmitInvestigation, InvestigationReport:
                    new(ReferenceAt(first, artifacts.Select(a => a.Id).ToArray()), ReferenceAt(second, artifacts.Select(a => a.Id).ToArray()), conclusions[conclusion.Selected].Id, recommendations[recommendation.Selected].Id, note.Text)));
            });
        }
    }

    private OptionButton ChooseReference(Container parent, string label, string[] labels)
    {
        parent.AddChild(Text(label, _fontSize, Ink));
        var choice = new OptionButton { CustomMinimumSize = new Vector2(0, 44) };
        choice.AddItem(L("Choisir une référence", "Choose a reference"));
        foreach (var item in labels) choice.AddItem(item);
        var key = $"{_mission}/{_view}/reference/{label}";
        string Id(string value) => value.Split(" / ", 2, StringSplitOptions.None)[0];
        if (_draftFields.TryGetValue(key, out var previous))
        {
            var index = Array.FindIndex(labels, item => Id(item) == previous);
            if (index >= 0) choice.Select(index + 1);
        }
        choice.ItemSelected += index => _draftFields[key] = index > 0 && index <= labels.Length ? Id(labels[(int)index - 1]) : "";
        parent.AddChild(choice);
        return choice;
    }

    private static string? ReferenceAt(OptionButton choice, string[] ids) =>
        choice.Selected > 0 && choice.Selected <= ids.Length ? ids[choice.Selected - 1] : null;

    private void Submit(CampaignAction action)
    {
        if (!Apply(action).Success) return;
        if (Selected().Phase == MissionPhase.Completed)
        { ClearDrafts(_mission, "Report Desk"); PlaySignal("success"); }
        else PlaySignal("warning");
        ShowPage("Debrief");
    }

    private void Debrief()
    {
        var card = Section("Mission assessment");
        var score = _mission switch
        {
            "GEN-01" => _campaign.FirstState().Assessment,
            "GEN-02" => _campaign.AtlasState().Assessment,
            _ => _campaign.InvestigationState(_mission)?.Assessment
        };
        if (score is null) { card.AddChild(Text("No assessment yet.", _fontSize, Muted)); return; }
        card.AddChild(Text($"{score.Score}/100", 32, Accent));
        card.AddChild(Text($"Objectives {score.Objectives}/50   Evidence {score.Evidence}/30   Report {score.Report}/20", _fontSize, Ink));
        card.AddChild(Text(score.Feedback, _fontSize, Ink));
        if (score.Passed)
        {
            if (SignalStory.Debrief(_campaign, _mission, _french) is { } message)
            {
                var closing = Section("COMMS / " + message.Sender + " / " + message.Subject);
                closing.AddChild(Text(message.Body, _fontSize, Ink));
                if (!message.Read)
                    Action(closing, L("Accuser réception", "Acknowledge receipt"), () =>
                    {
                        Apply(new(_mission, CampaignActionKind.ReadMessage, Target: message.Id));
                        ShowPage("Debrief");
                    });
                if (_campaign.Missions().Any(m => m.Unlocked && m.Experience == 0))
                    PrimaryAction(closing, L("Opération suivante →", "Next operation →"), OpenOperations);
                else if (_campaign.FollowUpChoices().Count > 0)
                    PrimaryAction(closing, L("Décider de la suite →", "Decide the follow-up →"), () => ShowPage("Inbox"));
            }
        }
        Action(card, "Review with Echo", () => ShowPage("Echo Mentor"));
        Action(card, "Return to mission", () => ShowPage("Workspace"));
        Action(card, "Mission board", () => ShowPage("Mission Board"));
    }

    private void MentorPage()
    {
        var brief = _campaign.Mentor(_mission);
        var card = Section("ECHO / " + brief.Title);
        card.AddChild(Text(brief.Message, _fontSize, Ink));
        if (brief.NextTool is { } tool)
            Action(card, "Open " + tool, () => ShowPage(tool));
        card.AddChild(Text("Local rule-based coaching. No model or external connection.", _fontSize, Muted));
        Action(card, "Knowledge", () => ShowPage("Knowledge"));
    }

    private void KnowledgePage()
    {
        var career = Ghost.Core.Intelligence.CareerEngine.Build(_campaign, _french);
        var intro = Section("OPERATOR / " + career.Rank);
        intro.AddChild(Text($"{career.Experience} XP  /  {career.Reputation} REP", 22, Accent));
        intro.AddChild(Text(L("Progression en jeu uniquement, pas une certification professionnelle.", "In-game progress only, not a professional certification."), _fontSize, Muted));
        foreach (var skill in career.Skills)
        {
            var card = Section(skill.Name);
            card.AddChild(Text($"LVL {skill.Level}/3  /  {skill.BestScore}/100", _fontSize, Ink));
            card.AddChild(new ProgressBar { MinValue = 0, MaxValue = 3, Value = skill.Level, ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) });
        }
        var tracks = Section(L("Parcours de spécialisation", "Specialization paths"));
        foreach (var track in career.Tracks)
            tracks.AddChild(Text($"{track.Name} / {track.Foundations}/{track.Required} " + L("bases validées", "foundations validated"), 14, Ink));
        tracks.AddChild(Text(L("Formations spécialisées à venir.", "Specialized training is not yet available."), 13, Muted));
        var contracts = Section(L("Contrats secondaires", "Side contracts"));
        contracts.AddChild(Text(L("Disponibles entre les opérations principales. La réputation est indépendante des XP.", "Available between main operations. Reputation is separate from XP."), _fontSize, Muted));
        foreach (var contract in _campaign.Contracts())
        {
            var card = Section(contract.Id + " / " + contract.Title);
            if (contract.Completed)
            {
                card.AddChild(Text(L("VALIDÉ / +25 REP", "COMPLETED / +25 REP"), 14, Accent));
                continue;
            }
            if (!contract.Available)
            {
                card.AddChild(Text(L("Accès restreint ou opération principale active.", "Restricted access or active main operation."), 14, Muted));
                continue;
            }
            card.AddChild(Text(contract.Brief, _fontSize, Ink));
            foreach (var source in contract.Sources)
            {
                if (contract.Inspected.Contains(source.Id))
                {
                    card.AddChild(Text(source.Title + "\n" + source.Content, _fontSize, Ink));
                }
                else
                    Action(card, L("Consulter : ", "Inspect: ") + source.Title, () =>
                    {
                        Apply(new(contract.Prerequisite, CampaignActionKind.InspectContract, Target: contract.Id + ":" + source.Id));
                        ShowPage("Knowledge");
                    });
            }
            if (contract.Inspected.Count == contract.Sources.Count)
                foreach (var option in contract.Options)
                    Action(card, option.Label, () =>
                    {
                        Apply(new(contract.Prerequisite, CampaignActionKind.ResolveContract, Target: contract.Id + ":" + option.Id));
                        ShowPage("Knowledge");
                    });
        }
        Action(intro, "Echo Mentor", () => ShowPage("Echo Mentor"));
    }

    private string L(string fr, string en) => _french ? fr : en;

    private string AppLabel(string name) => !_french
        ? WorkspaceNavigation.Apps.Single(a => a.Name == name).ShortName
        : name switch
        {
            "Mission Board" => "Missions", "Workspace" => "Mandat", "Inbox" => "Messages",
            "Terminal" => "Terminal", "Files" => "Fichiers", "Network Atlas" => "Réseau",
            "Event Viewer" => "Événements", "Evidence Journal" => "Journal", "Report Desk" => "Rapport",
            "Debrief" => "Bilan", "Settings" => "Réglages", "Recovery" => "Sauvegarde",
            "Notifications" => "Alertes", "Echo Mentor" => "Echo", "Knowledge" => "Acquis", "Operations" => "Opérations",
            _ => name
        };

    private void Settings()
    {
        var card = Section("Appearance");
        var language = Choose(card, "Langue du guidage / Guidance language", new[] { "Français", "English" });
        language.Select(_french ? 0 : 1);
        language.ItemSelected += i => { _french = i == 0; WriteSignalPreferences(); ShowPage("Settings"); };
        var themes = Choose(card, "Terminal theme", new[] { "Ghost Terminal", "Classic Hacker", "Elite Cyber Ops" });
        themes.Select(_terminalTheme);
        themes.ItemSelected += i => { _terminalTheme = (int)i; _status.Text = L("Thème appliqué.", "Theme applied."); WriteSignalPreferences(); };
        var sizes = Choose(card, "Text size", new[] { "16", "18", "20" });
        sizes.Select((_fontSize - 16) / 2);
        sizes.ItemSelected += i => { _fontSize = 16 + 2 * (int)i; WriteSignalPreferences(); ShowPage("Settings"); };
        var layout = Choose(card, "Workspace layout", new[] { "Automatic", "Compact" });
        layout.Select((int)_desktop.Preference);
        layout.ItemSelected += i => { _desktop.SetPreference((LayoutPreference)i); UpdateLayout(); };
        card.AddChild(Text(L("Préférences audiovisuelles enregistrées localement. Le mode compact reste propre à la session.", "Audiovisual preferences are stored locally. Compact layout remains session-only."), _fontSize, Muted));
        AddImmersionSettings(Section(L("Immersion", "Immersion")));
    }

    private void Recovery()
    {
        var card = Section("SIGNAL / " + L("Sauvegarde locale", "Local checkpoint"));
        card.AddChild(Text(L("Les sauvegardes SIGNAL sont indépendantes de Genesis. L’importation lit l’ancien fichier sans le modifier.", "SIGNAL saves are independent from Genesis. Import reads the old file without changing it."), _fontSize, Ink));
        Action(card, L("Importer ma progression Genesis", "Import my Genesis progress"), ImportLegacy);
        card.AddChild(Text("Load the primary valid checkpoint or its previous valid backup. The current campaign is preserved if both fail.", _fontSize, Ink));
        Action(card, "Save", () => Confirm("Replace local campaign checkpoint?", Save));
        Action(card, "Load", () => Confirm("Replace current campaign and discard unsaved edits?", Load));
    }

    private void Save()
    {
        var ok = _store.Save(_campaign);
        if (ok) _dirty = false;
        _status.Text = ok ? "Campaign saved locally." : "Save failed; campaign retained in memory.";
        UpdateContext();
    }

    private void ImportLegacy() => Confirm(L("Importer la progression Genesis et remplacer la session SIGNAL en mémoire ?", "Import Genesis progress and replace the in-memory SIGNAL session?"), () => LoadFrom(_legacyStore, true));

    private void Load() => LoadFrom(_store, false);

    private void LoadFrom(CampaignStore store, bool imported)
    {
        if (!store.Load(out var restored, out var backup) || restored is null)
        { _status.Text = "No valid checkpoint; current campaign preserved."; return; }
        _campaign = restored; _desktop.Reset(); _terminalDraft = ""; _dirty = imported; _draftFields.Clear(); _draftChoices.Clear(); _transcript.Clear(); _history.Clear(); _historyIndex = 0;
        _mission = _campaign.RecommendedMission().MissionId ?? "GEN-01";
        _status.Text = imported ? L("Progression importée. Sauvegarde dans SIGNAL pour la conserver.", "Progress imported. Save in SIGNAL to keep it.") : backup ? "Previous valid checkpoint restored." : "Campaign restored.";
        ShowPage("Mission Board");
    }

    private void Confirm(string message, System.Action action)
    {
        var dialog = new ConfirmationDialog { DialogText = message };
        AddChild(dialog);
        dialog.Confirmed += () => { action(); dialog.QueueFree(); };
        dialog.Canceled += () => dialog.QueueFree();
        dialog.PopupCentered();
    }

    private void OpenOperations()
    {
        var next = _campaign.RecommendedMission().MissionId;
        if (next is not null) _mission = next;
        ShowPage("Workspace");
    }

    private void PrimaryAction(Container parent, string label, System.Action handler)
    {
        var button = new Button { Text = label, CustomMinimumSize = new Vector2(0, 48), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        button.AddThemeStyleboxOverride("normal", Style(Accent));
        button.AddThemeStyleboxOverride("hover", Style(Color.FromHtml("#83DEA5")));
        button.AddThemeColorOverride("font_color", Color.FromHtml("#080D13"));
        button.AddThemeColorOverride("font_hover_color", Color.FromHtml("#080D13"));
        button.AddThemeFontSizeOverride("font_size", _fontSize);
        parent.AddChild(button); button.Pressed += handler;
    }

    private VBoxContainer Section(string title)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Style(Surface)); _page.AddChild(panel);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 8); panel.AddChild(box);
        box.AddChild(Text(title, _fontSize + 2, Accent)); return box;
    }

    private Label Text(string value, int size, Color color)
    {
        var label = new Label { Text = value, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color); return label;
    }

    private void Action(Container parent, string label, System.Action handler, bool disabled = false)
    {
        var button = new Button { Text = label, Disabled = disabled, CustomMinimumSize = new Vector2(0, 48),
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        button.AddThemeFontSizeOverride("font_size", _fontSize);
        parent.AddChild(button); button.Pressed += handler;
    }

    private LineEdit Field(Container parent, string label)
    {
        parent.AddChild(Text(label, _fontSize, Ink));
        var input = new LineEdit { MaxLength = 1000, CustomMinimumSize = new Vector2(0, 48) };
        input.AddThemeFontSizeOverride("font_size", _fontSize);
        var key = $"{_mission}/{_view}/{label}";
        if (_draftFields.TryGetValue(key, out var draft)) input.Text = draft;
        input.TextChanged += value => _draftFields[key] = value;
        parent.AddChild(input); return input;
    }

    private OptionButton Choose(Container parent, string label, string[] options)
    {
        parent.AddChild(Text(label, _fontSize, Ink));
        var choice = new OptionButton { CustomMinimumSize = new Vector2(0, 48) };
        foreach (var option in options) choice.AddItem(option);
        if (_view == "Report Desk")
        {
            var key = $"{_mission}/{_view}/{label}";
            if (_draftChoices.TryGetValue(key, out var index) && index >= 0 && index < options.Length)
                choice.Select(index);
            choice.ItemSelected += index => _draftChoices[key] = (int)index;
        }
        parent.AddChild(choice); return choice;
    }

    private void ClearDrafts(string mission, string? page = null)
    {
        var prefix = mission + "/" + (page is null ? "" : page + "/");
        foreach (var key in _draftFields.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
            _draftFields.Remove(key);
        foreach (var key in _draftChoices.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
            _draftChoices.Remove(key);
    }

    private static Godot.Theme DesktopTheme()
    {
        var theme = new Godot.Theme { DefaultFont = new SystemFont { FontNames = new[] { "Inter", "Segoe UI", "Arial" } }, DefaultFontSize = 14 };
        theme.SetColor("font_color", "Button", Ink);
        theme.SetColor("font_hover_color", "Button", Ink);
        theme.SetColor("font_pressed_color", "Button", Accent);
        theme.SetColor("font_disabled_color", "Button", Muted);
        theme.SetStylebox("normal", "Button", Style(Color.FromHtml("#142230")));
        theme.SetStylebox("hover", "Button", Style(Color.FromHtml("#2B3542")));
        theme.SetStylebox("pressed", "Button", Style(Color.FromHtml("#344657")));
        theme.SetStylebox("disabled", "Button", Style(Surface));
        var focus = Style(Color.FromHtml("#080D13"));
        focus.DrawCenter = false;
        focus.BorderColor = Accent;
        focus.BorderWidthTop = focus.BorderWidthRight = focus.BorderWidthBottom = focus.BorderWidthLeft = 2;
        theme.SetStylebox("focus", "Button", focus);
        theme.SetStylebox("background", "ProgressBar", Style(Color.FromHtml("#142230")));
        theme.SetStylebox("fill", "ProgressBar", Style(Accent));
        return theme;
    }

    private static StyleBoxFlat Style(Color color) => new()
    {
        BgColor = color, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3,
        CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3,
        BorderColor = Color.FromHtml("#344657"), BorderWidthTop = 1, BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1,
        ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 8, ContentMarginBottom = 8
    };
}
