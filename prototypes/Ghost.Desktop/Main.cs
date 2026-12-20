using Godot;
using Ghost.Core.Terminal;

namespace Ghost.Desktop;

public partial class Main : Control
{
    private readonly VirtualTerminal _terminal = new();
    private SessionStore _store = null!;
    private readonly List<string> _commands = new();
    private readonly Queue<string> _lines = new();
    private RichTextLabel _output = null!;
    private LineEdit _input = null!;
    private TextEdit _journal = null!;
    private Label _status = null!;
    private Button _save = null!;
    private bool _dirty;
    private bool _recoveryNeedsConfirmation;
    private int _historyIndex;
    private string _historyDraft = "";
    private static readonly Color Background = Color.FromHtml("#101318");
    private static readonly Color Surface = Color.FromHtml("#171C24");
    private static readonly Color TerminalBackground = Color.FromHtml("#0B111A");
    private static readonly Color Ink = Color.FromHtml("#E8EDF2");
    private static readonly Color Accent = Color.FromHtml("#79D4DF");
    private static readonly Color Muted = Color.FromHtml("#AAB6C5");

    public override void _Ready()
    {
        var backdrop = new ColorRect { Color = Background, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "top", "right", "bottom" })
            margin.AddThemeConstantOverride("margin_" + side, 20);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 12);
        margin.AddChild(root);
        var header = LabelOf("G H O S T  /  GENESIS", 24, Accent);
        root.AddChild(header);
        var context = LabelOf("2026  //  OFFLINE  //  SIMULATION", 15, Muted);
        root.AddChild(context);
        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(tabs);
        tabs.AddThemeStyleboxOverride("panel", PanelStyle(Surface));

        var terminalTab = new VBoxContainer { Name = "Terminal" };
        terminalTab.AddThemeConstantOverride("separation", 8);
        tabs.AddChild(terminalTab);
        var shell = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        shell.AddThemeStyleboxOverride("panel", PanelStyle(TerminalBackground));
        terminalTab.AddChild(shell);
        var terminalLayout = new VBoxContainer();
        shell.AddChild(terminalLayout);
        terminalLayout.AddChild(LabelOf("VIRTUAL SHELL  /  v0.0.2", 14, Accent));

        var mono = new SystemFont
        {
            FontNames = new[] { "JetBrains Mono", "IBM Plex Mono", "Cascadia Mono", "Consolas", "monospace" }
        };
        _output = new RichTextLabel
        {
            BbcodeEnabled = false,
            ScrollFollowing = true,
            SelectionEnabled = true,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 150)
        };
        _output.AddThemeFontOverride("normal_font", mono);
        _output.AddThemeFontSizeOverride("normal_font_size", 18);
        _output.AddThemeColorOverride("default_color", Ink);
        terminalLayout.AddChild(_output);
        var promptRow = new HBoxContainer();
        terminalLayout.AddChild(promptRow);
        var prompt = LabelOf(VirtualTerminal.Prompt, 17, Accent);
        prompt.AddThemeFontOverride("font", mono);
        promptRow.AddChild(prompt);
        _input = new LineEdit
        {
            PlaceholderText = "help",
            MaxLength = VirtualTerminal.MaxInputLength,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(80, 44)
        };
        _input.AddThemeFontOverride("font", mono);
        _input.AddThemeFontSizeOverride("font_size", 18);
        promptRow.AddChild(_input);
        var run = new Button { Text = "Run", CustomMinimumSize = new Vector2(64, 44) };
        promptRow.AddChild(run);
        run.Pressed += () => Execute(_input.Text);
        _input.TextSubmitted += Execute;
        _input.GuiInput += OnTerminalInput;

        var inbox = new VBoxContainer { Name = "Inbox" };
        tabs.AddChild(inbox);
        inbox.AddChild(LabelOf("ECHO  /  Welcome to GHOST", 20, Accent));
        inbox.AddChild(new Label
        {
            Text = "This is the technical training workspace. Try the virtual terminal, inspect the two synthetic files, then record an observation in the journal. This is not the final GEN-01 mission.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        var journalTab = new VBoxContainer { Name = "Journal" };
        tabs.AddChild(journalTab);
        journalTab.AddChild(LabelOf("EVIDENCE NOTE  /  synthetic data only", 16, Accent));
        _journal = new TextEdit
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            PlaceholderText = "Write your observation here..."
        };
        journalTab.AddChild(_journal);
        var footer = new HBoxContainer();
        root.AddChild(footer);
        _status = LabelOf("Initializing...", 14, Muted);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(_status);
        _save = new Button { Text = "Save session", CustomMinimumSize = new Vector2(120, 44) };
        footer.AddChild(_save);
        _save.Pressed += () => Save(explicitRequest: true);
        tabs.TabChanged += index => { if (index == 0) _input.GrabFocus(); };

        _store = new SessionStore(ProjectSettings.GlobalizePath("user://ghost-spike-v1.json"));
        var loaded = _store.Load();
        Append("GHOST // virtual session\nType help to inspect supported commands.");
        foreach (var command in loaded.Snapshot.Commands)
        {
            _commands.Add(command);
            Append(VirtualTerminal.Prompt + " " + command + "\n" + _terminal.Execute(command).Output);
        }
        _journal.Text = loaded.Snapshot.Note;
        _historyIndex = _commands.Count;
        _recoveryNeedsConfirmation = loaded.RequiresConfirmation;
        _journal.TextChanged += () =>
        {
            _dirty = true;
            _save.Disabled = _journal.Text.Length > SessionStore.MaxNoteLength;
            _status.Text = _save.Disabled
                ? "Note too long. Limit: 4096 characters."
                : "Unsaved journal changes.";
        };
        _dirty = false;
        _status.Text = loaded.Status;
        _input.GrabFocus();
    }

    private void Execute(string input)
    {
        var result = _terminal.Execute(input);
        // Avoid persisting rejected or potentially sensitive unknown input.
        Append(VirtualTerminal.Prompt + " " + (result.IsSuccess ? input : "[rejected input]") +
            "\n" + result.Output);
        _input.Clear();
        _historyDraft = "";
        if (result.IsSuccess)
        {
            _commands.Add(input);
            if (_commands.Count > SessionStore.MaxCommands) _commands.RemoveAt(0);
            _dirty = true;
            Save(explicitRequest: false);
        }
        else
        {
            _status.Text = "Command rejected in the virtual environment." +
                (_dirty ? " Unsaved changes." : "");
        }
        _historyIndex = _commands.Count;
        _input.GrabFocus();
    }

    private void OnTerminalInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true } key ||
            key.Keycode is not (Key.Up or Key.Down) || _commands.Count == 0)
            return;

        if (_historyIndex == _commands.Count)
            _historyDraft = _input.Text;
        _historyIndex = Math.Clamp(_historyIndex +
            (key.Keycode == Key.Up ? -1 : 1), 0, _commands.Count);
        _input.Text = _historyIndex == _commands.Count
            ? _historyDraft : _commands[_historyIndex];
        _input.CaretColumn = _input.Text.Length;
        _input.AcceptEvent();
    }

    private void Save(bool explicitRequest)
    {
        if (_journal.Text.Length > SessionStore.MaxNoteLength)
        {
            _status.Text = "Note too long; shorten it before saving.";
            return;
        }
        if (_recoveryNeedsConfirmation && !explicitRequest)
        {
            _status.Text = "Invalid prior save preserved. Choose Save session to replace it.";
            return;
        }
        var success = _store.Save(new(1, _commands.ToArray(), _journal.Text));
        if (success) _recoveryNeedsConfirmation = false;
        _dirty = !success;
        _status.Text = success ? "Session saved locally." : "Save failed. Changes remain in memory.";
    }

    private void Append(string text)
    {
        _lines.Enqueue(text);
        while (_lines.Count > SessionStore.MaxCommands + 1) _lines.Dequeue();
        _output.Text = string.Join("\n\n", _lines);
    }

    private static Label LabelOf(string text, int size, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static StyleBoxFlat PanelStyle(Color color) => new()
    {
        BgColor = color,
        CornerRadiusTopLeft = 8,
        CornerRadiusTopRight = 8,
        CornerRadiusBottomLeft = 8,
        CornerRadiusBottomRight = 8,
        ContentMarginLeft = 14,
        ContentMarginRight = 14,
        ContentMarginTop = 12,
        ContentMarginBottom = 12
    };
}
