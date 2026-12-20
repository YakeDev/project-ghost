using Godot;

namespace Ghost.Desktop.Station;

/// <summary>
/// GHOST design system: one palette, one monospace family, one set of panels and buttons, used everywhere.
/// Inspired by the density and calm of a real SOC console (and eDEX-UI's mood), with its own identity:
/// amber for the current action, turquoise for Echo and confirmations, coral for threats.
/// </summary>
public static class StationTheme
{
    public static readonly Color Abyss = Color.FromHtml("#090F16");
    public static readonly Color Background = Color.FromHtml("#070C12");
    public static readonly Color Surface = Color.FromHtml("#0E151E");
    public static readonly Color PanelRaised = Color.FromHtml("#141E29");
    public static readonly Color Line = Color.FromHtml("#263340");
    public static readonly Color LineBright = Color.FromHtml("#384A5D");
    public static readonly Color Accent = Color.FromHtml("#FFB44D");
    public static readonly Color AccentDim = Color.FromHtml("#533915");
    public static readonly Color AccentGlow = new(1f, 0.706f, 0.302f, 0.18f);
    public static readonly Color Ink = Color.FromHtml("#EAF1F7");
    public static readonly Color Muted = Color.FromHtml("#93A7BA");
    public static readonly Color Faint = Color.FromHtml("#8096AC");
    public static readonly Color Danger = Color.FromHtml("#FF8767");
    public static readonly Color DangerDim = Color.FromHtml("#4A1820");
    public static readonly Color Warning = Color.FromHtml("#FFCF82");
    public static readonly Color Ok = Color.FromHtml("#58E3D2");
    public static readonly Color Null = Color.FromHtml("#B48CFF");

    public static int BaseSize = 16;
    public static int Small => Math.Max(13, BaseSize - 3);
    public static int Body => BaseSize;
    public static int Large => BaseSize + 4;
    public static int Title => BaseSize + 12;

    private static FontFile? _regular, _bold, _light;
    public static Font Regular => _regular ??= LoadFont("res://assets/fonts/JetBrainsMono-Regular.ttf");
    public static Font Bold => _bold ??= LoadFont("res://assets/fonts/JetBrainsMono-Bold.ttf");
    public static Font Light => _light ??= LoadFont("res://assets/fonts/JetBrainsMono-Light.ttf");

    private static FontFile LoadFont(string path)
    {
        if (ResourceLoader.Exists(path) && ResourceLoader.Load(path) is FontFile font) return font;
        // Fallback when assets are not imported yet: the system's monospace font.
        var file = new FontFile();
        var data = Godot.FileAccess.GetFileAsBytes(path);
        if (data.Length > 0) { file.Data = data; return file; }
        return file;
    }

    public static Theme Build()
    {
        var theme = new Theme { DefaultFont = Regular, DefaultFontSize = Body };
        theme.SetColor("font_color", "Label", Ink);
        theme.SetColor("default_color", "RichTextLabel", Ink);
        theme.SetFont("normal_font", "RichTextLabel", Regular);
        theme.SetFont("bold_font", "RichTextLabel", Bold);
        theme.SetFont("mono_font", "RichTextLabel", Regular);

        foreach (var type in new[] { "Button", "CheckBox", "OptionButton" })
        {
            theme.SetStylebox("normal", type, Box(PanelRaised, LineBright));
            theme.SetStylebox("hover", type, Box(Color.FromHtml("#13232F"), Accent));
            theme.SetStylebox("pressed", type, Box(AccentDim, Accent));
            theme.SetStylebox("focus", type, Box(new Color(0, 0, 0, 0), Accent, 2));
            theme.SetStylebox("disabled", type, Box(Surface, Line));
            theme.SetColor("font_color", type, Ink);
            theme.SetColor("font_hover_color", type, Accent);
            theme.SetColor("font_pressed_color", type, Ink);
            theme.SetColor("font_focus_color", type, Ink);
            theme.SetColor("font_disabled_color", type, Faint);
        }
        theme.SetStylebox("normal", "CheckBox", Box(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)));
        theme.SetStylebox("hover", "CheckBox", Box(PanelRaised, Line));
        theme.SetStylebox("pressed", "CheckBox", Box(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)));
        theme.SetStylebox("hover_pressed", "CheckBox", Box(PanelRaised, Line));
        theme.SetIcon("checked", "CheckBox", Icon("<rect x='3' y='3' width='18' height='18' rx='1' fill='#533915' stroke='#FFB44D'/><path d='m7 12 3.5 3.5L17 9' stroke='#FFB44D' stroke-width='2.2' fill='none'/>", 22));
        theme.SetIcon("unchecked", "CheckBox", Icon("<rect x='3' y='3' width='18' height='18' rx='1' fill='none' stroke='#384A5D' stroke-width='1.5'/>", 22));

        theme.SetStylebox("normal", "LineEdit", Box(Abyss, LineBright));
        theme.SetStylebox("focus", "LineEdit", Box(Abyss, Accent, 1));
        theme.SetStylebox("read_only", "LineEdit", Box(Surface, Line));
        theme.SetColor("font_color", "LineEdit", Ink);
        theme.SetColor("font_placeholder_color", "LineEdit", Faint);
        theme.SetColor("caret_color", "LineEdit", Accent);
        theme.SetColor("selection_color", "LineEdit", AccentDim);
        theme.SetStylebox("normal", "TextEdit", Box(Abyss, LineBright));
        theme.SetStylebox("focus", "TextEdit", Box(Abyss, Accent, 1));
        theme.SetColor("font_color", "TextEdit", Ink);
        theme.SetColor("caret_color", "TextEdit", Accent);
        theme.SetFont("font", "TextEdit", Regular);

        theme.SetStylebox("panel", "PanelContainer", Box(Surface, Line));
        theme.SetStylebox("panel", "Panel", Box(Surface, Line));
        theme.SetStylebox("normal", "RichTextLabel", new StyleBoxEmpty());
        theme.SetStylebox("focus", "RichTextLabel", new StyleBoxEmpty());

        var grabber = Icon("<rect x='4' y='4' width='16' height='16' fill='#FFB44D'/>", 14);
        theme.SetIcon("grabber", "HSlider", grabber);
        theme.SetIcon("grabber_highlight", "HSlider", grabber);
        theme.SetStylebox("slider", "HSlider", Flat(Line, 0, 6));
        theme.SetStylebox("grabber_area", "HSlider", Flat(Accent, 0, 6));
        theme.SetStylebox("grabber_area_highlight", "HSlider", Flat(Accent, 0, 6));

        theme.SetStylebox("background", "ProgressBar", Flat(Line, 0, 6));
        theme.SetStylebox("fill", "ProgressBar", Flat(Accent, 0, 6));

        theme.SetStylebox("scroll", "VScrollBar", Flat(new Color(0, 0, 0, 0), 0, 6));
        theme.SetStylebox("grabber", "VScrollBar", Flat(LineBright, 0, 6));
        theme.SetStylebox("grabber_highlight", "VScrollBar", Flat(Accent, 0, 6));
        theme.SetStylebox("grabber_pressed", "VScrollBar", Flat(Accent, 0, 6));
        theme.SetConstant("separation", "HBoxContainer", 10);
        theme.SetConstant("separation", "VBoxContainer", 8);

        theme.SetStylebox("panel", "TooltipPanel", Box(PanelRaised, Accent));
        theme.SetColor("font_color", "TooltipLabel", Ink);
        return theme;
    }

    /// <summary>Flat surfaces, with square corners for bars and soft corners for cards.</summary>
    public static StyleBoxFlat Box(Color background, Color border, int borderWidth = 1, int chamfer = 6, int padding = 12)
    {
        var box = new StyleBoxFlat
        {
            BgColor = background,
            BorderColor = border,
            CornerDetail = 5,
            ContentMarginLeft = padding, ContentMarginRight = padding,
            ContentMarginTop = Math.Max(4, padding - 4), ContentMarginBottom = Math.Max(4, padding - 4)
        };
        box.SetBorderWidthAll(borderWidth);
        box.SetCornerRadiusAll(chamfer);
        return box;
    }

    public static StyleBoxFlat Flat(Color color, int padding = 0, int height = 0)
    {
        var box = new StyleBoxFlat { BgColor = color };
        box.SetContentMarginAll(padding);
        if (height > 0) { box.ContentMarginTop = height / 2f; box.ContentMarginBottom = height / 2f; }
        return box;
    }

    public static Texture2D? Icon(string body, int size, string stroke = "#93A7BA")
    {
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='{size}' height='{size}' viewBox='0 0 24 24' fill='none' stroke='{stroke}' stroke-width='1.6' stroke-linejoin='round' stroke-linecap='round'>{body}</svg>";
        var image = new Image();
        return image.LoadSvgFromString(svg) == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
    }

    // ---------- building blocks ----------

    public static Label Text(string text, int size = 0, Color? color = null, Font? font = null, bool wrap = true)
    {
        var label = new Label { Text = text, AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off };
        label.AddThemeFontSizeOverride("font_size", size == 0 ? Body : size);
        if (color is not null) label.AddThemeColorOverride("font_color", color.Value);
        if (font is not null) label.AddThemeFontOverride("font", font);
        if (wrap) label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return label;
    }

    /// <summary>Small upper-case caption with a numbered index, the signature of every GHOST panel.</summary>
    public static Control Caption(string index, string title, Color? color = null)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var number = Text(index, Small, color ?? Accent, Bold, false);
        row.AddChild(number);
        row.AddChild(Text(title.ToUpperInvariant(), Small, Muted, Bold, false));
        var rule = new ColorRect { Color = Line, CustomMinimumSize = new Vector2(0, 1), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddChild(rule);
        return row;
    }

    /// <summary>A panel with a numbered caption and a body to fill.</summary>
    public static (PanelContainer Panel, VBoxContainer Body) Section(string index, string title, Color? border = null, Color? background = null)
    {
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", Box(background ?? Surface, border ?? Line));
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 10);
        panel.AddChild(body);
        body.AddChild(Caption(index, title, border == Danger ? Danger : index == "ECHO" ? Ok : null));
        return (panel, body);
    }

    public enum ButtonKind { Primary, Secondary, Quiet, Danger }

    public static Button Button(string text, ButtonKind kind = ButtonKind.Secondary, Action? pressed = null, int minWidth = 0)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(minWidth, kind == ButtonKind.Quiet ? 32 : 42),
            FocusMode = Control.FocusModeEnum.All, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        button.AddThemeFontOverride("font", kind == ButtonKind.Quiet ? Regular : Bold);
        button.AddThemeFontSizeOverride("font_size", kind == ButtonKind.Quiet ? Small : Body);
        switch (kind)
        {
            case ButtonKind.Primary:
                button.AddThemeStyleboxOverride("normal", Box(Accent, Accent));
                button.AddThemeStyleboxOverride("hover", Box(Warning, Warning));
                button.AddThemeStyleboxOverride("pressed", Box(Warning, Warning));
                button.AddThemeStyleboxOverride("focus", Box(Colors.Transparent, Ink, 2));
                button.AddThemeColorOverride("font_focus_color", Abyss);
                button.AddThemeColorOverride("font_pressed_color", Abyss);
                button.AddThemeColorOverride("font_hover_color", Abyss);
                button.AddThemeColorOverride("font_color", Abyss);
                break;
            case ButtonKind.Danger:
                button.AddThemeStyleboxOverride("normal", Box(DangerDim, Danger));
                button.AddThemeStyleboxOverride("hover", Box(Danger, Danger));
                button.AddThemeColorOverride("font_hover_color", Abyss);
                button.AddThemeColorOverride("font_color", Danger);
                break;
            case ButtonKind.Quiet:
                button.AddThemeStyleboxOverride("normal", Box(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), padding: 8));
                button.AddThemeStyleboxOverride("hover", Box(PanelRaised, Line, padding: 8));
                button.AddThemeColorOverride("font_color", Muted);
                break;
        }
        if (pressed is not null) button.Pressed += () => { StationAudio.Play(Cue.Click); pressed(); };
        return button;
    }

    public static string Hex(Color c) => c.ToHtml(false);
}
