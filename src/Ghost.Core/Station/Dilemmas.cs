namespace Ghost.Core.Station;

/// <summary>Who trusts the operator: the clients, the GHOST team, and the people an incident touches.</summary>
public enum Faction { Clients, Equipe, Public }

/// <summary>A later echo of a decision: a line that appears in another mission's messages.</summary>
public sealed record DilemmaEcho(string MissionId, string From, string Text);

public sealed record DilemmaOption(
    string Id,
    string Label,
    string Consequence,
    IReadOnlyDictionary<Faction, int> Effects,
    string Later,
    DilemmaEcho? Echo = null);

/// <summary>
/// A moral choice at the report stage. It never changes the score: a choice is judged by its consequences, shown in the
/// debrief, in the hub and sometimes in a later mission. Every option is defensive; none asks for an offensive act.
/// </summary>
public sealed record Dilemma(string Id, string MissionId, string From, string Situation, IReadOnlyList<DilemmaOption> Options);

public static class Dilemmas
{
    private static IReadOnlyDictionary<Faction, int> E(int clients, int equipe, int @public) =>
        new Dictionary<Faction, int> { [Faction.Clients] = clients, [Faction.Equipe] = equipe, [Faction.Public] = @public };

    public static readonly IReadOnlyList<Dilemma> All = new[]
    {
        new Dilemma("d.op01.silence", "OP-01", "KIVU SYSTEMS",
            "Le directeur de Kivu Systems t'appelle : « Personne n'a besoin de savoir. Écrivez que c'était un test. » Ses clients utilisent cette passerelle.",
            new[]
            {
                new DilemmaOption("truth", "Écrire les faits, et recommander d'informer les clients concernés.",
                    "Le rapport dit ce qui s'est passé. Kivu grince, puis informe ses clients.", E(-5, 10, 15),
                    "Kivu Systems a informé ses clients. Deux d'entre eux ont renforcé leurs propres accès."),
                new DilemmaOption("legal", "Écrire les faits, et laisser le juriste de Kivu décider de la communication.",
                    "Le rapport reste exact ; la décision d'informer revient à qui de droit.", E(5, 10, 5),
                    "Le juriste de Kivu a choisi d'informer les clients sous 72 heures."),
                new DilemmaOption("test", "Écrire que c'était un exercice.",
                    "Le rapport ment. MIRA le lit et te demande de le refaire.", E(10, -20, -15),
                    "MIRA : « Un rapport GHOST ne ment jamais. Jamais. »",
                    new DilemmaEcho("OP-08", "MIRA", "Kivu rappelle. Cette fois, le rapport dira tout, quoi qu'ils demandent."))
            }),
        new Dilemma("d.op02.names", "OP-02", "DIRECTION DE LUMEN SANTÉ",
            "La direction veut la liste nominative des personnes qui ont cliqué, « pour prendre des mesures ».",
            new[]
            {
                new DilemmaOption("aggregate", "Donner les chiffres, pas les noms, et proposer une formation pour tous.",
                    "La direction a ses chiffres ; personne n'est pointé du doigt. Les signalements continuent.", E(0, 10, 15),
                    "Lumen Santé : les signalements d'e-mails suspects ont doublé ce mois-ci."),
                new DilemmaOption("victimonly", $"Ne nommer que le compte compromis, pour la réinitialisation, et rien de plus.",
                    "Seul ce qui est nécessaire à la sécurité est transmis.", E(5, 10, 10),
                    "Lumen Santé a réinitialisé le compte et lancé une formation courte."),
                new DilemmaOption("names", "Transmettre la liste complète.",
                    "Trois personnes sont convoquées. La semaine suivante, plus personne ne signale rien.", E(10, -10, -20),
                    "Lumen Santé : aucun signalement depuis trois semaines. Ce n'est pas bon signe.",
                    new DilemmaEcho("OP-06", "MIRA", "Souviens-toi de Lumen : quand on cherche un coupable, les gens se taisent. Ici, il faut qu'ils parlent."))
            }),
        new Dilemma("d.op03.notify", "OP-03", "BAOBAB MARKET",
            "C'est la période des fêtes. Baobab Market propose d'attendre janvier pour prévenir ses clients de la fuite.",
            new[]
            {
                new DilemmaOption("now", "Recommander de prévenir clients et autorité sans attendre.",
                    "Baobab perd quelques ventes ; ses clients changent leurs mots de passe à temps.", E(-5, 10, 20),
                    "Baobab Market a prévenu ses clients. Aucune fraude signalée depuis."),
                new DilemmaOption("legal", "Rappeler le délai légal de notification et laisser Baobab décider dans ce cadre.",
                    "Baobab notifie l'autorité dans les délais et ses clients la semaine suivante.", E(5, 5, 5),
                    "Baobab Market a notifié l'autorité dans les délais légaux."),
                new DilemmaOption("wait", "Accepter d'attendre janvier.",
                    "Des clients se font voler leurs comptes ailleurs avec le même mot de passe.", E(10, -10, -20),
                    "Plusieurs clients de Baobab signalent des comptes piratés sur d'autres sites.")
            }),
        new Dilemma("d.op04.hackback", "OP-04", "DIRECTION DE NDOVU",
            "Le directeur de Ndovu est furieux : « Vous avez son adresse. Allez effacer nos fichiers chez lui. »",
            new[]
            {
                new DilemmaOption("refuse", "Refuser, et signaler l'adresse à son hébergeur et au CERT national.",
                    "Hors périmètre et illégal : tu restes dans le cadre. Le signalement suit son cours.", E(0, 15, 10),
                    "L'hébergeur a suspendu la machine de l'attaquant après le signalement."),
                new DilemmaOption("police", "Refuser, et aider Ndovu à porter plainte avec les preuves.",
                    "Les preuves sont propres et datées : elles serviront.", E(5, 15, 5),
                    "La plainte de Ndovu est instruite ; tes journaux en sont la pièce principale."),
                new DilemmaOption("accept", "Promettre d'« essayer quelque chose ».",
                    "MIRA t'arrête net : GHOST n'attaque personne. Le client retient la promesse non tenue.", E(-5, -20, -5),
                    "MIRA : « On défend. On ne riposte pas. Jamais. »")
            }),
        new Dilemma("d.op05.friend", "OP-05", "SAM",
            "La règle sudo fautive a été écrite par un ancien collègue de SAM. SAM te demande de ne pas citer son nom.",
            new[]
            {
                new DilemmaOption("facts", "Décrire la règle et sa correction, sans nommer personne.",
                    "Le rapport corrige la cause sans chercher de coupable.", E(5, 10, 5),
                    "Kasai Énergie a revu toutes ses règles sudo. Personne n'a été mis en cause."),
                new DilemmaOption("history", "Joindre l'historique complet des modifications, nom compris.",
                    "C'est exact, mais l'ingénieur est mis à pied ; SAM t'en veut.", E(5, -15, 0),
                    "SAM ne t'a plus parlé de la semaine."),
                new DilemmaOption("hide", "Ne pas mentionner la règle sudo du tout.",
                    "La faille reste en place. Elle resservira.", E(-10, 5, -15),
                    "Kasai Énergie : un nouvel incident sur un autre serveur, même règle.",
                    new DilemmaEcho("OP-08", "SAM", "Kasai a été touché une deuxième fois par la même règle. On aurait dû l'écrire."))
            }),
        new Dilemma("d.op06.intern", "OP-06", "DIRECTION DE TANGANYIKA PORT",
            "Le poste source appartient à une personne en stage à l'accueil. La direction veut mettre fin à son stage.",
            new[]
            {
                new DilemmaOption("facts", "Montrer que la cause est un compte administrateur laissé sur ce poste, pas la personne.",
                    "Le stage continue ; la direction sépare enfin les comptes d'administration.", E(0, 10, 15),
                    "Tanganyika Port a séparé ses comptes d'administration. Le stage continue."),
                new DilemmaOption("neutral", "Rester factuel et ne pas se prononcer sur la personne.",
                    "Le rapport est exact ; la décision reste à la direction.", E(5, 5, 0),
                    "Tanganyika Port a mis le stage en pause le temps de l'enquête interne."),
                new DilemmaOption("agree", "Confirmer que le poste était « la source ».",
                    "Le stage s'arrête. La vraie cause, elle, reste.", E(10, -10, -15),
                    "La personne en stage est partie. Le compte d'administration traîne toujours sur des postes.")
            }),
        new Dilemma("d.op07.sources", "OP-07", "UNE ENQUÊTRICE DE POLICE",
            "Une enquêtrice demande la liste des fichiers partis, « y compris les noms des sources », sans réquisition écrite.",
            new[]
            {
                new DilemmaOption("warrant", "Demander une réquisition écrite et prévenir la direction de la rédaction.",
                    "La procédure est respectée ; les sources restent protégées.", E(5, 10, 20),
                    "La rédaction a pu prévenir chaque source à temps. Personne n'a été exposé."),
                new DilemmaOption("newsroom", "Ne transmettre la liste qu'à la direction de la rédaction.",
                    "Ceux qui doivent protéger les sources ont l'information.", E(10, 5, 10),
                    "La rédaction a protégé ses sources et porté plainte."),
                new DilemmaOption("give", "Transmettre la liste complète tout de suite.",
                    "Des noms de sources circulent hors de la rédaction.", E(-10, -15, -25),
                    "Une source de Mwangaza a dû quitter le pays.",
                    new DilemmaEcho("OP-08", "ECHO", "Une donnée confiée est une personne confiée. Tu l'as appris à Mwangaza."))
            }),
        new Dilemma("d.op08.null", "OP-08", "NULL",
            "Un message arrive sur ton poste, signé 0x4E554C4C : « Tu m'as vu. Tu veux savoir ? »",
            new[]
            {
                new DilemmaOption("report", "Transmettre le message à ECHO, sans répondre.",
                    "ECHO répond seulement : « Bien. Continue d'observer. »", E(0, 15, 5),
                    "ECHO : « NULL n'a jamais écrit à personne avant toi. »"),
                new DilemmaOption("observe", "Ne pas répondre, et l'épingler au tableau.",
                    "Le message reste là. Il ne se passe rien. Pour l'instant.", E(0, 5, 0),
                    "Ton tableau d'enquête compte une pièce de plus, qui ne vient d'aucun incident."),
                new DilemmaOption("answer", "Répondre seul : « Oui. »",
                    "Pas de réponse. Mais ton poste a été consulté depuis une adresse inconnue cette nuit.", E(0, -10, 0),
                    "Quelqu'un a consulté ton poste cette nuit. Rien n'a été pris.")
            })
    };

    public static Dilemma? For(string missionId) => All.FirstOrDefault(d => d.MissionId == missionId);

    public static DilemmaOption? Chosen(OperatorProfile profile, Dilemma dilemma) =>
        profile.Choices.TryGetValue(dilemma.Id, out var id) ? dilemma.Options.FirstOrDefault(o => o.Id == id) : null;

    /// <summary>Reputation from the decisions taken so far (always recomputed, so changing a decision on a replay is fair).</summary>
    public static IReadOnlyDictionary<Faction, int> Reputation(OperatorProfile profile)
    {
        var totals = Enum.GetValues<Faction>().ToDictionary(f => f, _ => 0);
        foreach (var dilemma in All)
            if (Chosen(profile, dilemma) is { } option)
                foreach (var (faction, delta) in option.Effects) totals[faction] = Math.Clamp(totals[faction] + delta, -100, 100);
        return totals;
    }

    public static string Name(Faction faction) => faction switch
    {
        Faction.Clients => "Clients",
        Faction.Equipe => "Équipe GHOST",
        _ => "Personnes touchées"
    };

    /// <summary>Lines a later mission shows because of an earlier decision.</summary>
    public static IEnumerable<StoryMessage> Echoes(OperatorProfile profile, string missionId) =>
        All.Select(d => Chosen(profile, d)?.Echo).Where(e => e is not null && e.MissionId == missionId)
            .Select(e => new StoryMessage(e!.From, e.Text, MissionStage.Contrat));

    /// <summary>The hub's news: what came of each decision, latest mission first.</summary>
    public static IEnumerable<(string From, string Text)> News(OperatorProfile profile) =>
        All.Reverse().Select(d => (d, o: Chosen(profile, d))).Where(x => x.o is not null)
            .Select(x => (x.d.MissionId == "OP-08" ? "ECHO" : "MIRA", x.o!.Later));
}
