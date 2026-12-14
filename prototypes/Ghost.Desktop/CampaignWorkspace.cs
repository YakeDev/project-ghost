using Godot;
using Ghost.Core.Missions;
using Ghost.Core.World;
using Ghost.ConsolePrototype;

namespace Ghost.Desktop;

/// <summary>Experimental campaign front end. All domain mutations go through GenesisCampaign.</summary>
public partial class CampaignWorkspace : Control
{
    private GenesisCampaign _campaign = new();
    private CampaignStore _store = null!;
    private VBoxContainer _page = null!;
    private Label _context = null!, _status = null!;
    private OptionButton _navigation = null!;
    private string _mission = "GEN-01", _view = "Mission Board";
    private readonly Queue<string> _transcript = new();
    private readonly List<string> _history = new();
    private readonly Dictionary<string, string> _draftFields = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _draftChoices = new(StringComparer.Ordinal);
    private int _historyIndex;
    private int _fontSize = 16;
    private int _terminalTheme;
    private bool _dirty;
    private readonly string[] _views = { "Mission Board", "Workspace", "Inbox", "Terminal", "Files",
        "Network Atlas", "Event Viewer", "Evidence Journal", "Report Desk", "Debrief", "Settings", "Recovery" };
    private static readonly Color Ink = Color.FromHtml("#E8EDF2"), Accent = Color.FromHtml("#79D4DF"),
        Muted = Color.FromHtml("#AAB6C5"), Surface = Color.FromHtml("#171C24");

    public override void _Ready()
    {
        var backdrop = new ColorRect { Color = Color.FromHtml("#101318"), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var margin = new MarginContainer();
        AddChild(margin); margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + side, 12);
        var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 10); margin.AddChild(root);
        root.AddChild(Text("G H O S T   /   G E N E S I S", 24, Accent));
        _context = Text("", 14, Muted); root.AddChild(_context);
        _navigation = new OptionButton { CustomMinimumSize = new Vector2(0, 48) };
        foreach (var view in _views) _navigation.AddItem(view);
        root.AddChild(_navigation);
        _navigation.ItemSelected += i => ShowPage(_views[(int)i]);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        root.AddChild(scroll);
        _page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _page.AddThemeConstantOverride("separation", 12); scroll.AddChild(_page);
        _status = Text("New campaign. Load a local checkpoint in Recovery.", 14, Muted);
        root.AddChild(_status);
        var footer = new HBoxContainer(); root.AddChild(footer);
        Action(footer, "Save", () => Confirm("Replace local campaign checkpoint?", Save));
        Action(footer, "Load", () => Confirm("Replace current campaign and discard unsaved edits?", Load));
        _store = new CampaignStore(ProjectSettings.GlobalizePath("user://genesis-campaign"));
        ShowPage("Mission Board");
    }

    private CampaignMissionView Selected() => _campaign.Missions().Single(m => m.Mandate.Id == _mission);
    private bool Active => Selected().Phase == MissionPhase.Active;
    private bool ActiveFirst => _mission == "GEN-01" && Active;
    private bool ActiveAtlas => _mission == "GEN-02" && Active;

    private void ShowPage(string view)
    {
        _view = view;
        _navigation.Select(Array.IndexOf(_views, view));
        foreach (var child in _page.GetChildren()) { _page.RemoveChild(child); child.QueueFree(); }
        UpdateContext();
        _page.AddChild(Text(view.ToUpperInvariant(), 22, Accent));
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
        }
    }

    private void UpdateContext()
    {
        _context.Text = $"2026 / OFFLINE / SIMULATION | {_mission} | {Selected().Phase} | {_campaign.Experience} XP"
            + (_dirty ? " | Unsaved" : "");
    }

    private CampaignResult Apply(CampaignAction action)
    {
        var result = _campaign.Apply(action);
        if (result.Success) _dirty = true;
        _status.Text = result.Message;
        UpdateContext();
        return result;
    }

    private CampaignAction Cmd(CampaignActionKind kind, string? target = null, string? note = null) =>
        new(_mission, kind, Target: target, Note: note);

    private void Board()
    {
        var profile = _campaign.Profile();
        var profileCard = Section("Operator profile / " + profile.Rank);
        profileCard.AddChild(Text($"{profile.CompletedMandates}/{profile.TotalMandates} mandates acknowledged | {profile.Experience} XP", _fontSize, Ink));
        profileCard.AddChild(Text("Training tier: " + profile.AuthorizationTier, _fontSize, Muted));
        if (profile.FollowUpPriority is not null)
            profileCard.AddChild(Text("Follow-up preference: " + profile.FollowUpPriority, _fontSize, Muted));
        Action(profileCard, $"Inbox / {_campaign.Inbox().Count(m => !m.Read)} unread", () => ShowPage("Inbox"));
        foreach (var m in _campaign.Missions())
        {
            var card = Section($"{m.Mandate.Id} / {m.Mandate.Title}");
            card.AddChild(Text($"{(m.Unlocked ? m.Phase.ToString() : "Locked")}  |  {m.Experience} XP", _fontSize, Muted));
            Action(card, m.Unlocked ? "Open mandate" : "Locked", () =>
            {
                _mission = m.Mandate.Id;
                ShowPage("Workspace");
            }, !m.Unlocked);
        }
    }

    private void Workspace()
    {
        var m = Selected();
        var card = Section(m.Mandate.Title);
        card.AddChild(Text(m.Mandate.Scope, _fontSize, Muted));
        card.AddChild(Text(m.Mandate.Brief, _fontSize, Ink));
        var difficulty = Choose(card, "Difficulty", new[] { "Guided", "Standard", "Expert" });
        difficulty.Select(1);
        Action(card, "Accept mandate", () =>
        {
            Apply(new(_mission, CampaignActionKind.Accept, (Difficulty)difficulty.Selected));
            ShowPage("Workspace");
        }, m.Phase != MissionPhase.Available || !m.Unlocked);
        Action(card, "Replay completed mandate", () =>
        {
            if (Apply(Cmd(CampaignActionKind.Replay)).Success)
            { ClearDrafts(_mission); _transcript.Clear(); _history.Clear(); _historyIndex = 0; }
            ShowPage("Workspace");
        }, m.Phase != MissionPhase.Completed);
        if (ActiveAtlas)
            Action(card, "Restart Atlas attempt", () => Confirm("Restart the active Atlas attempt and clear its observations?", () =>
            {
                if (Apply(Cmd(CampaignActionKind.Restart)).Success) ClearDrafts(_mission);
                ShowPage("Workspace");
            }));
        Action(card, "Request hint", () => _status.Text = _campaign.Hint(_mission) ?? "No hint available.", !Active);
        foreach (var tool in new[] { "Inbox", "Terminal", "Files", "Network Atlas", "Event Viewer", "Evidence Journal", "Report Desk", "Debrief" })
            Action(_page, tool, () => ShowPage(tool));
    }

    private void Inbox()
    {
        var organization = _campaign.Organization();
        var intro = Section(organization.Name + " / fictional partner");
        intro.AddChild(Text(organization.Description, _fontSize, Muted));
        var messages = _campaign.Inbox();
        var card = Section($"Operations inbox / {messages.Count(m => !m.Read)} unread");
        foreach (var message in messages.Reverse())
        {
            var row = Section($"{(message.Read ? "READ" : "NEW")} / {message.Sender} / {message.Subject}");
            row.AddChild(Text(message.Body, _fontSize, Ink));
            if (!message.Read)
                Action(row, "Mark read", () =>
                {
                    Apply(new(message.Id[..6], CampaignActionKind.ReadMessage, Target: message.Id));
                    ShowPage("Inbox");
                });
        }
        var choices = _campaign.FollowUpChoices();
        if (choices.Count > 0)
        {
            var followup = Section("Follow-up planning");
            followup.AddChild(Text("Record one preference. It does not change the mission score.", _fontSize, Muted));
            foreach (var choice in choices)
                Action(followup, choice.Label, () => Confirm("Record this follow-up priority?", () =>
                {
                    Apply(new("GEN-05", CampaignActionKind.NarrativeDecision, Target: choice.Id));
                    ShowPage("Inbox");
                }));
        }
        card.AddChild(Text("All messages are local fictional narrative content.", _fontSize, Muted));
    }

    private void Terminal()
    {
        var card = Section("Virtual shell / GEN-01");
        if (!ActiveFirst)
        {
            card.AddChild(Text("The campaign terminal is available during First Contact. Other mandates use their dedicated tools.", _fontSize, Muted));
            return;
        }
        var mono = new SystemFont { FontNames = new[] { "JetBrains Mono", "IBM Plex Mono", "Cascadia Mono", "Consolas", "monospace" } };
        var colors = _terminalTheme switch
        {
            1 => ("#080D09", "#A9E6AC"), 2 => ("#15191F", "#DCE3EA"), _ => ("#0B111A", "#E8EDF2")
        };
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Style(Color.FromHtml(colors.Item1)));
        card.AddChild(panel);
        var log = new RichTextLabel { BbcodeEnabled = false, SelectionEnabled = true, ScrollFollowing = true,
            CustomMinimumSize = new Vector2(0, 260) };
        log.AddThemeFontOverride("normal_font", mono);
        log.AddThemeFontSizeOverride("normal_font_size", _fontSize);
        log.AddThemeColorOverride("default_color", Color.FromHtml(colors.Item2));
        panel.AddChild(log);
        void Refresh() => log.Text = "GHOST / OFFLINE / SIMULATION\nType help for available commands.\n\n" + string.Join("\n\n", _transcript);
        Refresh();
        card.AddChild(Text("operator@ghost:~$", _fontSize, Accent));
        var input = new LineEdit { MaxLength = 256, PlaceholderText = "Virtual command", CustomMinimumSize = new Vector2(0, 48) };
        input.AddThemeFontOverride("font", mono); card.AddChild(input);
        void Run(string value)
        {
            var result = _campaign.ExecuteFirstTerminal(value);
            if (result.IsSuccess && result.SourceId is not null) _dirty = true;
            _transcript.Enqueue((result.IsSuccess ? value : "[rejected input]") + "\n" + result.Output);
            while (_transcript.Count > 60) _transcript.Dequeue();
            if (result.IsSuccess) { _history.Add(value); if (_history.Count > 60) _history.RemoveAt(0); }
            _historyIndex = _history.Count; input.Clear(); Refresh(); UpdateContext();
        }
        input.TextSubmitted += Run;
        input.GuiInput += e =>
        {
            if (e is not InputEventKey { Pressed: true } key || key.Keycode is not (Key.Up or Key.Down) || _history.Count == 0) return;
            _historyIndex = Math.Clamp(_historyIndex + (key.Keycode == Key.Up ? -1 : 1), 0, _history.Count);
            input.Text = _historyIndex == _history.Count ? "" : _history[_historyIndex];
            input.CaretColumn = input.Text.Length; input.AcceptEvent();
        };
        Action(card, "Run", () => Run(input.Text));
    }

    private void Files()
    {
        var card = Section("Authorized resources");
        if (!Active) { card.AddChild(Text("Accept a mandate first.", _fontSize, Muted)); return; }
        var preview = Text("Select a resource.", _fontSize, Ink);
        if (_mission == "GEN-01")
            foreach (var file in new[] { "brief.txt", "notes.txt" })
                Action(card, file, () => preview.Text = Apply(Cmd(CampaignActionKind.ReadDocument, file)).Message);
        else if (_mission == "GEN-02") card.AddChild(Text("Use Network Atlas to inspect services.", _fontSize, Muted));
        else
            foreach (var item in _campaign.Artifacts(_mission))
                Action(card, $"{item.Id} / {item.Title}", () => preview.Text = Apply(Cmd(CampaignActionKind.InspectArtifact, item.Id)).Message);
        card.AddChild(preview);
    }

    private void Network()
    {
        var card = Section("Scoped virtual inventory");
        if (_mission != "GEN-02") { card.AddChild(Text("Network tools are available in Network Atlas.", _fontSize, Muted)); return; }
        card.AddChild(Text($"Logical time: T{_campaign.AtlasState().Tick:D4}", _fontSize, Accent));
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
        Action(card, "Advance logical time", () => { Apply(Cmd(CampaignActionKind.Advance)); ShowPage("Network Atlas"); }, !ActiveAtlas);
    }

    private void Events()
    {
        var card = Section("System events");
        if (_mission != "GEN-02") { card.AddChild(Text("Inspect scenario records in Files.", _fontSize, Muted)); return; }
        foreach (var entry in _campaign.Events())
            card.AddChild(Text($"{entry.Id} / T{entry.Tick:D4} / {entry.Summary}", _fontSize, Ink));
        if (_campaign.Events().Count == 0) card.AddChild(Text("No events recorded.", _fontSize, Muted));
    }

    private void Evidence()
    {
        var card = Section("Evidence journal");
        if (_mission == "GEN-01")
        {
            var snapshot = _campaign.FirstState();
            foreach (var item in snapshot.Evidence)
                card.AddChild(Text($"{item.Id} / {item.SourceId}\n{item.Observation}", _fontSize, Ink));
            var sources = snapshot.ConsultedSources.ToArray();
            var choice = Choose(card, "Verified source", sources);
            var note = Field(card, "Observation (synthetic text only)");
            Action(card, "Record evidence", () =>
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
        var card = Section("Structured assessment");
        if (!Active) { card.AddChild(Text("No active mandate.", _fontSize, Muted)); return; }
        if (_mission == "GEN-01")
        {
            var finding = Choose(card, "Finding", new[] { "Choose", "Training workspace", "External system" });
            var evidence = Field(card, "Evidence ID");
            var hypothesis = Field(card, "Hypothesis");
            var confidence = Choose(card, "Confidence", new[] { "Low", "Medium", "High" });
            var recommendation = Choose(card, "Recommendation", new[] { "Choose", "Document within scope", "Expand beyond mandate" });
            Action(card, "Submit report", () => Submit(new(_mission, CampaignActionKind.SubmitFirst, FirstReport:
                new((Finding)finding.Selected, evidence.Text, hypothesis.Text, (Confidence)confidence.Selected, (Recommendation)recommendation.Selected))));
        }
        else if (_mission == "GEN-02")
        {
            var first = Field(card, "First observation ID"); var second = Field(card, "Second observation ID");
            var entry = Field(card, "Event ID");
            var state = Choose(card, "Observed state", new[] { "Available", "Degraded", "Offline" });
            var note = Field(card, "Report note");
            Action(card, "Submit report", () => Submit(new(_mission, CampaignActionKind.SubmitAtlas, AtlasReport:
                new(first.Text, second.Text, entry.Text, (ServiceState)state.Selected, note.Text))));
        }
        else
        {
            var first = Field(card, "First artifact ID"); var second = Field(card, "Second artifact ID");
            var conclusions = _campaign.Conclusions(_mission).ToArray(); var recommendations = _campaign.Recommendations(_mission).ToArray();
            var conclusion = Choose(card, "Conclusion", conclusions.Select(c => c.Label).ToArray());
            var recommendation = Choose(card, "Recommendation", recommendations.Select(c => c.Label).ToArray());
            var note = Field(card, "Report note");
            Action(card, "Submit report", () =>
            {
                if (conclusion.Selected < 0 || recommendation.Selected < 0) return;
                Submit(new(_mission, CampaignActionKind.SubmitInvestigation, InvestigationReport:
                    new(first.Text, second.Text, conclusions[conclusion.Selected].Id, recommendations[recommendation.Selected].Id, note.Text)));
            });
        }
    }

    private void Submit(CampaignAction action)
    {
        if (!Apply(action).Success) return;
        if (Selected().Phase == MissionPhase.Completed) ClearDrafts(_mission, "Report Desk");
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
        Action(card, "Return to mission", () => ShowPage("Workspace"));
        Action(card, "Mission board", () => ShowPage("Mission Board"));
    }

    private void Settings()
    {
        var card = Section("Appearance");
        var themes = Choose(card, "Terminal theme", new[] { "Ghost Terminal", "Classic Hacker", "Elite Cyber Ops" });
        themes.Select(_terminalTheme);
        themes.ItemSelected += i => { _terminalTheme = (int)i; _status.Text = "Theme applied for this session."; };
        var sizes = Choose(card, "Text size", new[] { "16", "18", "20" });
        sizes.Select((_fontSize - 16) / 2);
        sizes.ItemSelected += i => { _fontSize = 16 + 2 * (int)i; ShowPage("Settings"); };
        card.AddChild(Text("Appearance settings are in-memory in this prototype. Use synthetic data only.", _fontSize, Muted));
    }

    private void Recovery()
    {
        var card = Section("Local campaign checkpoint");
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

    private void Load()
    {
        if (!_store.Load(out var restored, out var backup) || restored is null)
        { _status.Text = "No valid checkpoint; current campaign preserved."; return; }
        _campaign = restored; _dirty = false; _draftFields.Clear(); _draftChoices.Clear(); _transcript.Clear(); _history.Clear(); _historyIndex = 0;
        _mission = _campaign.Missions().FirstOrDefault(m => m.Phase == MissionPhase.Active)?.Mandate.Id ?? "GEN-01";
        _status.Text = backup ? "Previous valid checkpoint restored." : "Campaign restored.";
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

    private static StyleBoxFlat Style(Color color) => new()
    {
        BgColor = color, CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
        CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
        ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 12, ContentMarginBottom = 12
    };
}
