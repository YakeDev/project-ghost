using Ghost.Core.Operations;

namespace Ghost.Core.Station;

/// <summary>Runs the operator's detection rules over every log of a mission.</summary>
public static class RuleEngine
{
    public sealed record RuleReport(DetectionRule Rule, string File, IReadOnlyList<DetectionRule.Hit> Hits);

    public static IReadOnlyList<RuleReport> Run(IEnumerable<DetectionRule> rules, OperationScenario scenario) =>
        rules.SelectMany(rule => scenario.Files
                .Where(f => f.Path.StartsWith("/var/log/", StringComparison.Ordinal))
                .Select(f => new RuleReport(rule, f.Path, rule.Evaluate(f.Content))))
            .Where(r => r.Hits.Count > 0)
            .ToArray();

    /// <summary>
    /// Grades a rule on a mission it was written for: does it catch the attacker, and how many legitimate
    /// sources does it flag too (false positives)?
    /// </summary>
    public static (bool Catches, int FalsePositives) Grade(DetectionRule rule, OperationScenario scenario)
    {
        var attackers = new[] { "attacker", "relay" }.Where(scenario.Facts.ContainsKey).Select(k => scenario.Facts[k]).ToHashSet(StringComparer.Ordinal);
        var hits = Run(new[] { rule }, scenario).SelectMany(r => r.Hits).ToArray();
        return (hits.Any(h => attackers.Contains(h.Source)), hits.Count(h => !attackers.Contains(h.Source)));
    }

    public static readonly SkillDefinition RuleSkill = new("def.rules", "Écrire une règle de détection", "Détection", MissionSide.Defense);

    /// <summary>Saves a rule (replacing one with the same title) and records the detection skill.</summary>
    public static (bool Saved, string Message) Save(OperatorProfile profile, DetectionRule rule, OperationScenario reference)
    {
        if (!DetectionRule.IsValid(rule)) return (false, "Règle invalide.");
        profile.Rules.RemoveAll(r => r.Title == rule.Title);
        if (profile.Rules.Count >= 32) return (false, "32 règles au maximum : supprimes-en une d'abord.");
        profile.Rules.Add(rule);
        var (catches, falsePositives) = Grade(rule, reference);
        var earned = catches && falsePositives == 0 ? SkillLevel.Pratiquee : catches ? SkillLevel.Decouverte : SkillLevel.Inconnue;
        var skill = profile.Skills.TryGetValue(RuleSkill.Id, out var s) ? s : profile.Skills[RuleSkill.Id] = new SkillRecord();
        if (earned > skill.Level) skill.Level = earned;
        return (true, !catches ? "Règle enregistrée. Elle n'attrape pas l'attaquant d'OP-01 : revois les mots-clés ou le seuil."
            : falsePositives > 0 ? $"Règle enregistrée. Elle attrape l'attaquant, mais aussi {falsePositives} source(s) légitime(s) : resserre-la (exclusions, seuil)."
            : "Règle enregistrée. Elle attrape l'attaquant sans aucun faux positif : du travail de SOC.");
    }
}

/// <summary>The investigation board: NULL's signature, found once per mission, and what it adds up to.</summary>
public static class NullBoard
{
    public sealed record Clue(string MissionId, string Where, string Observation);

    /// <summary>What each pinned signature tells the operator. Observations only: nothing reveals who or what NULL is.</summary>
    public static readonly IReadOnlyList<Clue> Clues = new[]
    {
        new Clue("OP-01", "kivu-gw · auth.log.1, la nuit d'avant",
            "Une connexion qui ne parle même pas SSH, à 03:33:33 pile, depuis le port 3333. Elle n'essaie rien. Elle signe : 0x4E554C4C."),
        new Clue("OP-02", "En-têtes d'un e-mail",
            "Le même motif caché dans un identifiant de message. Pas dans l'e-mail piégé : dans un message légitime reçu une heure plus tôt."),
        new Clue("OP-03", "Journal du serveur web",
            "Une requête unique, polie, qui ne demande qu'une page inexistante. Son agent utilisateur porte la signature."),
        new Clue("OP-04", "Journal VPN",
            "Une session ouverte et refermée en une seconde, la veille de l'incident, depuis un compte qui n'existe pas."),
        new Clue("OP-05", "Historique système",
            "Un fichier vide créé à 03:33:33 dans /tmp. Son nom est la signature. Personne ne l'a ouvert."),
        new Clue("OP-06", "Journal du domaine Windows",
            "Une demande de ticket pour un service qui n'existe pas. Le nom du service : la signature."),
        new Clue("OP-07", "Journal du proxy",
            "33 octets envoyés vers un nom de domaine fait de la signature. Avant la fuite. Comme un avertissement."),
        new Clue("OP-08", "Partout",
            "Dans l'incident complet, la signature apparaît là où chaque analyste regarde en premier. Comme si elle voulait être trouvée.")
    };

    public static IReadOnlyList<Clue> Found(OperatorProfile profile) => Clues.Where(c => profile.Board.Contains(c.MissionId)).ToArray();

    /// <summary>What the board says once enough clues are pinned.</summary>
    public static IEnumerable<string> Deductions(OperatorProfile profile)
    {
        var count = Found(profile).Count;
        if (count >= 1) yield return "0x4E554C4C, lu en hexadécimal comme du texte ASCII, donne quatre lettres : N, U, L, L.";
        if (count >= 2) yield return "Ce n'est pas un hasard : la même signature dans deux incidents sans lien entre eux.";
        if (count >= 4) yield return "Elle arrive toujours avant l'incident, jamais pendant. Quelqu'un, ou quelque chose, savait.";
        if (count >= 6) yield return "Elle ne vole rien, ne casse rien. Elle observe, et elle veut qu'on le sache.";
        if (count >= 8) yield return "Dossier transmis à Echo. Sa seule réponse : « Continue d'observer. Ne suppose rien. »";
    }
}

/// <summary>The workstation equips itself as the operator progresses; each item opens a kind of mission or tool.</summary>
public static class LabEquipment
{
    public sealed record Item(string Id, string Name, string Description, string? Requires);

    public static readonly IReadOnlyList<Item> All = new[]
    {
        new Item("siem", "SIEM et terminal", "La file d'alertes et le terminal d'analyse.", null),
        new Item("rules", "Moteur de règles", "Écris tes propres règles de détection ; elles tournent sur chaque mission.", "OP-01"),
        new Item("board", "Tableau d'enquête", "Épingle les détails anormaux et relie-les entre les missions.", "OP-01"),
        new Item("mail", "Analyse d'e-mails", "En-têtes, liens, pièces jointes et empreintes.", "OP-02"),
        new Item("web", "Journaux web", "Requêtes HTTP, codes de réponse, agents utilisateurs.", "OP-03"),
        new Item("vpn", "Accès distants", "Journaux VPN et authentification multifacteur.", "OP-04"),
        new Item("edr", "EDR Linux", "Historique des commandes, sudo, fichiers créés.", "OP-05"),
        new Item("ad", "Journal Windows", "Événements 4624, 4625, 4769 du contrôleur de domaine.", "OP-06"),
        new Item("proxy", "Proxy et fuite de données", "Volumes sortants, destinations, catégories.", "OP-07")
    };

    public static bool Unlocked(Item item, OperatorProfile profile) => item.Requires is null || profile.Completed(item.Requires);
}
