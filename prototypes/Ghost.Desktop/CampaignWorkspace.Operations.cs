using Godot;
using Ghost.Core.Mentor;
using Ghost.Core.Operations;
using Ghost.Mentor.Claude;

namespace Ghost.Desktop;

/// <summary>Operations app: seeded hands-on investigations played in the simulated shell, with the hybrid mentor.</summary>
public partial class CampaignWorkspace
{
    private OperationSession? _operation;
    private HybridMentor? _mentor;
    private readonly Queue<string> _operationTranscript = new();
    private readonly List<string> _operationHistory = new();
    private int _operationHistoryIndex;

    private void OperationsPage()
    {
        _mentor ??= new HybridMentor(ClaudeMentor.FromEnvironment());
        var mono = new SystemFont { FontNames = new[] { "JetBrains Mono", "IBM Plex Mono", "Cascadia Mono", "Consolas", "monospace" } };

        var intro = Section(L("OPÉRATIONS / ENQUÊTES PRATIQUES", "OPERATIONS / HANDS-ON INVESTIGATIONS"));
        intro.AddChild(Text(L(
            "Enquêtes générées à chaque partie. Trouve les preuves dans le shell simulé, puis prouve chaque fait avec submit.",
            "Generated for every run. Find the evidence in the simulated shell, then prove each finding with submit."), _fontSize, Ink));
        var modes = new HBoxContainer(); intro.AddChild(modes);
        Action(modes, L("Nouvelle opération (guidée)", "New operation (guided)"), () => StartOperation(OperationMode.Guided));
        Action(modes, L("Nouvelle opération (expert)", "New operation (expert)"), () => StartOperation(OperationMode.Expert));
        if (_operation is null)
        {
            intro.AddChild(Text(L("Choisis un mode pour lancer OP-01 Night Shift.", "Pick a mode to start OP-01 Night Shift."), _fontSize, Muted));
            return;
        }

        var op = _operation;
        var header = Section($"{op.Scenario.Id} / {op.Scenario.Title.ToUpperInvariant()} / {op.Mode}");
        header.AddChild(Text(op.Scenario.Briefing, _fontSize, Ink));
        header.AddChild(Text("MITRE ATT&CK: " + string.Join(", ", op.Scenario.Techniques), 13, Muted));
        var objectives = Text("", _fontSize, Ink); header.AddChild(objectives);
        var report = Text("", 14, Accent); header.AddChild(report);

        var shell = Section("GHOST SHELL / kivu-gw");
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(0, 320) };
        panel.AddThemeStyleboxOverride("panel", Style(Color.FromHtml("#0B111A")));
        shell.AddChild(panel);
        var transcript = new RichTextLabel { ScrollFollowing = true, SelectionEnabled = true, BbcodeEnabled = false,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 300) };
        transcript.AddThemeFontOverride("normal_font", mono);
        transcript.AddThemeFontSizeOverride("normal_font_size", 14);
        transcript.AddThemeColorOverride("default_color", Color.FromHtml("#E8F0F5"));
        panel.AddChild(transcript);
        var row = new HBoxContainer(); shell.AddChild(row);
        var prompt = Text("operator@kivu-gw$", 14, Accent); prompt.AddThemeFontOverride("font", mono);
        // Autowrap inside an HBox gives the label zero width: it wrapped one letter per line and stretched the row.
        prompt.AutowrapMode = TextServer.AutowrapMode.Off; prompt.VerticalAlignment = VerticalAlignment.Center; row.AddChild(prompt);
        var input = new LineEdit { MaxLength = Ghost.Core.Shell.ShellParser.MaxInputLength, PlaceholderText = "grep Failed /var/log/auth.log | wc -l",
            CustomMinimumSize = new Vector2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        input.AddThemeFontOverride("font", mono); row.AddChild(input);

        var echo = Section(L("ECHO / MENTOR", "ECHO / MENTOR"));
        echo.AddChild(Text(_mentor.RemoteEnabled
            ? L("Claude en ligne, règles hors ligne en secours. Echo ne donne jamais les réponses.", "Claude online, offline rules as fallback. Echo never gives answers.")
            : L("Mentor hors ligne. GHOST_MENTOR=claude active Claude avec ta propre clé.", "Offline mentor. GHOST_MENTOR=claude enables Claude with your own key."), 13, Muted));
        var question = new LineEdit { MaxLength = 500, PlaceholderText = L("Pose une question à Echo", "Ask Echo a question"),
            CustomMinimumSize = new Vector2(0, 40) };
        echo.AddChild(question);
        var answer = Text("", _fontSize, Ink); echo.AddChild(answer);

        void Refresh()
        {
            objectives.Text = string.Join("\n", op.Objectives().Select(o => $"[{(o.Solved ? "x" : " ")}] {o.Id}. {o.Prompt}"));
            var r = op.Report();
            report.Text = $"{r.Solved}/{r.Total} | {L("erreurs", "wrong")} {r.WrongAttempts} | {L("indices", "hints")} {r.HintsUsed} | score {r.Score}" +
                          (r.Completed ? L(" | OPÉRATION TERMINÉE", " | OPERATION COMPLETE") : "");
            transcript.Text = string.Join("\n", _operationTranscript);
        }

        void Run(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var result = op.Execute(value);
            _operationTranscript.Enqueue("$ " + value + "\n" + result.Output);
            while (_operationTranscript.Count > 40) _operationTranscript.Dequeue();
            _operationHistory.Add(value); if (_operationHistory.Count > 60) _operationHistory.RemoveAt(0);
            _operationHistoryIndex = _operationHistory.Count;
            input.Clear(); Refresh(); input.GrabFocus();
        }
        input.TextSubmitted += Run;
        input.GuiInput += e =>
        {
            if (e is not InputEventKey { Pressed: true } key || key.Keycode is not (Key.Up or Key.Down) || _operationHistory.Count == 0) return;
            _operationHistoryIndex = Math.Clamp(_operationHistoryIndex + (key.Keycode == Key.Up ? -1 : 1), 0, _operationHistory.Count);
            input.Text = _operationHistoryIndex == _operationHistory.Count ? "" : _operationHistory[_operationHistoryIndex];
            input.CaretColumn = input.Text.Length; input.AcceptEvent();
        };
        Action(row, L("Exécuter", "Run"), () => Run(input.Text));

        async void Ask()
        {
            var text = question.Text.Trim();
            if (text.Length == 0) return;
            answer.Text = L("Echo réfléchit…", "Echo is thinking…");
            var reply = await _mentor.AskAsync(op.MentorContext(text));
            if (!IsInstanceValid(answer)) return;
            answer.Text = (reply.Notice is null ? "" : "(" + reply.Notice + ")\n") + reply.Text;
            question.Clear();
        }
        question.TextSubmitted += _ => Ask();
        Action(echo, L("Demander à Echo", "Ask Echo"), Ask);

        Refresh();
        input.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void StartOperation(OperationMode mode)
    {
        _operation = new OperationSession((ulong)System.DateTime.UtcNow.Ticks, mode);
        _operationTranscript.Clear();
        _operationTranscript.Enqueue(L("Commence par : cat brief.txt puis objectives", "Start with: cat brief.txt then objectives"));
        _operationHistory.Clear(); _operationHistoryIndex = 0;
        ShowPage("Operations");
    }
}
