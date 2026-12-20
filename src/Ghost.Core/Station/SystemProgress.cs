namespace Ghost.Core.Station;

/// <summary>A GHOST/OS update, installed when the operator has closed enough cases. Narrative reward, no power.</summary>
public sealed record SystemUpdate(string Version, int MissionsDone, string Title, IReadOnlyList<string> Notes, string? Ambience);

/// <summary>A desktop ambience (wallpaper tint); some arrive with system updates.</summary>
public sealed record Ambience(string Name, string Tint, string Description);

/// <summary>An achievement, shown as a desktop notification and listed on the intranet.</summary>
public sealed record Achievement(string Id, string Title, string Description, bool Secret, Func<OperatorProfile, bool> Earned);

/// <summary>The operator's machine evolves: system updates, ambiences and achievements.</summary>
public static class SystemProgress
{
    public const string BaseVersion = "4.2";

    public static IReadOnlyList<SystemUpdate> Updates { get; } = new SystemUpdate[]
    {
        new("4.2", 0, "Veille", new[] { "Première installation du poste d'analyste." }, null),
        new("4.3", 1, "Atelier", new[] { "Labo libre : rejoue les environnements des dossiers clos.", "Règles de détection et tableau d'enquête.", "Nouvelle ambiance : Aube." }, "Aube"),
        new("4.4", 3, "Sentinelle", new[] { "Garde de nuit : flux d'alertes en continu.", "Intranet : nouvelles fiches ATT&CK.", "Nouvelle ambiance : Néon." }, "Néon"),
        new("4.5", 5, "Traque", new[] { "Chasse aux menaces dans des journaux bruts.", "Gestionnaire de tâches : détection des processus zombies." }, null),
        new("5.0", 8, "Vigie", new[] { "Tous les dossiers sont clos. Le poste passe en version majeure.", "Nouvelle ambiance : Polaire." }, "Polaire"),
    };

    public static IReadOnlyList<Ambience> Ambiences { get; } = new Ambience[]
    {
        new("Nuit", "ffffff", "La ville, la nuit. L'ambiance d'origine."),
        new("Aube", "ffd6b0", "Les premières lueurs après une longue garde."),
        new("Néon", "c9b4ff", "La salle de veille, écrans allumés."),
        new("Polaire", "b4e4ff", "Froid, net, silencieux."),
    };

    public static int Done(OperatorProfile profile) => MissionCatalog.All.Count(d => profile.Completed(d.Id));

    /// <summary>The newest update the operator is entitled to.</summary>
    public static SystemUpdate Latest(OperatorProfile profile) => Updates.Last(u => Done(profile) >= u.MissionsDone);

    /// <summary>Installs every update the operator is entitled to and returns the new ones, oldest first.</summary>
    public static IReadOnlyList<SystemUpdate> Install(OperatorProfile profile)
    {
        var current = Version.TryParse(profile.OsVersion, out var v) ? v : new Version(4, 2);
        var fresh = Updates.Where(u => Done(profile) >= u.MissionsDone && new Version(u.Version) > current).ToArray();
        if (fresh.Length > 0) profile.OsVersion = fresh[^1].Version;
        return fresh;
    }

    public static IReadOnlyList<Ambience> Available(OperatorProfile profile) =>
        Ambiences.Where(a => a.Name == "Nuit" || Updates.Any(u => u.Ambience == a.Name && Done(profile) >= u.MissionsDone)).ToArray();

    public static Ambience CurrentAmbience(OperatorProfile profile) =>
        Available(profile).FirstOrDefault(a => a.Name == profile.Settings.Wallpaper) ?? Ambiences[0];

    public static IReadOnlyList<Achievement> Achievements { get; } = new Achievement[]
    {
        new("premiere-garde", "Première garde", "Clore OP-01.", false, p => p.Completed("OP-01")),
        new("carnet", "Carnet de bord", "Écrire au moins quelques lignes dans le bloc-notes.", false, p => p.Notes.Trim().Length >= 40),
        new("sentinelle", "Sentinelle", "Écrire ta première règle de détection.", false, p => p.Rules.Count > 0),
        new("nuit-blanche", "Nuit blanche", "Terminer une Garde de nuit.", false, p => p.NightWatchBest > 0),
        new("chasseur", "Chasseur", "Terminer une Chasse.", false, p => p.HuntBest > 0),
        new("certifie", "Certifié", "Obtenir une certification.", false, p => p.Certificates.Count > 0),
        new("vigie", "Vigie", "Clore tous les dossiers.", false, p => MissionCatalog.All.All(d => p.Completed(d.Id))),
        new("derniere-garde", "Dernière garde", "Défendre ton propre poste contre NULL.", false, p => p.FinaleStage == 2),
        new("studieux", "Studieux", "Réussir sans faute le quiz de cinq cours.", false, p => p.LessonsMastered.Count >= 5),
        new("bibliotheque", "Bibliothèque vivante", "Réussir sans faute le quiz de tous les cours.", false, p => Courses.All.All(l => p.LessonsMastered.Contains(l.Id))),
        new("releve", "Archéologue", "Lire la note de relève laissée sur ton poste.", true, p => p.Discoveries.Contains("releve")),
        new("signature", "4E 55 4C 4C", "Trouver la signature dans le journal de ton propre poste.", true, p => p.Discoveries.Contains("signature")),
        new("fantome", "Il y a un fantôme", "Débusquer le processus qui ne devrait pas exister.", true, p => p.Discoveries.Contains("zombie")),
    };

    /// <summary>Records every achievement newly earned and returns them.</summary>
    public static IReadOnlyList<Achievement> Award(OperatorProfile profile, DateTime date)
    {
        var fresh = Achievements.Where(a => !profile.Achievements.ContainsKey(a.Id) && a.Earned(profile)).ToArray();
        foreach (var a in fresh) profile.Achievements[a.Id] = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        return fresh;
    }

    /// <summary>What a command on the operator's machine revealed (for secret achievements).</summary>
    public static string? Discovery(string input, string output)
    {
        if (output.Contains("[nul1d] <defunct>", StringComparison.Ordinal) || output.Contains("zombie). Son parent", StringComparison.Ordinal)) return "zombie";
        if (output.Contains("signature 4E 55 4C 4C", StringComparison.Ordinal)) return "signature";
        if (output.Contains("note de l'analyste de nuit précédent", StringComparison.Ordinal)) return "releve";
        return null;
    }
}
