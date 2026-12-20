using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station.Missions;

/// <summary>
/// OP-03 "Vitrine": an online shop's web server is swept by an automated scanner that finds a database backup
/// left in the web root. The operator reads the Apache access log: who, with what tool, what leaked.
/// </summary>
public sealed class WebScanMission : IMissionDefinition
{
    public static readonly WebScanMission Instance = new();

    public string Id => "OP-03";
    public string Code => "OP-03";
    public string Title => "Vitrine";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Une boutique en ligne inondée d'erreurs 404. Identifie le scanner, ce qu'il a trouvé, et ferme la fuite.";
    public IReadOnlyList<string> Requires => new[] { "OP-02" };

    private const string LogPath = "/var/log/apache2/access.log";
    private static readonly (string Agent, string Tool)[] Tools =
    {
        ("Nikto/2.5.0", "nikto"),
        ("gobuster/3.6", "gobuster"),
        ("Mozilla/5.0 (compatible; ffuf/2.1.0)", "ffuf")
    };
    private static readonly string[] Browsers =
    {
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Firefox/133.0",
        "Mozilla/5.0 (Linux; Android 14) Chrome/131.0 Mobile",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_6) Safari/605.1.15"
    };
    private static readonly string[] Pages = { "/", "/produits?id=12", "/produits?id=31", "/produits?id=7", "/panier", "/static/app.css", "/static/logo.svg", "/contact" };
    private static readonly string[] Words = { "admin", "backup", "old", "test", "dev", "config", "wp-admin", "phpmyadmin", "private", "db", "sql", "uploads", "tmp", "api", "logs", "secret", "install", "server-status", "staging", "dump" };
    private static readonly string[] Extensions = { "", "/", ".php", ".zip", ".bak", ".tar.gz", ".old", ".txt" };
    private static readonly string[] Backups = { "boutique-2026-12.sql", "baobab-db.sql.gz", "export-clients.sql", "site-complet.zip" };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var taken = new HashSet<string>();
        var customers = Enumerable.Range(0, 9).Select(_ => Address(random, taken)).ToArray();
        var attacker = Address(random, taken);
        var (agent, tool) = random.Pick(Tools);
        var backup = "/sauvegardes/" + random.Pick(Backups);
        var events = new List<(int, string, int, int, string)>(); // second, ip, status, bytes, request + agent

        for (var i = 0; i < 80; i++)
        {
            var ip = random.Pick(customers);
            events.Add((9 * 3600 + random.Next(0, 10 * 3600), ip, 200, random.Next(800, 40000), $"GET {random.Pick(Pages)}|{random.Pick(Browsers)}"));
        }
        for (var i = 0; i < 4; i++)
            events.Add((9 * 3600 + random.Next(0, 10 * 3600), random.Pick(customers), 404, 196, $"GET /favicon.ico|{random.Pick(Browsers)}"));

        // The sweep: a wordlist of paths, almost all 404, a few seconds apart.
        var start = 14 * 3600 + random.Next(0, 1800);
        var paths = random.Shuffle(Words.SelectMany(w => Extensions.Select(e => "/" + w + e))).Take(random.Next(45, 90)).ToArray();
        var t = start;
        foreach (var path in paths)
        {
            t += random.Next(0, 3);
            events.Add((t, attacker, 404, 196, $"GET {path}|{agent}"));
        }
        t += random.Next(1, 4);
        events.Add((t, attacker, 200, 1342, $"GET /sauvegardes/|{agent}"));
        var found = t;
        t += random.Next(20, 90);
        var leak = t;
        events.Add((leak, attacker, 200, random.Next(30_000_000, 60_000_000), $"GET {backup}|{agent}"));
        // NULL: one polite request, the night before the sweep.
        events.Add((3 * 3600 + 33 * 60 + 33, "203.0.113.33", 404, 196, $"GET /{Signature}|{Signature}"));

        string Line((int Second, string Ip, int Status, int Bytes, string Request) e)
        {
            var parts = e.Request.Split('|');
            return $"{e.Ip} - - [19/Dec/2026:{Clock(e.Second)} +0000] \"{parts[0]} HTTP/1.1\" {N(e.Status)} {N(e.Bytes)} \"-\" \"{parts[1]}\"";
        }
        var ordered = events.OrderBy(e => e.Item1).ThenBy(e => e.Item2, StringComparer.Ordinal).ThenBy(e => e.Item5, StringComparer.Ordinal).ToArray();
        var log = string.Concat(ordered.Select(e => Line(e) + "\n"));
        var errors = paths.Length;

        var relay = Address(random, taken);
        var files = new[]
        {
            Brief("OPÉRATION VITRINE\n" +
                  "Baobab Market, boutique en ligne, voit son tableau de bord se remplir d'erreurs 404 cet après-midi (19 déc.).\n" +
                  $"Le journal d'accès du serveur web est dans {LogPath}.\n" +
                  "Trouve qui fouille le site, avec quel outil, et ce qu'il a réussi à récupérer.\n" +
                  "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve."),
            Notes("Format d'une ligne : adresse - - [date:heure] \"requête\" code taille \"référent\" \"agent utilisateur\".\n" +
                  "Code 200 = trouvé et envoyé, 404 = n'existe pas. L'agent utilisateur dit quel logiciel a fait la requête.\n" +
                  "Avec cut -d ' ' -f 1 tu gardes le premier champ (l'adresse), -f 9 le code de réponse."),
            Log(LogPath, log),
            Host("baobab-web")
        };

        var objectives = new[]
        {
            new OperationObjective("1", "Quelle adresse IP fouille le site ?", attacker, true, new[]
            {
                "Rappel : chaque ligne commence par l'adresse qui a fait la requête.",
                "Piste : garde le premier champ de chaque ligne, puis compte les adresses.",
                $"Démonstration : cut -d ' ' -f 1 {LogPath} | sort | uniq -c | sort -rn | head -n 3"
            }),
            new OperationObjective("2", "Quel outil utilise-t-il (nom du logiciel) ?", tool, false, new[]
            {
                "Rappel : le dernier champ entre guillemets est l'agent utilisateur.",
                "Piste : affiche quelques requêtes de cette adresse et lis la fin de la ligne.",
                $"Démonstration : grep <adresse> {LogPath} | head -n 2"
            }),
            new OperationObjective("3", "Quel fichier (chemin complet) a-t-il téléchargé avec succès ?", backup, true, new[]
            {
                "Rappel : 200 veut dire que le serveur a trouvé et envoyé la ressource.",
                "Piste : parmi les requêtes de l'attaquant, garde celles qui ont réussi.",
                $"Démonstration : grep <adresse> {LogPath} | grep ' 200 '"
            }),
            new OperationObjective("4", "Combien d'erreurs 404 son balayage a-t-il provoquées ?", N(errors), true, new[]
            {
                "Rappel : une adresse qui essaie une liste de chemins laisse une erreur 404 par chemin absent.",
                "Piste : garde ses requêtes, puis compte celles qui ont renvoyé 404.",
                $"Démonstration : grep <adresse> {LogPath} | grep -c ' 404 '"
            })
        };

        var first = ordered.First(e => e.Item2 == attacker);
        var leakLine = ordered.First(e => e.Item1 == leak && e.Item2 == attacker);
        return new OperationScenario("OP-03", "Vitrine",
            "Balayage automatisé d'une boutique en ligne fictive. Lis le journal du serveur web et mesure la fuite.",
            new[] { "T1595.003 Active Scanning: Wordlist Scanning" }, files, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = Line(first),
                ["2"] = Line(first),
                ["3"] = Line(leakLine),
                ["4"] = $"{N(errors)} réponses 404 pour {attacker}"
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["attacker"] = attacker,
                ["relay"] = relay,
                ["tool"] = tool,
                ["agent"] = agent,
                ["backup"] = backup,
                ["errors"] = N(errors),
                ["start"] = Clock(start),
                ["found"] = Clock(found),
                ["leak"] = Clock(leak),
                ["customers"] = string.Join(' ', customers),
                ["anomaly"] = Signature
            }
        };
    }

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = Generate(seed);
        var f = scenario.Facts;
        string attacker = f["attacker"], relay = f["relay"], backup = f["backup"], agent = f["agent"];

        var wrongAddresses = new Dictionary<string, string>(StringComparer.Ordinal);
        Wrong(wrongAddresses, f["customers"].Split(' '), "c'est un client : des pages produits, un panier, un navigateur ordinaire.");
        wrongAddresses["203.0.113.33"] = "une seule requête, la nuit dernière. Étrange, mais ce n'est pas le balayage de cet après-midi.";
        var wrongPaths = new Dictionary<string, string>(StringComparer.Ordinal);
        Wrong(wrongPaths, Pages, "c'est une page normale de la boutique : la retirer casserait le site.");
        wrongPaths["/sauvegardes/"] = "c'est le dossier. Retire le fichier qui a fuité (et désactive l'affichage du dossier dans le rapport).";

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("ÉLEVÉE", "Pic d'erreurs 404 sur baobab-web", "SIEM GHOST · règle WEB-404-BURST", f["start"],
                "Des dizaines de pages introuvables demandées en quelques minutes par une seule source, puis un téléchargement volumineux."),
            "Baobab Market",
            "Baobab Market, boutique en ligne partenaire de GHOST, nous mandate pour analyser le pic d'erreurs de son serveur web, " +
            "établir ce qui a été récupéré et fermer la fuite.",
            new[]
            {
                "Autorisé : lire le journal d'accès de baobab-web (lecture seule).",
                "Autorisé : bloquer une adresse sur le pare-feu applicatif, retirer un fichier du site.",
                "Interdit : toute action contre la machine du scanner ou ses services."
            },
            new[]
            {
                new TutorialStep("Lis d'abord le mandat.", "cat brief.txt", "Toujours le contexte avant les preuves.", new[] { "cat", "brief" }),
                new TutorialStep("Apprends à lire une ligne du serveur web.", "cat notes.txt",
                    "Adresse, date, requête, code de réponse, taille, agent utilisateur : six informations par ligne.", new[] { "cat", "notes" }),
                new TutorialStep("Regarde les premières requêtes.", $"head -n 5 {LogPath}",
                    "Des pages produits, un panier, des navigateurs : c'est le trafic normal d'une boutique.", new[] { "head", "access.log" }),
                new TutorialStep("Trouve qui fait le plus de requêtes.", $"cut -d ' ' -f 1 {LogPath} | sort | uniq -c | sort -rn | head -n 3",
                    "cut -d ' ' -f 1 garde le premier champ (l'adresse). La première ligne domine tout le reste : réponds à la question 1.",
                    new[] { "cut", "uniq" }),
                new TutorialStep("Regarde ce que cette adresse demande.", $"grep <adresse> {LogPath} | head -n 5",
                    "/admin, /backup.zip, /.env… : des chemins pris dans une liste, pas une visite. Lis l'agent utilisateur en fin de ligne : question 2.",
                    new[] { "grep", "head" }),
                new TutorialStep("Garde ses requêtes réussies.", $"grep <adresse> {LogPath} | grep ' 200 '",
                    "Au milieu des 404, quelques 200 : ce que le scanner a trouvé. Regarde la taille. Question 3.", new[] { "grep", "200" }),
                new TutorialStep("Compte ses erreurs.", $"grep <adresse> {LogPath} | grep -c ' 404 '",
                    "Chaque chemin absent laisse une 404. Question 4.", new[] { "404", "-c" })
            },
            new[]
            {
                new MissionAction("block", "block", "Bloquer l'adresse",
                    "Ajoute une règle sur le pare-feu applicatif (WAF) : cette adresse reçoit 403 sur tout le site.",
                    attacker, true, wrongAddresses,
                    attacker + " - - [19/Dec/2026:{clock} +0000] \"GET /admin.php HTTP/1.1\" 403 0 \"-\" \"" + agent + "\"",
                    $"Règle WAF ajoutée : {attacker} est refusé (403).")
                { Placeholder = "adresse IP", Button = "Bloquer" },
                new MissionAction("remove", "remove", "Retirer le fichier exposé",
                    "Déplace le fichier hors du dossier publié par le serveur web.",
                    backup, true, wrongPaths,
                    "{clock} baobab-web ghost-ops: " + backup + " moved to /srv/archives (not served)",
                    $"{backup} retiré du site. Il n'est plus téléchargeable.")
                { Placeholder = "chemin du fichier" },
                new MissionAction("block-relay", "block", "Bloquer la nouvelle adresse",
                    "Le même outil revient d'une autre adresse. Lis le journal en direct pour la trouver.",
                    relay, true, wrongAddresses,
                    relay + " - - [19/Dec/2026:{clock} +0000] \"GET /sauvegardes/ HTTP/1.1\" 403 0 \"-\" \"" + agent + "\"",
                    $"Règle WAF ajoutée : {relay} est refusé à son tour.")
                {
                    RevealedBy = "block",
                    Placeholder = "adresse IP",
                    Button = "Bloquer",
                    Threat = relay + " - - [19/Dec/2026:{clock} +0000] \"GET /sauvegardes/ HTTP/1.1\" 200 1342 \"-\" \"" + agent + "\"",
                    Reaction = "MIRA : Le même agent utilisateur revient depuis une autre adresse, et il vise directement /sauvegardes/. Bloque-le."
                }
            },
            attacker + " - - [19/Dec/2026:{clock} +0000] \"GET /sauvegardes/ HTTP/1.1\" 200 1342 \"-\" \"" + agent + "\"",
            new[]
            {
                new ReportChoice("backups", "Ne jamais stocker de sauvegarde dans le dossier publié ; les chiffrer et les garder ailleurs.", true,
                    "C'est la cause : un fichier sensible accessible à quiconque devine son chemin."),
                new ReportChoice("indexes", "Désactiver l'affichage du contenu des dossiers (Options -Indexes).", true,
                    "La page /sauvegardes/ a listé son contenu au scanner."),
                new ReportChoice("rotate", "Considérer la base comme volée : changer les mots de passe et secrets qu'elle contient, prévenir les clients et l'autorité de protection des données.", true,
                    "Une fuite de données personnelles impose d'informer et de limiter les dégâts."),
                new ReportChoice("waf", "Alerter et limiter automatiquement les rafales de 404 depuis une même source.", true,
                    "Le balayage a duré plusieurs minutes avant le téléchargement : une alerte rapide l'aurait coupé."),
                new ReportChoice("theme", "Changer le thème graphique du site.", false, "L'apparence n'a rien à voir avec la fuite."),
                new ReportChoice("rename", "Renommer le fichier avec un nom plus difficile, et le laisser en place.", false,
                    "Cacher n'est pas protéger : un fichier publié finit par être trouvé."),
                new ReportChoice("logs", "Effacer le journal d'accès pour libérer de la place.", false, "C'est la preuve de la fuite et la base de la notification."),
                new ReportChoice("customers", "Bloquer toutes les adresses qui ont reçu une erreur 404.", false,
                    "Des clients légitimes ont aussi des 404 (favicon.ico) : tu les couperais.")
            },
            new[]
            {
                new ReportChoice("T1595.003", "T1595.003 Active Scanning : Wordlist Scanning", true, "Une liste de chemins essayée automatiquement, des dizaines de 404."),
                new ReportChoice("T1110", "T1110 Brute Force", false, "Aucun mot de passe n'a été essayé : ce sont des chemins de fichiers."),
                new ReportChoice("T1566", "T1566 Phishing", false, "Aucun e-mail : l'attaquant a trouvé seul le fichier exposé."),
                new ReportChoice("T1486", "T1486 Data Encrypted for Impact", false, "Rien n'a été chiffré : les données ont été copiées.")
            },
            new[]
            {
                new TimelineEntry(f["start"], $"Début du balayage depuis {attacker} ({f["tool"]}) : {f["errors"]} chemins introuvables.", TimelineActor.Attaquant),
                new TimelineEntry(f["found"], "Le dossier /sauvegardes/ répond 200 et liste son contenu.", TimelineActor.Attaquant),
                new TimelineEntry(f["leak"], $"Téléchargement de {backup}.", TimelineActor.Attaquant),
                new TimelineEntry("+", $"Tu bloques {attacker}, puis {relay}, et retires le fichier du site.", TimelineActor.Defense)
            },
            new[]
            {
                $"cut -d ' ' -f 1 {LogPath} | sort | uniq -c | sort -rn | head -n 3",
                $"cut -d ' ' -f 9 {LogPath} | sort | uniq -c",
                $"grep <adresse> {LogPath} | grep -v ' 404 '",
                $"grep -i <outil> {LogPath} | cut -d ' ' -f 1 | sort -u"
            },
            new[]
            {
                Mira("Baobab Market voit ses erreurs 404 s'envoler. Quelqu'un fouille leur site. Je veux savoir s'il a trouvé quelque chose.", MissionStage.Alerte),
                Echo("Un scanner fait beaucoup de bruit pour peu de résultats. Ce qui compte, c'est le peu de résultats.", MissionStage.Contrat),
                Sam("Le journal Apache est dans /var/log/apache2/access.log. Le code de réponse est le 9e champ.", MissionStage.Enquete),
                Mira("Il a téléchargé une sauvegarde. Coupe-le et retire ce fichier tout de suite.", MissionStage.Action),
                Sam("Le fichier n'est plus servi. Reste à dire à Baobab ce que la fuite implique.", MissionStage.Rapport),
                Echo("Le Miroir garde l'après-midi : chaque 404, et la seule réponse 200 qui comptait.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.T1595", "Repérer un balayage web", "Reconnaissance", MissionSide.Defense),
                new SkillDefinition("base.weblogs", "Lire un journal de serveur web", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK T1595.003 : attack.mitre.org/techniques/T1595/003",
                "OWASP, « Logging Cheat Sheet »",
                "CyberDefenders, labs d'analyse de journaux web"
            },
            "Le Miroir : revois le balayage pas à pas, jusqu'au téléchargement.")
        {
            KillChain = new[]
            {
                new KillChainPhase("leak", "Sauvegarde copiée", 0, $"L'attaquant détenait une copie de {backup}."),
                new KillChainPhase("crack", "Mots de passe cassés", 8 * 60, "Il a cassé les mots de passe faibles des comptes clients."),
                new KillChainPhase("admin", "Accès administrateur", 16 * 60, "Il s'est connecté à l'administration de la boutique."),
                new KillChainPhase("sale", "Données revendues", 25 * 60, "Il a mis en vente la base clients.")
            },
            Anomaly = Signature,
            Chart = new AlertChartSpec(LogPath, "\" 404 ", "erreurs 404 / heure", 9, 60,
                "Le graphique compte les erreurs 404 par heure. Une heure explose : le balayage."),
            QuietAlerts = new[] { ("INFO", "Certificat TLS renouvelé · close"), ("BAS", "Temps de réponse de /panier en hausse · assignée") },
            ActionsTitle = "Pare-feu applicatif et site",
            LiveStart = 15 * 3600,
            Reconstruction = Reconstruct(scenario)
        };
    }

    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario)
    {
        var f = scenario.Facts;
        var log = Lines(scenario, LogPath);
        var mine = log.Where(l => l.StartsWith(f["attacker"] + " ", StringComparison.Ordinal)).ToArray();
        var errors = mine.Where(l => l.Contains("\" 404 ", StringComparison.Ordinal)).ToArray();
        var hits = mine.Where(l => l.Contains("\" 200 ", StringComparison.Ordinal)).ToArray();
        var customers = log.Where(l => !mine.Contains(l) && l.Contains("\" 200 ", StringComparison.Ordinal)).Take(3).ToArray();
        return new[]
        {
            new ReplayStep("09:00 →", "La boutique tourne", "Des clients consultent des produits et remplissent leur panier.",
                "—", customers, "Le trafic normal : des pages connues, des navigateurs ordinaires, des réponses 200.", TimelineActor.Systeme),
            new ReplayStep(f["start"], "Le balayage commence",
                $"Une seule adresse demande des chemins pris dans une liste (/admin, /backup.zip…) avec l'outil {f["tool"]}.",
                "T1595.003 Wordlist Scanning", errors.Take(4).ToArray(),
                "Des chemins qui n'existent pas, à quelques secondes d'intervalle, et un agent utilisateur d'outil : c'est un scanner.", TimelineActor.Attaquant),
            new ReplayStep(f["start"] + " →", $"{f["errors"]} erreurs",
                "Chaque essai raté laisse une 404. C'est bruyant : une règle qui compte les 404 par source le voit en quelques secondes.",
                "T1595.003", errors.Skip(errors.Length - 2).ToArray(),
                "Compte les 404 par adresse : grep ' 404 ' access.log | cut -d ' ' -f 1 | sort | uniq -c | sort -rn", TimelineActor.Attaquant),
            new ReplayStep(f["found"], "Un dossier répond", "/sauvegardes/ existe et affiche la liste de ses fichiers.",
                "Découverte", hits.Take(1).ToArray(), "Un 200 au milieu des 404 : c'est ce que le scanner cherchait.", TimelineActor.Attaquant),
            new ReplayStep(f["leak"], "La fuite", $"Le scanner télécharge {f["backup"]} : des dizaines de mégaoctets.",
                "Collecte de données exposées", hits.Skip(1).ToArray(),
                "Regarde la taille (10e champ) : une réponse énorme vers une adresse inconnue mérite toujours une question.", TimelineActor.Attaquant),
            new ReplayStep("+", "Le SOC intervient",
                $"Tu bloques {f["attacker"]}, puis {f["relay"]} qui revient avec le même outil, et retires le fichier du site.", "Confinement",
                new[]
                {
                    $"{f["attacker"]} - - \"GET /admin.php HTTP/1.1\" 403 0 \"{f["agent"]}\"",
                    $"{f["relay"]} - - \"GET /sauvegardes/ HTTP/1.1\" 403 0 \"{f["agent"]}\"",
                    $"baobab-web ghost-ops: {f["backup"]} moved to /srv/archives (not served)"
                },
                "Un scanner bloqué revient souvent ailleurs avec le même agent utilisateur : filtre aussi sur l'agent.", TimelineActor.Defense)
        };
    }
}
