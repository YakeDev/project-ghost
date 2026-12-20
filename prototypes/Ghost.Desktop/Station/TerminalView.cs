using Godot;
using Ghost.Core.Shell;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The simulated terminal: fills its zone and resizes with the window, the command line stays at the bottom.
/// Tab completes, Up/Down walk the history, Ctrl+L clears, Ctrl+C drops the current line, and the usual
/// readline keys work: Ctrl+A/E start/end of line, Ctrl+U/K cut before/after the caret, Ctrl+W cuts a word.
/// </summary>
public partial class TerminalView : PanelContainer
{
    public const int MaxLines = 1500;

    private readonly Func<string, ShellResult> _execute;
    private readonly Func<string, Completion> _complete;
    private readonly Func<string> _prompt;
    private RichTextLabel _output = null!;
    private TerminalInput _input = null!;
    public LineEdit Input => _input;
    private Label _promptLabel = null!;
    private readonly List<string> _history = new();
    private int _historyIndex, _lines;
    private double _lastKey;
    private readonly List<(string Text, Color Color)> _buffer = new();

    public event Action<string, ShellResult>? CommandRun;

    public TerminalView(Func<string, ShellResult> execute, Func<string, Completion> complete, Func<string> prompt)
    {
        _execute = execute;
        _complete = complete;
        _prompt = prompt;
    }

    public override void _Ready()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 14));
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        AddChild(column);

        _output = new RichTextLabel
        {
            ScrollFollowing = true, SelectionEnabled = true, ContextMenuEnabled = true, BbcodeEnabled = false,
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 120), FocusMode = FocusModeEnum.Click, AutowrapMode = TextServer.AutowrapMode.Word
        };
        _output.AddThemeFontOverride("normal_font", Regular);
        _output.AddThemeFontSizeOverride("normal_font_size", Body);
        _output.AddThemeColorOverride("default_color", Ink);
        _output.AddThemeColorOverride("selection_color", AccentDim);
        column.AddChild(_output);

        var rule = new ColorRect { Color = Line, CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };
        column.AddChild(rule);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        column.AddChild(row);
        _promptLabel = Text(_prompt(), Body, Ok, Bold, false);
        _promptLabel.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_promptLabel);
        _input = new TerminalInput
        {
            MaxLength = ShellParser.MaxInputLength, SizeFlagsHorizontal = SizeFlags.ExpandFill, CaretBlink = true,
            PlaceholderText = "tape une commande (Tab complète, ↑ rappelle)", ContextMenuEnabled = true,
            CustomMinimumSize = new Vector2(0, 34), KeepEditingOnTextSubmit = true
        };
        var flat = Box(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), padding: 2);
        _input.AddThemeStyleboxOverride("normal", flat);
        _input.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, LineBright, padding: 2));
        _input.AddThemeFontOverride("font", Regular);
        _input.AddThemeFontSizeOverride("font_size", Body);
        row.AddChild(_input);
        _input.TextSubmitted += Run;
        _input.Key += OnKey;
        _input.TextChanged += _ =>
        {
            var now = Time.GetTicksMsec() / 1000.0;
            if (now - _lastKey > 0.05) StationAudio.Play(Cue.Key);
            _lastKey = now;
        };
        foreach (var (text, color) in _buffer) Write(text, color);
        _buffer.Clear();
    }

    public void RefreshType()
    {
        if (_output is null) return;
        _output.AddThemeFontSizeOverride("normal_font_size", Body);
        _input.AddThemeFontSizeOverride("font_size", Body);
        _promptLabel.AddThemeFontSizeOverride("font_size", Body);
    }

    public void Focus() => _input?.CallDeferred(Control.MethodName.GrabFocus);

    /// <summary>Puts a command on the line (from a tutorial chip) without running it.</summary>
    public void Paste(string command)
    {
        _input.Text = command;
        _input.CaretColumn = command.Length;
        Focus();
    }

    public void Print(string text, Color? color = null)
    {
        if (_output is null) { _buffer.Add((text, color ?? Ink)); return; }
        Write(text, color ?? Ink);
    }

    private void Write(string text, Color color)
    {
        _lines += text.Count(c => c == '\n') + 1;
        if (_lines > MaxLines)
        {
            _output.Clear();
            _lines = text.Count(c => c == '\n') + 1;
            _output.PushColor(Faint);
            _output.AddText("[… sortie plus ancienne effacée]\n");
            _output.Pop();
        }
        _output.PushColor(color);
        _output.AddText(text + "\n");
        _output.Pop();
    }

    public void Run(string value)
    {
        value = value.Trim();
        if (value.Length == 0) return;
        if (value is "clear" or "cls") { Clear(); _input.Clear(); return; }
        Print($"{_prompt()} {value}", Ok);
        var result = _execute(value);
        if (result.Output.Length > 0) Print(result.Output, result.IsSuccess ? Ink : Danger);
        if (!result.IsSuccess) StationAudio.Play(Cue.Error);
        _history.Remove(value);
        _history.Add(value);
        if (_history.Count > 100) _history.RemoveAt(0);
        _historyIndex = _history.Count;
        _input.Clear();
        _promptLabel.Text = _prompt();
        CommandRun?.Invoke(value, result);
    }

    public void Clear()
    {
        _output.Clear();
        _lines = 0;
    }

    /// <summary>Returns true when the terminal consumed the key.</summary>
    private bool OnKey(InputEventKey key)
    {
        switch (key.Keycode)
        {
            case Key.Tab when key.ShiftPressed:
                // Shift+Tab leaves the terminal, so the rest of the workstation stays reachable by keyboard.
                _input.FindPrevValidFocus()?.GrabFocus();
                return true;
            case Key.Escape:
                _input.FindNextValidFocus()?.GrabFocus();
                return true;
            case Key.Tab:
                var completion = _complete(_input.Text);
                if (completion.Candidates.Count > 1 && completion.Text == _input.Text)
                    Print(string.Join("   ", completion.Candidates.Take(40)), Muted);
                _input.Text = completion.Text;
                _input.CaretColumn = _input.Text.Length;
                return true;
            case Key.Up or Key.Down when _history.Count > 0:
                _historyIndex = Math.Clamp(_historyIndex + (key.Keycode == Key.Up ? -1 : 1), 0, _history.Count);
                _input.Text = _historyIndex == _history.Count ? "" : _history[_historyIndex];
                _input.CaretColumn = _input.Text.Length;
                return true;
            case Key.L when key.CtrlPressed:
                Clear();
                return true;
            case Key.A when key.CtrlPressed && !key.ShiftPressed:
                _input.Deselect();
                _input.CaretColumn = 0;
                return true;
            case Key.E when key.CtrlPressed:
                _input.CaretColumn = _input.Text.Length;
                return true;
            case Key.U when key.CtrlPressed:
                _input.Text = _input.Text[_input.CaretColumn..];
                _input.CaretColumn = 0;
                return true;
            case Key.K when key.CtrlPressed:
                _input.Text = _input.Text[.._input.CaretColumn];
                _input.CaretColumn = _input.Text.Length;
                return true;
            case Key.W when key.CtrlPressed:
            {
                var caret = _input.CaretColumn;
                var start = caret;
                while (start > 0 && _input.Text[start - 1] == ' ') start--;
                while (start > 0 && _input.Text[start - 1] != ' ') start--;
                _input.Text = _input.Text[..start] + _input.Text[caret..];
                _input.CaretColumn = start;
                return true;
            }
            case Key.C when key.CtrlPressed && !_input.HasSelection():
                Print($"{_prompt()} {_input.Text}^C", Faint);
                _input.Clear();
                return true;
        }
        return false;
    }
}

/// <summary>
/// The command line. Tab belongs to completion here: the key is consumed before Godot's focus navigation sees it
/// (ui_focus_next), so it never jumps to another control. Shift+Tab and Échap leave the terminal.
/// </summary>
public partial class TerminalInput : LineEdit
{
    public event Func<InputEventKey, bool>? Key;

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true } key && Key is not null && Key(key))
        {
            AcceptEvent();
            return;
        }
        base._GuiInput(e);
    }
}
