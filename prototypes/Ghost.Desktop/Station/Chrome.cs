using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>Shared frame pieces: the top bar and the status strip.</summary>
public static class Chrome
{
    public static PanelContainer TopBar(StationApp app, Control? middle, Action? settingsChanged = null, Action? home = null, string homeLabel = "Hub")
    {
        var bar = new PanelContainer();
        bar.AddThemeStyleboxOverride("panel", Box(Surface, Line, chamfer: 0, padding: 14));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 18);
        bar.AddChild(row);
        // Inside a GHOST OS window the desktop already shows the brand, the clock and the settings.
        var windowed = app.Windowed;

        if (!windowed) row.AddChild(new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://assets/night-shift/ghost.svg"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(36, 36),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        });
        var brand = new VBoxContainer();
        brand.AddThemeConstantOverride("separation", 0);
        brand.AddChild(Text("GHOST", Large, Ink, Bold, false));
        brand.AddChild(Text("POSTE OPÉRATEUR", Small - 1 < 12 ? 12 : Small - 1, Faint, Bold, false));
        if (!windowed) { row.AddChild(brand); row.AddChild(Separator()); }

        if (middle is not null) { middle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(middle); }
        else row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });

        var who = new VBoxContainer();
        who.AddThemeConstantOverride("separation", 0);
        who.AddChild(Text("GRADE · " + app.Profile.Grade.ToUpperInvariant(), Small, Ink, Bold, false));
        who.AddChild(Text("Accompagnement · " + app.Profile.Guidance.Label(), Small, Muted, wrap: false));
        if (!windowed)
        {
            row.AddChild(Separator());
            row.AddChild(who);
            row.AddChild(new ClockLabel { Visible = Body <= 19 });
        }
        else who.QueueFree();
        // In a window the title bar already closes it: only a real "back" stays, named after where it leads.
        if (home is not null && !(windowed && (homeLabel == "Bureau" || home.Method.Name == nameof(StationApp.ShowDesktop))))
            row.AddChild(Button(!windowed ? homeLabel : home.Method.Name switch
            {
                nameof(StationApp.ShowHub) => "‹ Missions",
                nameof(StationApp.OpenLab) => "‹ Labo libre",
                _ => "‹ Retour",
            }, ButtonKind.Quiet, home));
        if (!windowed) row.AddChild(Button("Réglages", ButtonKind.Quiet, () => app.OpenSettings(settingsChanged)));
        return bar;
    }

    public static PanelContainer StatusStrip(string left, out Sparkline traffic, out Label status)
    {
        var strip = new PanelContainer();
        strip.AddThemeStyleboxOverride("panel", Box(Abyss, Line, chamfer: 0, padding: 10));
        var row = new HBoxContainer();
        strip.AddChild(row);
        var dot = new Pulse { Tint = Ok };
        dot.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(dot);
        row.AddChild(Text(left, Small, Muted, wrap: false));
        status = Text("", Small, Faint, wrap: false);
        status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        status.HorizontalAlignment = HorizontalAlignment.Right;
        status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        status.ClipText = true;
        row.AddChild(status);
        row.AddChild(Text("TRAFIC", Small, Faint, Bold, false));
        traffic = new Sparkline { CustomMinimumSize = new Vector2(160, 18) };
        row.AddChild(traffic);
        return strip;
    }

    public static Control Separator() => new ColorRect { Color = Line, CustomMinimumSize = new Vector2(1, 30),
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };

    public static string Pips(SkillLevel level) => level switch
    {
        SkillLevel.Maitrisee => "■■■",
        SkillLevel.Pratiquee => "■■□",
        SkillLevel.Decouverte => "■□□",
        _ => "□□□"
    };

    public static string LevelName(SkillLevel level) => level switch
    {
        SkillLevel.Maitrisee => "Maîtrisée",
        SkillLevel.Pratiquee => "Pratiquée",
        SkillLevel.Decouverte => "Découverte",
        _ => "À découvrir"
    };

    public static string SideName(MissionSide side) => side == MissionSide.Defense ? "DÉFENSE" : "ATTAQUE";
}

/// <summary>Local time, ticking.</summary>
public partial class ClockLabel : Label
{
    private double _t = 1;
    public override void _Ready()
    {
        AddThemeFontOverride("font", StationTheme.Bold);
        AddThemeFontSizeOverride("font_size", StationTheme.Large);
        AddThemeColorOverride("font_color", StationTheme.Ink);
        VerticalAlignment = VerticalAlignment.Center;
    }
    public override void _Process(double delta)
    {
        if ((_t += delta) < 1) return;
        _t = 0;
        Text = DateTime.Now.ToString("HH:mm:ss");
    }
}
