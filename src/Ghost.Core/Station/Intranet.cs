namespace Ghost.Core.Station;

/// <summary>A link on an intranet page.</summary>
public sealed record IntranetLink(string Label, string Address);

/// <summary>One page of the GHOST intranet, as the station's browser shows it.</summary>
public sealed record IntranetPage(string Address, string Title, IReadOnlyList<string> Paragraphs, IReadOnlyList<IntranetLink> Links);

/// <summary>
/// The GHOST intranet: news, the team, field procedures, an ATT&amp;CK reference that grows with each finished
/// mission, and the threat file on NULL. Closed world: every address is built here, nothing is fetched.
/// </summary>
public static class Intranet
{
    public const string Home = "intranet://ghost/accueil";
    private const string Root = "intranet://ghost/";

    private static readonly IntranetLink[] Menu =
    {
        new("Accueil", Home), new("ATT&CK", Root + "attack"), new("Procédures", Root + "procedures"),
        new("Équipe", Root + "equipe"), new("Menaces", Root + "menaces"), new("Succès", Root + "succes")
    };

    public static IReadOnlyList<IntranetLink> Navigation => Menu;

    public static IntranetPage Open(string? address, OperatorProfile profile)
    {
        var path = (address ?? "").Trim();
        if (path.StartsWith(Root, StringComparison.Ordinal)) path = path[Root.Length..];
        path = path.Trim('/');
        return path switch
        {
            "" or "accueil" => Welcome(profile),
            "attack" => Attack(profile),
            "procedures" => Procedures(),
            "equipe" => Team(),
            "menaces" => Threats(profile),
            "succes" => Achievements(profile),
            _ when path.StartsWith("attack/", StringComparison.Ordinal) => Technique(path["attack/".Length..], profile),
            _ => NotFound(address ?? "")
        };
    }

    private static IntranetPage Page(string path, string title, IEnumerable<string> paragraphs, IEnumerable<IntranetLink>? links = null) =>
        new(Root + path, title, paragraphs.ToArray(), (links ?? Array.Empty<IntranetLink>()).ToArray());

    private static IntranetPage Welcome(OperatorProfile profile)
    {
        var done = MissionCatalog.All.Count(d => profile.Completed(d.Id));
        var name = string.IsNullOrEmpty(profile.Callsign) ? "opérateur" : profile.Callsign;
        return Page("accueil", "GHOST · Intranet", new[]
        {
            $"Bonjour {name}. {done} dossier(s) clos sur {MissionCatalog.All.Count}.",
            "Actualité · La cellule de veille signale une hausse des tentatives de connexion par mot de passe sur les passerelles exposées. Vérifiez vos règles de détection.",
            "Actualité · Rappel : un poste d'analyste ne se connecte jamais à un système client hors mandat écrit.",
            "Actualité · Les fiches ATT&CK de l'intranet s'enrichissent à chaque dossier que vous clôturez."
        }, Menu.Skip(1));
    }

    /// <summary>Techniques met in finished missions (the correct answers of each report).</summary>
    public static IReadOnlyList<(string Id, string Name, string Mission)> Techniques(OperatorProfile profile) =>
        MissionCatalog.All.Where(d => profile.Completed(d.Id))
            .SelectMany(d => d.Build(1).Techniques.Where(t => t.Correct).Select(t => (t.Id, Name(t.Text, t.Id), d.Code)))
            .DistinctBy(t => t.Id).ToArray();

    private static string Name(string text, string id) => text.StartsWith(id, StringComparison.Ordinal) ? text[id.Length..].Trim(' ', ':', '·') : text;

    private static IntranetPage Attack(OperatorProfile profile)
    {
        var known = Techniques(profile);
        var locked = MissionCatalog.All.Count(d => !profile.Completed(d.Id));
        var paragraphs = new List<string>
        {
            "MITRE ATT&CK décrit ce que font les attaquants, étape par étape (tactiques) et geste par geste (techniques). Un défenseur s'en sert pour nommer ce qu'il voit et chercher ce qu'il ne voit pas encore.",
            known.Count == 0 ? "Aucune fiche pour l'instant : clôture ton premier dossier pour ouvrir la première." : $"{known.Count} fiche(s) ouvertes."
        };
        if (locked > 0) paragraphs.Add($"{locked} dossier(s) restent fermés : leurs techniques apparaîtront ici.");
        return Page("attack", "Référentiel ATT&CK", paragraphs, known.Select(t => new IntranetLink($"{t.Id} · {t.Name}", Root + "attack/" + t.Id)));
    }

    private static IntranetPage Technique(string id, OperatorProfile profile)
    {
        var found = Techniques(profile).FirstOrDefault(t => t.Id == id);
        if (found.Id is null) return NotFound(Root + "attack/" + id);
        var definition = MissionCatalog.All.First(d => d.Code == found.Mission);
        var blueprint = definition.Build(1);
        var choice = blueprint.Techniques.First(t => t.Id == id);
        var paragraphs = new List<string>
        {
            $"{found.Id} · {found.Name}",
            choice.Explanation,
            $"Rencontrée dans {found.Mission} · {blueprint.Title} ({blueprint.Client}).",
            "Côté défense : ce qui la trahit dans les journaux, et ce qui la contient, se trouve dans ton rapport de mission et dans le Miroir."
        };
        paragraphs.AddRange(blueprint.Resources.Select(r => "Référence · " + r));
        return Page("attack/" + id, found.Id, paragraphs, new[] { new IntranetLink("‹ Toutes les fiches", Root + "attack") });
    }

    private static IntranetPage Procedures() => Page("procedures", "Procédures de la cellule", new[]
    {
        "1. Trier · lire l'alerte, la confirmer dans une deuxième source, délimiter machine, compte, adresse.",
        "2. Prouver · chaque affirmation renvoie à une ligne de journal ou à un fichier. Sinon : « non confirmé ».",
        "3. Contenir · la plus petite action qui arrête l'incident, dans le périmètre du mandat. Jamais plus.",
        "4. Rendre compte · résumé, chronologie, périmètre, actions, recommandations.",
        "5. Apprendre · rejouer l'incident dans le Miroir, puis écrire la règle qui l'aurait vu plus tôt.",
        "Les fiches réflexes sont aussi dans ~/Documents/fiches sur ton poste."
    });

    private static IntranetPage Team() => Page("equipe", "Équipe de veille", new[]
    {
        "Echo · coordination. Te confie les dossiers et lit tes rapports. Répond la nuit.",
        "Mira · infrastructure. Connaît chaque passerelle et chaque pare-feu des clients.",
        "Sam · accès et identités. Gère les comptes temporaires et les mandats.",
        "Toi · analyste de nuit. Observe tout, ne suppose rien."
    });

    private static IntranetPage Threats(OperatorProfile profile)
    {
        var clues = NullBoard.Found(profile);
        var paragraphs = new List<string>
        {
            "Fiche de menace · NULL",
            clues.Count == 0
                ? "Aucune trace confirmée. Statut : rumeur. Si tu vois 4E 55 4C 4C quelque part, épingle-le au tableau d'enquête."
                : $"{clues.Count} trace(s) épinglée(s) au tableau d'enquête. Signature : 0x4E554C4C (« NULL » en ASCII).",
            "Mode opératoire connu : patient, discret, laisse une signature volontaire. Objectif : inconnu.",
            "Consigne : ne pas chercher le contact. Documenter, corréler, transmettre à Echo."
        };
        return Page("menaces", "Menaces suivies", paragraphs);
    }

    private static IntranetPage Achievements(OperatorProfile profile)
    {
        var all = SystemProgress.Achievements;
        var paragraphs = new List<string> { $"{profile.Achievements.Count} succès sur {all.Count} · GHOST/OS {profile.OsVersion}" };
        foreach (var a in all)
            paragraphs.Add(profile.Achievements.TryGetValue(a.Id, out var date)
                ? $"✓ {a.Title} · {a.Description} ({date})"
                : a.Secret ? "· ??? · Succès secret. Ton poste cache encore des choses." : $"· {a.Title} · {a.Description}");
        return Page("succes", "Succès", paragraphs);
    }

    private static IntranetPage NotFound(string address) =>
        Page("introuvable", "Page introuvable", new[] { $"{address} n'existe pas sur l'intranet.", "Ce navigateur n'ouvre que l'intranet GHOST : le poste n'a aucun accès à Internet." }, new[] { new IntranetLink("Accueil", Home) });
}
