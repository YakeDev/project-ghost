using Godot;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>Grid, vignette and a slow scan line behind every screen.</summary>
public partial class Backdrop : Control
{
    public bool Animated = true;
    private float _scan;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Process(double delta)
    {
        if (!Animated) return;
        _scan = (_scan + (float)delta * 40) % Math.Max(1, Size.Y);
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Background);
        var grid = new Color(Line, 0.35f);
        for (float x = 0; x < Size.X; x += 48) DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), grid, 1);
        for (float y = 0; y < Size.Y; y += 48) DrawLine(new Vector2(0, y), new Vector2(Size.X, y), grid, 1);
        if (Animated)
            DrawRect(new Rect2(0, _scan, Size.X, 2), new Color(Accent, 0.035f));
    }
}

/// <summary>Live network activity: a scrolling bar graph fed by the caller (or by a gentle random walk).</summary>
public partial class Sparkline : Control
{
    private readonly float[] _values = new float[64];
    private double _clock;
    private float _level = 0.3f;
    private readonly Random _random = new(3);
    public Color Tint = Accent;
    public bool Alarm;

    public override void _Ready() { CustomMinimumSize = new Vector2(120, 22); MouseFilter = MouseFilterEnum.Ignore; }

    public void Push(float value)
    {
        Array.Copy(_values, 1, _values, 0, _values.Length - 1);
        _values[^1] = Mathf.Clamp(value, 0, 1);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _clock += delta;
        if (_clock < 0.12) return;
        _clock = 0;
        _level = Mathf.Clamp(_level + (float)(_random.NextDouble() - 0.5) * 0.25f, 0.08f, Alarm ? 1f : 0.7f);
        Push(Alarm && _random.Next(4) == 0 ? 0.95f : _level);
    }

    public override void _Draw()
    {
        var w = Size.X / _values.Length;
        for (var i = 0; i < _values.Length; i++)
        {
            var h = Math.Max(1, _values[i] * Size.Y);
            var color = Alarm && _values[i] > 0.85f ? Danger : new Color(Tint, 0.35f + 0.65f * i / _values.Length);
            DrawRect(new Rect2(i * w, Size.Y - h, Math.Max(1, w - 1), h), color);
        }
    }
}

/// <summary>Histogram of real data (for example failed logins per time slot), with highlighted slots.</summary>
public partial class ActivityChart : Control
{
    public int[] Values = Array.Empty<int>();
    public string[] Labels = Array.Empty<string>();
    public bool[] Highlight = Array.Empty<bool>();
    public string Unit = "";
    private float _reveal;

    public override void _Ready() { CustomMinimumSize = new Vector2(0, 150); MouseFilter = MouseFilterEnum.Ignore; }

    public override void _Process(double delta)
    {
        if (_reveal >= 1) return;
        _reveal = Math.Min(1, _reveal + (float)delta * 1.6f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Values.Length == 0) return;
        var font = StationTheme.Regular;
        var size = StationTheme.Small;
        var top = 18f;
        var bottom = Size.Y - 22;
        var max = Math.Max(1, Values.Max());
        var w = Size.X / Values.Length;
        DrawLine(new Vector2(0, bottom), new Vector2(Size.X, bottom), Line, 1);
        for (var i = 0; i < Values.Length; i++)
        {
            var h = (bottom - top) * Values[i] / max * _reveal;
            var hot = i < Highlight.Length && Highlight[i];
            DrawRect(new Rect2(i * w + 2, bottom - h, Math.Max(2, w - 4), h), hot ? Danger : new Color(Accent, 0.55f));
            if (hot && Values[i] > 0)
                DrawString(font, new Vector2(i * w, bottom - h - 4), Values[i].ToString(), HorizontalAlignment.Center, w, size, Danger);
            if (i < Labels.Length && Labels[i].Length > 0)
                DrawString(font, new Vector2(i * w, Size.Y - 4), Labels[i], HorizontalAlignment.Center, w, size, Faint);
        }
        if (Unit.Length > 0) DrawString(font, new Vector2(0, 12), Unit, HorizontalAlignment.Left, -1, size, Muted);
    }
}

/// <summary>The six mission stages, current one lit.</summary>
public partial class StageStepper : Control
{
    public string[] Steps = Array.Empty<string>();
    public int Current;

    public override void _Ready() { CustomMinimumSize = new Vector2(560, 34); MouseFilter = MouseFilterEnum.Ignore; }

    public override void _Draw()
    {
        if (Steps.Length == 0) return;
        var font = StationTheme.Bold;
        var size = StationTheme.Small;
        var w = Size.X / Steps.Length;
        for (var i = 0; i < Steps.Length; i++)
        {
            var done = i < Current;
            var active = i == Current;
            var x = i * w;
            var color = active ? Accent : done ? Ok : Muted;
            var y = Size.Y - 6;
            DrawRect(new Rect2(x + 2, y, w - 4, 3), active ? Accent : done ? new Color(Ok, 0.48f) : Line);
            var label = (done ? "✓ " : $"{i + 1} ") + Steps[i];
            size = Math.Clamp((int)(w / (label.Length * 0.62f)), 12, Small);
            DrawString(font, new Vector2(x, y - 9), label, HorizontalAlignment.Center, w, size, color);
        }
    }
}

/// <summary>The incident clock: the attacker's progress along the kill chain, with the time before the next phase.</summary>
public partial class KillChainBar : Control
{
    public (string Label, int At)[] Phases = Array.Empty<(string, int)>();
    public int Elapsed;
    public bool Stopped, Paused;

    public override void _Ready() { CustomMinimumSize = new Vector2(260, 34); MouseFilter = MouseFilterEnum.Ignore; }

    public override void _Draw()
    {
        if (Phases.Length == 0) return;
        var font = StationTheme.Regular;
        var size = StationTheme.Small;
        var end = Math.Max(1, Phases[^1].At + 300);
        var y = Size.Y - 8;
        DrawRect(new Rect2(0, y, Size.X, 4), Line);
        var progress = Math.Min(1f, (float)Elapsed / end);
        DrawRect(new Rect2(0, y, Size.X * progress, 4), Stopped ? Ok : Danger);
        foreach (var (label, at) in Phases)
        {
            var x = Size.X * at / end;
            var reached = at <= Elapsed;
            DrawRect(new Rect2(x - 1, y - 4, 3, 12), reached ? Danger : LineBright);
        }
        var next = Phases.FirstOrDefault(p => p.At > Elapsed);
        var text = Stopped ? "MENACE CONTENUE"
            : Paused ? "HORLOGE EN PAUSE"
            : next.Label is null ? "PHASE FINALE ATTEINTE"
            : $"{next.Label.ToUpperInvariant()} DANS {TimeSpan.FromSeconds(next.At - Elapsed):mm\\:ss}";
        DrawString(font, new Vector2(0, y - 8), text, HorizontalAlignment.Left, Size.X, Math.Min(size, 14), Stopped || Paused ? Ok : Danger);
    }
}

/// <summary>Circular gauge (score, noise...).</summary>
public partial class Ring : Control
{
    public float Value;
    public string Center = "";
    public Color Tint = Accent;

    public override void _Ready() { CustomMinimumSize = new Vector2(96, 96); MouseFilter = MouseFilterEnum.Ignore; }

    public override void _Draw()
    {
        var c = Size / 2;
        var r = Math.Min(Size.X, Size.Y) / 2 - 6;
        DrawArc(c, r, 0, Mathf.Tau, 64, Line, 6, true);
        DrawArc(c, r, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * Mathf.Clamp(Value, 0, 1), 64, Tint, 6, true);
        DrawString(StationTheme.Bold, new Vector2(0, c.Y + 9), Center, HorizontalAlignment.Center, Size.X, StationTheme.Large, Tint);
    }
}

/// <summary>A blinking status dot.</summary>
public partial class Pulse : Control
{
    public Color Tint = Ok;
    private double _t;
    public override void _Ready() { CustomMinimumSize = new Vector2(12, 12); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Process(double delta) { _t += delta; QueueRedraw(); }
    public override void _Draw()
    {
        var a = 0.45f + 0.55f * (float)(0.5 + 0.5 * Math.Sin(_t * 4));
        DrawCircle(Size / 2, 4, new Color(Tint, a));
        DrawArc(Size / 2, 6, 0, Mathf.Tau, 24, new Color(Tint, a * 0.4f), 1);
    }
}
