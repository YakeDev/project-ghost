using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The operator card and the internal certifications: who you are on the GHOST network,
/// what you have earned, and exactly what is left for the next certification.
/// </summary>
public partial class CardScreen : Control, IRefreshable
{
    private readonly StationApp _app;
    private readonly Action _back;

    public CardScreen(StationApp app, Action back) { _app = app; _back = back; }

    public override void _Ready() => Rebuild();

    public void Rebuild()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        var card = OperatorCard.Build(_app.Profile);
        var root = RulesScreen.Frame(this, _app, "CARTE D'OPÉRATEUR",
            $"{card.Certificates.Count}/{Certifications.All.Count} certification(s) · internes à GHOST, sans valeur officielle", _back);
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 18);
        root.AddChild(columns);

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 14);
        columns.AddChild(left);
        left.AddChild(Card(card));
        left.AddChild(Identity());

        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.3f };
        right.AddThemeConstantOverride("separation", 14);
        columns.AddChild(right);
        foreach (var cert in Certifications.All) right.AddChild(CertPanel(cert));
    }

    private Control Card(OperatorCard card)
    {
        var (panel, body) = Section("ID", "Réseau GHOST", Accent, PanelRaised);
        body.AddChild(Text(card.Callsign, Title, Accent, Bold, false));
        body.AddChild(Text($"{card.Matricule} · grade {card.Grade}", Body, Ink, wrap: false));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 6);
        body.AddChild(grid);
        void Row(string label, string value, Color color)
        {
            grid.AddChild(Text(label, Small, Muted, wrap: false));
            grid.AddChild(Text(value, Small, color, Bold, false));
        }
        Row("Missions réussies", $"{card.Missions}/{card.MissionsTotal}", card.Missions == card.MissionsTotal ? Ok : Ink);
        Row("Compétences maîtrisées", card.Mastered.ToString(), card.Mastered > 0 ? Ok : Ink);
        Row("Pratiquées ou plus", card.Practiced.ToString(), Ink);
        Row("Garde de nuit", card.WatchBest == 0 ? "—" : $"{card.WatchBest} pts", Ink);
        Row("Chasse", card.HuntBest == 0 ? "—" : $"{card.HuntBest} pts", Ink);
        Row("Tableau d'enquête", $"{card.Clues}/{card.CluesTotal}", StationTheme.Null);
        Row("Réputation", card.Standing, Warning);

        var badges = new HFlowContainer();
        badges.AddThemeConstantOverride("h_separation", 8);
        badges.AddThemeConstantOverride("v_separation", 8);
        body.AddChild(badges);
        foreach (var cert in Certifications.All)
        {
            var earned = card.Certificates.Any(c => c.Cert.Id == cert.Id);
            badges.AddChild(Badge(cert.Code, earned));
        }
        body.AddChild(Button("Copier la carte (texte)", ButtonKind.Quiet, () =>
        {
            DisplayServer.ClipboardSet(card.ToText());
            _app.Toast("Carte copiée dans le presse-papiers.");
        }));
        return panel;
    }

    private static Control Badge(string code, bool earned)
    {
        var box = new PanelContainer();
        var style = new StyleBoxFlat
        {
            BgColor = earned ? AccentDim : Surface,
            BorderColor = earned ? Accent : Line,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4
        };
        style.SetBorderWidthAll(1);
        box.AddThemeStyleboxOverride("panel", style);
        box.AddChild(Text((earned ? "✓ " : "○ ") + code, Small, earned ? Accent : Faint, Bold, false));
        return box;
    }

    private Control Identity()
    {
        var (panel, body) = Section("NOM", "Indicatif");
        body.AddChild(Text("Le nom affiché sur ta carte. Lettres, chiffres, - et _ ; 20 caractères au plus.", Small, Muted));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        body.AddChild(row);
        var input = new LineEdit
        {
            Text = _app.Profile.Callsign, PlaceholderText = OperatorCard.DefaultCallsign,
            MaxLength = OperatorCard.MaxCallsign, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        row.AddChild(input);
        void Apply()
        {
            _app.Profile.Callsign = OperatorCard.CleanCallsign(input.Text);
            _app.Save();
            Rebuild();
        }
        input.TextSubmitted += _ => Apply();
        row.AddChild(Button("Enregistrer", ButtonKind.Secondary, Apply));
        return panel;
    }

    private static string FrenchDate(string iso) =>
        DateTime.TryParseExact(iso, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var d) ? d.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) : iso;

    private Control CertPanel(Certification cert)
    {
        var profile = _app.Profile;
        var earned = profile.Certificates.TryGetValue(cert.Id, out var date);
        var (panel, body) = Section(cert.Code, cert.Name, earned ? Ok : LineBright);
        body.AddChild(Text(earned ? $"Obtenue le {FrenchDate(date!)}" : $"{cert.MetCount(profile)}/{cert.Requirements.Count} condition(s) remplie(s)",
            Small, earned ? Ok : Warning, Bold, false));
        body.AddChild(Text(cert.Summary, Small, Ink));
        foreach (var requirement in cert.Requirements)
        {
            var met = requirement.Met(profile);
            body.AddChild(Text((met ? "✓ " : "○ ") + requirement.Label, Small, met ? Ok : Muted));
        }
        return panel;
    }
}
