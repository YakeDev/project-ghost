using Godot;
using Ghost.Core.Station;
using static Ghost.Desktop.Station.StationTheme;

namespace Ghost.Desktop.Station;

/// <summary>
/// The hub between missions: three cards (Continuer, Parcours, Labo libre) and the inbox.
/// New tools appear here one by one, as the operator unlocks them.
/// </summary>
public partial class HubScreen : Control, IRefreshable
{
    private readonly StationApp _app;

    public HubScreen(StationApp app) => _app = app;

    public override void _Ready() => Rebuild();

    public void Rebuild()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var subtitle = Text("MISSIONS · QUARTIER GÉNÉRAL", Small, Muted, Bold, false);
        subtitle.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        root.AddChild(Chrome.TopBar(_app, subtitle, Rebuild, _app.ShowDesktop, "Bureau"));

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        root.AddChild(scroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right", "top", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 24);
        scroll.AddChild(margin);
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 18);
        margin.AddChild(page);

        var cards = new HBoxContainer();
        cards.AddThemeConstantOverride("separation", 18);
        page.AddChild(cards);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.6f };
        left.AddThemeConstantOverride("separation", 18);
        cards.AddChild(left);
        left.AddChild(ContinueCard());
        left.AddChild(OperationsList());
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeConstantOverride("separation", 18);
        cards.AddChild(right);
        right.AddChild(PathCard());
        right.AddChild(LabCard());
        var extras = HubExtensions.Cards(_app).ToArray();
        for (var i = 0; i < extras.Length; i++) (i % 2 == 0 ? left : right).AddChild(extras[i]);
        page.AddChild(Inbox());

        root.AddChild(Chrome.StatusStrip("Réseau GHOST · connecté · sauvegarde automatique", out _, out var status));
        status.Text = $"{_app.Profile.Missions.Values.Sum(m => m.Completions)} mission(s) réussie(s)";
    }

    private IMissionDefinition? NextMission() =>
        MissionCatalog.All.FirstOrDefault(d => d.Requires.All(_app.Profile.Completed) && !_app.Profile.Completed(d.Id));

    private Control ContinueCard()
    {
        var (panel, body) = Section("01", "Continuer", Accent, PanelRaised);
        panel.CustomMinimumSize = new Vector2(0, 260);
        if (MissionRun.TryRestore(_app.Profile.Active, out var active))
        {
            var run = active!;
            MissionHeader(body, run.Blueprint.Code, run.Blueprint.Title, run.Side, run.Blueprint.Alert.Title);
            body.AddChild(Text($"En cours · étape « {run.Stage.Label(run.Side)} » · niveau {run.Guidance.Label()} · {run.Evidence().Count}/{run.Blueprint.Scenario.Objectives.Count} preuves",
                Body, Warning));
            var row = new HBoxContainer();
            body.AddChild(row);
            var resume = Button("Reprendre la mission  ›", ButtonKind.Primary, _app.ResumeMission, 300);
            row.AddChild(resume);
            row.AddChild(Button("Abandonner", ButtonKind.Quiet, () => Confirm("Abandonner la mission en cours ? Ta progression dans cette mission sera perdue.", () =>
            {
                _app.Profile.Active = null; _app.Save(); Rebuild();
            })));
            resume.CallDeferred(Control.MethodName.GrabFocus);
            return panel;
        }
        var next = NextMission();
        if (next is null)
        {
            body.AddChild(Text("Toutes les opérations disponibles sont réussies.", Large, Ink, Bold));
            body.AddChild(Text("Rejoue-les en Expert sur de nouvelles graines pour maîtriser leurs compétences, et garde un œil sur ton tableau d'enquête.", Body, Muted));
            return panel;
        }
        var blueprint = next.Build(1);
        MissionHeader(body, next.Code, next.Title, next.Side, next.Summary);
        body.AddChild(Text($"Durée estimée : {(next.Id == "OP-01" ? "20 à 30 min" : "20 à 40 min")} · Techniques : " +
                           string.Join(", ", blueprint.Techniques.Where(t => t.Correct).Select(t => t.Id)), Small, Muted));
        var start = Button($"Commencer {next.Code}  ›", ButtonKind.Primary, () => _app.StartMission(next, _app.Profile.Guidance), 300);
        start.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        body.AddChild(start);
        body.AddChild(Text($"Niveau d'accompagnement : {_app.Profile.Guidance.Label()}. {_app.Profile.Guidance.Description()}", Small, Faint));
        start.CallDeferred(Control.MethodName.GrabFocus);
        return panel;
    }

    private static void MissionHeader(VBoxContainer body, string code, string title, MissionSide side, string line)
    {
        var head = new HBoxContainer();
        body.AddChild(head);
        head.AddChild(Text(code, Title, Accent, Bold, false));
        var name = new VBoxContainer();
        name.AddThemeConstantOverride("separation", 0);
        head.AddChild(name);
        name.AddChild(Text(title.ToUpperInvariant(), Large, Ink, Bold, false));
        name.AddChild(Text(Chrome.SideName(side), Small, side == MissionSide.Defense ? Ok : Danger, Bold, false));
        body.AddChild(Text(line, Large, Ink));
    }

    private Control OperationsList()
    {
        var (panel, body) = Section("02", "Opérations · chapitre Genesis");
        foreach (var definition in MissionCatalog.All)
        {
            var unlocked = definition.Requires.All(_app.Profile.Completed);
            var done = _app.Profile.Completed(definition.Id);
            var row = new HBoxContainer();
            body.AddChild(row);
            row.AddChild(Text(done ? "✓" : unlocked ? "›" : "·", Body, done ? Ok : unlocked ? Accent : Faint, Bold, false));
            row.AddChild(Text(definition.Code, Body, unlocked ? Ink : Faint, Bold, false));
            var title = Text($"{definition.Title} · {Chrome.SideName(definition.Side).ToLowerInvariant()}", Body, unlocked ? Ink : Faint);
            row.AddChild(title);
            if (_app.Profile.Missions.TryGetValue(definition.Id, out var record) && record.BestScore > 0)
                row.AddChild(Text($"meilleur : {record.BestGrade} · {record.BestScore}", Small, Muted, wrap: false));
            if (unlocked && _app.Profile.Active is null)
            {
                var def = definition;
                row.AddChild(Button(done ? "Rejouer" : "Lancer", ButtonKind.Quiet, () => _app.StartMission(def, _app.Profile.Guidance)));
            }
            else if (!unlocked)
                row.AddChild(Text("verrouillée", Small, Faint, wrap: false));
        }
        return panel;
    }

    private Control PathCard()
    {
        var (panel, body) = Section("03", "Parcours");
        body.AddChild(Text("Une compétence est maîtrisée quand tu la réussis en Expert, sans indice, sur deux graines différentes.", Small, Muted));
        var skills = MissionCatalog.All.SelectMany(d => d.Build(1).Skills).GroupBy(s => s.Id).Select(g => g.First()).ToArray();
        foreach (var side in new[] { MissionSide.Defense, MissionSide.Attaque })
        {
            var group = skills.Where(s => s.Side == side).ToArray();
            if (group.Length == 0) continue;
            body.AddChild(Text(Chrome.SideName(side), Small, side == MissionSide.Defense ? Ok : Danger, Bold, false));
            foreach (var skill in group)
            {
                var level = _app.Profile.Skill(skill.Id);
                var row = new HBoxContainer();
                body.AddChild(row);
                row.AddChild(Text(Chrome.Pips(level), Body, level == SkillLevel.Inconnue ? Faint : Accent, Bold, false));
                var label = Text(skill.Name, Body, level == SkillLevel.Inconnue ? Muted : Ink);
                label.TooltipText = $"{skill.Tactic} · {Chrome.LevelName(level)}";
                label.MouseFilter = MouseFilterEnum.Pass;
                row.AddChild(label);
            }
        }
        return panel;
    }

    private Control LabCard()
    {
        var (panel, body) = Section("04", "Labo libre");
        var unlocked = _app.Profile.Completed("OP-01");
        body.AddChild(Text(unlocked
            ? "Chaque mission terminée y laisse son environnement : expérimente sans score, sans chrono, avec la graine de ton choix."
            : "Se débloque après OP-01. Chaque mission terminée y laisse son environnement.", Body, unlocked ? Ink : Faint));
        var owned = LabEquipment.All.Count(i => LabEquipment.Unlocked(i, _app.Profile));
        body.AddChild(Text($"Équipement du poste · {owned}/{LabEquipment.All.Count}", Small, Muted, Bold, false));
        var grid = new HFlowContainer();
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        body.AddChild(grid);
        foreach (var item in LabEquipment.All)
        {
            var on = LabEquipment.Unlocked(item, _app.Profile);
            var chip = new PanelContainer { TooltipText = on ? item.Description : $"Se débloque avec {item.Requires}" };
            chip.AddThemeStyleboxOverride("panel", Box(on ? Abyss : Background, on ? AccentDim : Line, padding: 6));
            chip.AddChild(Text(item.Name, Small, on ? Accent : Faint, Bold, false));
            grid.AddChild(chip);
        }
        if (unlocked) body.AddChild(Button("Ouvrir le labo", ButtonKind.Secondary, _app.OpenLab));
        return panel;
    }

    private Control Inbox()
    {
        var (panel, body) = Section("05", "Messages");
        foreach (var (from, text) in HubExtensions.Messages(_app.Profile).Take(5))
        {
            var row = new HBoxContainer();
            body.AddChild(row);
            var name = Text(from, Body, from == "ECHO" ? Accent : from == "MIRA" ? Warning : from == "NULL" ? StationTheme.Null : Ok, Bold, false);
            name.CustomMinimumSize = new Vector2(70, 0);
            row.AddChild(name);
            row.AddChild(Text(text, Body, Ink));
        }
        return panel;
    }

    private void Confirm(string question, Action yes)
    {
        var (panel, body) = Section("!", "Confirmation", Warning, PanelRaised);
        panel.CustomMinimumSize = new Vector2(520, 0);
        body.AddChild(Text(question, Body, Ink));
        var row = new HBoxContainer();
        body.AddChild(row);
        row.AddChild(Button("Annuler", ButtonKind.Secondary, _app.CloseOverlay));
        row.AddChild(Button("Confirmer", ButtonKind.Danger, () => { _app.CloseOverlay(); yes(); }));
        _app.OpenOverlay(panel);
    }
}

/// <summary>Hub content that grows with the operator's progress.</summary>
public static partial class HubExtensions
{
    public static IEnumerable<(string From, string Text)> Messages(OperatorProfile profile)
    {
        foreach (var news in Dilemmas.News(profile).Take(2)) yield return news;
        if (profile.Completed("OP-01"))
            yield return ("MIRA", "Kivu Systems a appliqué tes recommandations. Ils redemandent GHOST pour la suite : beau premier dossier.");
        if (profile.Completed("OP-08"))
            yield return ("ECHO", "Opérateur. Kivu Systems a signé pour un an. Et quelque part, une signature t'a vu passer l'examen.");
        if (profile.Completed("OP-07"))
            yield return ("MIRA", "Mwangaza Média a pu prévenir ses sources à temps. Personne n'a été exposé. Merci.");
        if (profile.Completed("OP-06"))
            yield return ("SAM", "Tanganyika Port sépare enfin ses comptes d'administration. Les sauvegardes sont intactes.");
        if (profile.Completed("OP-05"))
            yield return ("SAM", "Kasai Énergie a revu toutes ses règles sudo. Il y en avait trois autres du même genre.");
        if (profile.Completed("OP-04"))
            yield return ("MIRA", "Ndovu Logistique active le MFA sur son VPN cette semaine. Ton rapport a convaincu la direction.");
        if (profile.Completed("OP-03"))
            yield return ("SAM", "Baobab Market a sorti ses sauvegardes du site et prévenu ses clients. Propre.");
        if (profile.Completed("OP-02"))
            yield return ("MIRA", "Lumen Santé a remercié la personne qui a signalé l'e-mail devant toute l'équipe. Les signalements ont doublé.");
        if (profile.Board.Count > 1)
            yield return ("ECHO", "La même signature, dans plusieurs incidents sans lien. Garde ton tableau à jour.");
        if (profile.Board.Count > 0)
            yield return ("NULL", "0x4E554C4C");
        if (profile.Completed("OP-01"))
            yield return ("ECHO", "Le Miroir est ouvert : revois la nuit de kivu-gw pas à pas, avec chaque trace qu'elle a laissée.");
        yield return ("ECHO", "Bienvenue, opérateur. Ta première alerte t'attend dans « Continuer ». Observe tout. Ne suppose rien.");
        yield return ("SAM", "Astuce : Tab complète les commandes et les chemins, flèche haut rappelle la commande précédente.");
    }

    public static IEnumerable<Control> Cards(StationApp app)
    {
        var done = MissionCatalog.All.Where(d => app.Profile.Completed(d.Id)).ToArray();
        if (done.Length > 0)
        {
            var (panel, body) = Section("06", "Miroir", StationTheme.Null);
            body.AddChild(Text("Reconstitutions fictives des incidents que tu as traités : chaque étape, ses traces, comment la repérer.", Body, Ink));
            foreach (var d in done)
            {
                var definition = d;
                var seed = app.Profile.Missions[d.Id].LastSeed;
                body.AddChild(Button($"{d.Code} · {d.Title}", ButtonKind.Secondary, () =>
                    app.Show(new ReplayScreen(app, definition.Build(seed == 0 ? 1 : seed), app.ShowHub))));
            }
            yield return panel;
        }
        if (app.Profile.Choices.Count > 0)
        {
            var (trust, tb) = Section("09", "Réputation", Warning);
            tb.AddChild(Text("Ce que tes décisions ont construit. Aucune n'est notée : elles ont des conséquences.", Small, Muted));
            foreach (var (faction, value) in Dilemmas.Reputation(app.Profile))
            {
                var row = new HBoxContainer();
                tb.AddChild(row);
                var name = Text(Dilemmas.Name(faction), Small, Ink, wrap: false);
                name.CustomMinimumSize = new Vector2(170, 0);
                row.AddChild(name);
                var bar = new ProgressBar { MinValue = -100, MaxValue = 100, Value = value, ShowPercentage = false,
                    CustomMinimumSize = new Vector2(0, 10), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
                row.AddChild(bar);
                row.AddChild(Text((value > 0 ? "+" : "") + value, Small, value < 0 ? Danger : value > 0 ? Ok : Muted, wrap: false));
            }
            yield return trust;
        }
        if (app.Profile.Completed("OP-01"))
        {
            var (rules, rb) = Section("07", "Règles de détection", Warning);
            rb.AddChild(Text(app.Profile.Rules.Count == 0
                ? "Transforme ce que tu as repéré en règle : elle tournera seule au début de chaque mission."
                : $"{app.Profile.Rules.Count} règle(s) active(s). Elles tournent au début de chaque mission.", Body, Ink));
            rb.AddChild(Button("Ouvrir l'éditeur de règles", ButtonKind.Secondary, () => app.Show(new RulesScreen(app, app.ShowHub))));
            yield return rules;

            var found = NullBoard.Found(app.Profile).Count;
            var (board, bb) = Section("08", "Tableau d'enquête", StationTheme.Null);
            bb.AddChild(Text(found == 0
                ? "Vide pour l'instant. Pendant une mission, épingle ce qui n'a rien à faire là."
                : $"{found}/{NullBoard.Clues.Count} indice(s) épinglé(s). Une même signature revient.", Body, Ink));
            bb.AddChild(Button("Ouvrir le tableau", ButtonKind.Secondary, () => app.Show(new BoardScreen(app, app.ShowHub))));
            yield return board;
        }
        if (app.Profile.Completed("OP-02"))
        {
            var (watch, wb) = Section("10", "Garde de nuit", Danger);
            wb.AddChild(Text("Des alertes à la chaîne : escalader ou clore. Trois erreurs et la garde s'arrête.", Body, Ink));
            wb.AddChild(Text(app.Profile.NightWatchBest == 0 ? "Aucune garde terminée." : $"Record : {app.Profile.NightWatchBest} pts", Small, Muted));
            wb.AddChild(Button("Prendre la garde", ButtonKind.Secondary, () => app.Show(new NightWatchScreen(app))));
            yield return watch;
        }
        if (app.Profile.Completed("OP-05"))
        {
            var (hunt, hb) = Section("11", "Chasse", Ok);
            hb.AddChild(Text("Aucune alerte n'a sonné. Trois hypothèses, des journaux bruts : prouve ce qui se cache.", Body, Ink));
            hb.AddChild(Text(app.Profile.HuntBest == 0 ? "Aucune chasse terminée." : $"Meilleur score : {app.Profile.HuntBest}", Small, Muted));
            hb.AddChild(Button("Partir en chasse", ButtonKind.Secondary, () => app.Show(new HuntScreen(app))));
            yield return hunt;
        }
        if (app.Profile.Completed("OP-01"))
        {
            var (card, cb) = Section("12", "Carte d'opérateur", Accent);
            var next = Certifications.All.FirstOrDefault(c => !Certifications.Has(app.Profile, c.Id));
            cb.AddChild(Text($"{app.Profile.Certificates.Count}/{Certifications.All.Count} certification(s) interne(s).", Body, Ink));
            cb.AddChild(Text(next is null ? "Toutes obtenues : tu es opérateur confirmé."
                : $"Prochaine : {next.Code} {next.Name} ({next.MetCount(app.Profile)}/{next.Requirements.Count})", Small, Muted));
            cb.AddChild(Button("Voir ma carte", ButtonKind.Secondary, () => app.Show(new CardScreen(app, app.ShowHub))));
            yield return card;
        }
    }

    public static IEnumerable<Control> LabTools(StationApp app, MissionRun run)
    {
        if (!app.Profile.Completed("OP-01")) yield break;
        var (panel, body) = Section("OUTILS", "Atelier");
        body.AddChild(Text("Écris une règle, teste-la sur cette nuit, puis reviens vérifier ce qu'elle attrape.", Small, Muted));
        body.AddChild(Button("Règles de détection", ButtonKind.Secondary, () => app.Show(new RulesScreen(app, app.OpenLab))));
        body.AddChild(Button("Tableau d'enquête", ButtonKind.Quiet, () => app.Show(new BoardScreen(app, app.OpenLab))));
        yield return panel;
    }

    /// <summary>Hook for progress that depends on how a mission ended (board, reputation...).</summary>
    public static void OnMissionRecorded(OperatorProfile profile, MissionRun run)
    {
    }
}
