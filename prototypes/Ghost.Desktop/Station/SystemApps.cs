using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>The station's notepad: one page, saved in the profile a moment after each change.</summary>
public partial class NotepadView : PanelContainer
{
    private readonly StationApp _app;
    private TextEdit _text = null!;
    private Label _status = null!;
    private double _dirty = -1;

    public NotepadView(StationApp app) => _app = app;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 10));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        AddChild(col);
        _text = new TextEdit
        {
            Text = _app.Profile.Notes, SizeFlagsVertical = SizeFlags.ExpandFill, WrapMode = TextEdit.LineWrappingMode.Boundary,
            PlaceholderText = "Tes notes d'enquête : pistes, adresses, heures, questions…\nElles restent ici d'une session à l'autre.",
            HighlightCurrentLine = true
        };
        _text.AddThemeFontOverride("font", Regular);
        _text.AddThemeFontSizeOverride("font_size", Body);
        _text.TextChanged += () =>
        {
            if (_text.Text.Length > OperatorProfile.MaxNotes) _text.Text = _text.Text[..OperatorProfile.MaxNotes];
            _dirty = 0.8;
            _status.Text = "Modifié…";
        };
        col.AddChild(_text);
        _status = Text("Enregistré automatiquement", Small, Faint, wrap: false);
        col.AddChild(_status);
    }

    public override void _Process(double delta)
    {
        if (_dirty < 0 || (_dirty -= delta) > 0) return;
        _dirty = -1;
        Flush();
    }

    public override void _ExitTree() { if (_dirty >= 0) Flush(); }

    private void Flush()
    {
        _app.Profile.Notes = _text.Text;
        _app.Save();
        if (IsInstanceValid(_status)) _status.Text = "Enregistré · " + DateTime.Now.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Focus() => _text?.CallDeferred(Control.MethodName.GrabFocus);
}

/// <summary>Task manager: processes of the station with simulated load; the hidden ones need "Tous les processus".</summary>
public partial class TaskManagerView : PanelContainer
{
    private readonly Func<HomeStation> _machine;
    private HomeStation _home => _machine();
    private VBoxContainer _rows = null!;
    private Label _status = null!;
    private bool _all;
    private int _selected = -1;
    private double _tick;
    private readonly Random _noise = new(7);

    public TaskManagerView(Func<HomeStation> machine) => _machine = machine;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 12));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        AddChild(col);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 10);
        col.AddChild(bar);
        bar.AddChild(Text("Processus", Body, Ink, Bold, false));
        bar.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var all = new CheckBox { Text = "Tous les processus" };
        all.Toggled += on => { _all = on; Fill(); };
        bar.AddChild(all);
        bar.AddChild(Button("Terminer", ButtonKind.Danger, End));
        var header = Row("PID", "UTILISATEUR", "CPU", "MÉM.", "ÉTAT", "COMMANDE", Muted);
        col.AddChild(header);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        col.AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_rows);
        _status = Text("Sélectionne un processus pour le terminer.", Small, Faint);
        col.AddChild(_status);
        Fill();
    }

    private static HBoxContainer Row(string pid, string user, string cpu, string mem, string state, string command, Color color)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        foreach (var (text, width) in new[] { (pid, 56), (user, 110), (cpu, 56), (mem, 56), (state, 52) })
        {
            var cell = Text(text, Small, color, wrap: false);
            cell.CustomMinimumSize = new Vector2(width, 0);
            row.AddChild(cell);
        }
        var cmd = Text(command, Small, color, wrap: false);
        cmd.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        cmd.ClipText = true;
        row.AddChild(cmd);
        return row;
    }

    private void Fill()
    {
        if (_rows is null) return;
        foreach (var child in _rows.GetChildren()) child.QueueFree();
        foreach (var p in _home.Processes.Where(p => _all || !p.Hidden))
        {
            var jitter = p.Cpu <= 0 ? 0 : Math.Max(0, p.Cpu + (_noise.NextDouble() - 0.5) * p.Cpu);
            var row = Row(p.Pid.ToString(System.Globalization.CultureInfo.InvariantCulture), p.User, $"{jitter:0.0} %", $"{p.Memory:0.0} %", p.State,
                p.Command, p.Hidden ? Null : p.Pid == _selected ? Accent : Ink);
            var pick = new Button { Flat = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 26) };
            pick.AddChild(row);
            row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            row.MouseFilter = MouseFilterEnum.Ignore;
            foreach (var c in row.GetChildren().OfType<Control>()) c.MouseFilter = MouseFilterEnum.Ignore;
            var pid = p.Pid;
            pick.Pressed += () => { _selected = pid; Fill(); };
            _rows.AddChild(pick);
        }
    }

    public override void _Process(double delta)
    {
        if ((_tick += delta) < 2) return;
        _tick = 0;
        Fill();
    }

    private void End()
    {
        if (_selected < 0) { _status.Text = "Sélectionne d'abord un processus."; return; }
        var result = _home.Execute("kill " + _selected);
        _status.Text = result.Output;
        _status.AddThemeColorOverride("font_color", result.IsSuccess ? Ok : Warning);
        StationAudio.Play(result.IsSuccess ? Cue.Confirm : Cue.Error);
    }
}

/// <summary>The intranet browser: address bar, back button, pages built by <see cref="Intranet"/>. No Internet.</summary>
public partial class BrowserView : PanelContainer
{
    private readonly StationApp _app;
    private readonly Stack<string> _back = new();
    private string _address = Intranet.Home;
    private LineEdit _bar = null!;
    private VBoxContainer _page = null!;
    private ScrollContainer _scroll = null!;

    public BrowserView(StationApp app) => _app = app;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Box(Abyss, Line, padding: 0));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 0);
        AddChild(col);
        var chrome = new PanelContainer();
        chrome.AddThemeStyleboxOverride("panel", Flat(PanelRaised, 8));
        col.AddChild(chrome);
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 8);
        chrome.AddChild(bar);
        bar.AddChild(Button("‹", ButtonKind.Quiet, Back, 40));
        bar.AddChild(Button("⌂", ButtonKind.Quiet, () => Go(Intranet.Home), 40));
        _bar = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 34) };
        _bar.TextSubmitted += Go;
        bar.AddChild(_bar);
        var nav = new HBoxContainer();
        nav.AddThemeConstantOverride("separation", 4);
        var navPanel = new PanelContainer();
        navPanel.AddThemeStyleboxOverride("panel", Flat(Surface, 6));
        navPanel.AddChild(nav);
        col.AddChild(navPanel);
        foreach (var link in Intranet.Navigation) nav.AddChild(Button(link.Label, ButtonKind.Quiet, () => Go(link.Address)));
        _scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        col.AddChild(_scroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 22);
        _scroll.AddChild(margin);
        _page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _page.AddThemeConstantOverride("separation", 12);
        margin.AddChild(_page);
        Render();
    }

    private void Go(string address)
    {
        if (address.Trim() == _address) return;
        _back.Push(_address);
        _address = address.Trim();
        Render();
    }

    private void Back()
    {
        if (_back.Count == 0) return;
        _address = _back.Pop();
        Render();
    }

    private void Render()
    {
        var page = Intranet.Open(_address, _app.Profile);
        _address = page.Address;
        _bar.Text = page.Address;
        foreach (var child in _page.GetChildren()) child.QueueFree();
        _page.AddChild(Text(page.Title, Title, Ink, Bold));
        foreach (var paragraph in page.Paragraphs) _page.AddChild(Text(paragraph, Body, paragraph.StartsWith("Actualité", StringComparison.Ordinal) ? Muted : Ink));
        foreach (var link in page.Links)
        {
            var b = Button(link.Label + "  ›", ButtonKind.Secondary, () => Go(link.Address));
            b.Alignment = HorizontalAlignment.Left;
            _page.AddChild(b);
        }
        _scroll.ScrollVertical = 0;
        StationAudio.Play(Cue.Click);
    }

    public void Focus() => _bar?.CallDeferred(Control.MethodName.GrabFocus);
}
