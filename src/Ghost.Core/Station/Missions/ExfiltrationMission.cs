using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station.Missions;

/// <summary>
/// OP-07 "Fuite": a newsroom workstation sends tens of large uploads to a file-sharing site in the middle of the night.
/// The operator reads the web proxy: where the data goes, from which machine, how many uploads, since when.
/// </summary>
public sealed class ExfiltrationMission : IMissionDefinition
{
    public static readonly ExfiltrationMission Instance = new();

    public string Id => "OP-07";
    public string Code => "OP-07";
    public string Title => "Fuite";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Des gigaoctets quittent une rédaction en pleine nuit. Trouve la destination, la machine, et ferme le robinet.";
    public IReadOnlyList<string> Requires => new[] { "OP-06" };

    private const string Proxy = "/var/log/proxy.log";
    private static readonly string[] Staff = { "ama", "baraka", "chausiku", "dalila", "eshe", "faraji", "gift", "hodari", "imani", "jabari" };
    private static readonly string[] Destinations = { "partage-express.example", "fichiers-libres.example", "cloud-depot.example", "envoi-rapide.example" };
    private static readonly string[] Legit = { "cms.mwangaza.org", "webmail.mwangaza.org", "agence-presse.example.com", "meteo.example.com", "archives.mwangaza.org" };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var staff = random.Shuffle(Staff);
        var victim = staff[0];
        var destination = random.Pick(Destinations);
        var relay = random.Shuffle(Destinations.Where(d => d != destination)).First();
        var ips = staff.ToDictionary(u => u, _ => "10.80.0." + N(random.Next(100, 200)));
        while (ips.Values.Distinct().Count() < ips.Count) ips[staff[random.Next(0, staff.Count)]] = "10.80.0." + N(random.Next(100, 200));
        var machine = ips[victim];

        var events = new List<(int, string)>();
        string Req(string user, string method, string host, string path, int bytes, int status) =>
            $"user={user} src={ips[user]} method={method} host={host} path={path} bytes_out={N(bytes)} status={N(status)}";
        // A newsroom day: reading, e-mail, photos uploaded to the CMS (some large, and that is normal).
        for (var i = 0; i < 70; i++)
        {
            var user = random.Pick(staff);
            var host = random.Pick(Legit);
            events.Add((8 * 3600 + random.Next(0, 11 * 3600), Req(user, "GET", host, "/", random.Next(300, 900), 200)));
        }
        for (var i = 0; i < 14; i++)
        {
            var user = random.Pick(staff);
            var cms = i % 2 == 0;
            events.Add((9 * 3600 + random.Next(0, 9 * 3600), Req(user, "POST", cms ? "cms.mwangaza.org" : "webmail.mwangaza.org", cms ? "/medias" : "/envoyer",
                cms ? random.Next(2_000_000, 9_000_000) : random.Next(2_000, 40_000), 200)));
        }

        // The leak: equal-sized chunks, a few seconds apart, at night, from one machine.
        const int warning = 86400 + 3 * 3600 + 33 * 60 + 33; // the night of the leak, 03:33:33
        var start = 86400 + 3 * 3600 + 40 * 60 + random.Next(0, 1200);
        var uploads = random.Next(24, 48);
        const int Chunk = 52_428_800;
        var t = start;
        for (var i = 0; i < uploads; i++)
        {
            t += random.Next(20, 45);
            events.Add((t, Req(victim, "POST", destination, $"/api/upload/part-{N(i + 1)}", Chunk, 200)));
        }
        // NULL: 33 bytes to a domain made of the signature, before the leak.
        events.Add((warning, Req(victim, "POST", Signature + ".example", "/", 33, 204)));

        string Line(int s, string l) => $"Dec {(s >= 86400 ? "19" : "18")} {Clock(s)} mwangaza-proxy squid[{N(900 + s % 89)}]: {l}";
        var files = new[]
        {
            Brief("OPÉRATION FUITE\n" +
                  "Mwangaza Média : le pare-feu signale un volume sortant anormal cette nuit (19 déc.).\n" +
                  $"Le proxy web journalise chaque requête sortante dans {Proxy}, avec la taille envoyée (bytes_out).\n" +
                  "Trouve où partent les données, depuis quelle machine, combien d'envois, et depuis quand.\n" +
                  "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve."),
            Notes("Les journalistes envoient légitimement des photos lourdes sur cms.mwangaza.org.\n" +
                  "Champs : 1-3 date et heure, 6 user, 7 src (adresse du poste), 8 method, 9 host (destination), 10 path, 11 bytes_out.\n" +
                  "La rédaction protège ses sources : une fuite de ses archives met des personnes en danger."),
            Log(Proxy, MissionKit.Log(events, Line)),
            Host("mwangaza-proxy")
        };

        var firstUpload = events.Where(e => e.Item2.Contains(destination, StringComparison.Ordinal)).Min(e => e.Item1);
        var objectives = new[]
        {
            new OperationObjective("1", "Vers quel domaine partent les données ?", destination, false, new[]
            {
                "Rappel : un envoi vers l'extérieur, c'est un POST.",
                "Piste : garde les POST, extrais la destination (9e champ) et compte-les.",
                $"Démonstration : grep POST {Proxy} | cut -d ' ' -f 9 | sort | uniq -c | sort -rn"
            }),
            new OperationObjective("2", "Depuis quelle machine (adresse interne) ?", machine, true, new[]
            {
                "Rappel : src est l'adresse du poste qui envoie.",
                "Piste : garde les requêtes vers ce domaine et regarde le 7e champ.",
                $"Démonstration : grep <domaine> {Proxy} | cut -d ' ' -f 7 | sort | uniq -c"
            }),
            new OperationObjective("3", "Combien d'envois (POST) vers ce domaine ?", N(uploads), true, new[]
            {
                "Rappel : chaque morceau envoyé laisse une ligne.",
                "Piste : garde les requêtes vers ce domaine, puis compte.",
                $"Démonstration : grep <domaine> {Proxy} | grep -c POST"
            }),
            new OperationObjective("4", "À quelle heure (HH:MM:SS) a eu lieu le premier envoi ?", Clock(firstUpload), true, new[]
            {
                "Rappel : le journal est trié par heure.",
                "Piste : la première ligne vers ce domaine donne l'heure du début.",
                $"Démonstration : grep <domaine> {Proxy} | head -n 1"
            })
        };

        var first = events.Where(e => e.Item2.Contains(destination, StringComparison.Ordinal)).OrderBy(e => e.Item1).First();
        return new OperationScenario("OP-07", "Fuite",
            "Exfiltration vers un site de partage dans une rédaction fictive. Lis le proxy.",
            new[] { "T1567.002 Exfiltration Over Web Service: Exfiltration to Cloud Storage", "T1030 Data Transfer Size Limits" }, files, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = Line(first.Item1, first.Item2),
                ["2"] = Line(first.Item1, first.Item2),
                ["3"] = $"{N(uploads)} POST de 50 Mo vers {destination}",
                ["4"] = Line(first.Item1, first.Item2)
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["destination"] = destination,
                ["relay"] = relay,
                ["machine"] = machine,
                ["victim"] = victim,
                ["uploads"] = N(uploads),
                ["volume"] = N(uploads * 50),
                ["start"] = Clock(first.Item1),
                ["warning"] = Clock(warning),
                ["machines"] = string.Join(' ', staff.Skip(1).Select(u => ips[u])),
                ["anomaly"] = Signature
            }
        };
    }

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = Generate(seed);
        var f = scenario.Facts;
        string destination = f["destination"], relay = f["relay"], machine = f["machine"];
        var wrongDomains = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["cms.mwangaza.org"] = "c'est le site de la rédaction : les photos lourdes y sont normales.",
            ["mwangaza.org"] = "c'est le domaine de la rédaction : tout s'arrêterait."
        };
        Wrong(wrongDomains, Legit, "destination habituelle de la rédaction, sans lien avec la fuite.");
        var wrongMachines = new Dictionary<string, string>(StringComparer.Ordinal);
        Wrong(wrongMachines, f["machines"].Split(' '), "ce poste n'a rien envoyé d'anormal.");

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("CRITIQUE", "Volume sortant anormal depuis la rédaction", "SIEM GHOST · règle PRX-EGRESS-VOLUME", f["start"],
                "Plus d'un gigaoctet envoyé vers un même site de partage en pleine nuit, par morceaux de taille identique."),
            "Mwangaza Média",
            "Mwangaza Média, rédaction partenaire de GHOST, nous mandate pour identifier la fuite de cette nuit et l'arrêter. " +
            "Ses archives contiennent l'identité de sources à protéger.",
            new[]
            {
                "Autorisé : lire le journal du proxy (lecture seule).",
                "Autorisé : bloquer un domaine sur le proxy, isoler un poste de la rédaction.",
                "Interdit : toute action sur le site de partage ou ses comptes."
            },
            new[]
            {
                new TutorialStep("Lis d'abord le mandat.", "cat brief.txt", "Toujours le contexte avant les preuves.", new[] { "cat", "brief" }),
                new TutorialStep("Apprends les champs du proxy.", "cat notes.txt", "Qui, depuis où, quelle méthode, vers où, combien d'octets.", new[] { "cat", "notes" }),
                new TutorialStep("Regarde les envois.", $"grep POST {Proxy} | head -n 5", "Le jour : des photos vers le CMS, des e-mails. C'est normal.", new[] { "POST", "head" }),
                new TutorialStep("Compte les destinations des envois.", $"grep POST {Proxy} | cut -d ' ' -f 9 | sort | uniq -c | sort -rn",
                    "Une destination inconnue domine tout le reste : question 1.", new[] { "cut", "uniq" }),
                new TutorialStep("Trouve la machine qui envoie.", $"grep <domaine> {Proxy} | cut -d ' ' -f 7 | sort | uniq -c",
                    "Une seule adresse : question 2.", new[] { "-f 7" }),
                new TutorialStep("Compte les envois.", $"grep <domaine> {Proxy} | grep -c POST", "Question 3. Regarde aussi bytes_out : 50 Mo à chaque fois.", new[] { "-c", "POST" }),
                new TutorialStep("Trouve le début.", $"grep <domaine> {Proxy} | head -n 1", "La première ligne donne l'heure : question 4.", new[] { "head", "-n 1" })
            },
            new[]
            {
                new MissionAction("block", "block", "Bloquer le domaine",
                    "Ajoute le domaine à la liste noire du proxy.",
                    destination, false, wrongDomains,
                    "Dec 19 {clock} mwangaza-proxy squid[901]: src=" + machine + " method=POST host=" + destination + " status=403 action=BLOCKED",
                    $"{destination} bloqué. Les envois suivants sont refusés.")
                { Placeholder = "domaine", Button = "Bloquer" },
                new MissionAction("isolate", "isolate", "Isoler le poste",
                    "L'EDR coupe le poste du réseau, sauf de la console de sécurité.",
                    machine, true, wrongMachines,
                    "Dec 19 {clock} " + machine + " EDR: network isolation active (console GHOST only)",
                    $"Poste {machine} isolé. Il n'envoie plus rien, vers nulle part.")
                { Placeholder = "adresse du poste", Button = "Isoler" },
                new MissionAction("block-relay", "block", "Bloquer le nouveau site",
                    "Les envois basculent vers un autre site. Lis le journal en direct.",
                    relay, false, wrongDomains,
                    "Dec 19 {clock} mwangaza-proxy squid[901]: src=" + machine + " method=POST host=" + relay + " status=403 action=BLOCKED",
                    $"{relay} bloqué à son tour.")
                {
                    RevealedBy = "block",
                    Placeholder = "domaine",
                    Button = "Bloquer",
                    Threat = "Dec 19 {clock} mwangaza-proxy squid[907]: user=" + f["victim"] + " src=" + machine + " method=POST host=" + relay + " path=/api/upload bytes_out=52428800 status=200",
                    Reaction = "MIRA : Bloqué… et ça repart aussitôt vers un autre site de partage. Bloque-le, et isole ce poste."
                }
            },
            "Dec 19 {clock} mwangaza-proxy squid[907]: src=" + machine + " method=POST host=" + destination + " path=/api/upload bytes_out=52428800 status=200",
            new[]
            {
                new ReportChoice("egress", "Alerter sur les volumes sortants anormaux par poste, surtout la nuit.", true,
                    "Plus d'un gigaoctet en une heure depuis un poste : la règle aurait sonné au bout de quelques minutes."),
                new ReportChoice("allow", "N'autoriser les sites de partage que pour les besoins validés.", true,
                    "La rédaction utilise son CMS : un site de partage public n'a rien à faire dans son trafic."),
                new ReportChoice("forensic", $"Analyser le poste {machine} pour trouver le programme qui envoyait et comment il est arrivé.", true,
                    "Bloquer la destination n'enlève pas la cause sur le poste."),
                new ReportChoice("sources", "Prévenir la direction de la rédaction pour protéger les sources exposées.", true,
                    "La fuite touche des personnes : c'est la conséquence la plus grave et elle n'attend pas."),
                new ReportChoice("internet", "Couper Internet à toute la rédaction pendant une semaine.", false, "La rédaction ne pourrait plus travailler ; la fuite venait d'un seul poste."),
                new ReportChoice("cms", "Bloquer cms.mwangaza.org, il envoie aussi de gros fichiers.", false, "C'est un usage normal et documenté."),
                new ReportChoice("blame", $"Accuser publiquement l'utilisateur de {machine}.", false,
                    "Rien ne prouve encore qu'il l'a fait volontairement : un programme malveillant peut envoyer à sa place."),
                new ReportChoice("silence", "Ne rien dire pour ne pas inquiéter.", false, "Les personnes exposées doivent être prévenues pour se protéger.")
            },
            new[]
            {
                new ReportChoice("T1567.002", "T1567.002 Exfiltration to Cloud Storage", true, "Des envois vers un site de partage public."),
                new ReportChoice("T1030", "T1030 Data Transfer Size Limits", true, "Des morceaux de taille identique (50 Mo) pour passer inaperçu."),
                new ReportChoice("T1110", "T1110 Brute Force", false, "Aucun mot de passe deviné dans ce journal."),
                new ReportChoice("T1486", "T1486 Data Encrypted for Impact", false, "Les données ont été copiées, pas chiffrées.")
            },
            new[]
            {
                new TimelineEntry(f["start"], $"Premier envoi de 50 Mo vers {destination} depuis {machine}.", TimelineActor.Attaquant),
                new TimelineEntry(f["start"], "Le SIEM lève PRX-EGRESS-VOLUME.", TimelineActor.Systeme),
                new TimelineEntry(f["start"] + " →", $"{f["uploads"]} envois, environ {f["volume"]} Mo.", TimelineActor.Attaquant),
                new TimelineEntry("+", $"Tu bloques {destination}, puis {relay}, et isoles {machine}.", TimelineActor.Defense)
            },
            new[]
            {
                $"grep POST {Proxy} | cut -d ' ' -f 9 | sort | uniq -c | sort -rn",
                $"grep <domaine> {Proxy} | cut -d ' ' -f 11 | sort | uniq -c",
                $"grep <domaine> {Proxy} | tail -n 1",
                $"grep bytes_out=33 {Proxy}"
            },
            new[]
            {
                Mira("Mwangaza Média : des gigaoctets sortent de la rédaction en pleine nuit. Leurs archives contiennent des sources. C'est grave.", MissionStage.Alerte),
                Echo("Une fuite se mesure : où, d'où, combien, depuis quand. Puis on ferme.", MissionStage.Contrat),
                Sam("Le proxy voit tout ce qui sort. bytes_out est ton compteur.", MissionStage.Enquete),
                Mira("Chaque minute, 50 Mo de plus. Bloque la destination et isole le poste.", MissionStage.Action),
                Sam("Plus rien ne sort. Le rapport doit parler des sources exposées, pas seulement des octets.", MissionStage.Rapport),
                Echo("Le Miroir garde cette nuit, morceau par morceau.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.T1567", "Repérer une exfiltration", "Exfiltration", MissionSide.Defense),
                new SkillDefinition("base.proxy", "Lire un journal de proxy", "Fondamentaux", MissionSide.Defense),
                new SkillDefinition("base.correlate", "Corréler plusieurs journaux", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK T1567.002 : attack.mitre.org/techniques/T1567/002",
                "CNIL, « Les violations de données personnelles »",
                "Blue Team Labs Online, enquêtes sur journaux de proxy"
            },
            "Le Miroir : revois la fuite morceau par morceau.")
        {
            KillChain = new[]
            {
                new KillChainPhase("leak", "Fuite en cours", 0, "Les archives partaient par morceaux de 50 Mo."),
                new KillChainPhase("sources", "Sources exposées", 8 * 60, "Le dossier des sources confidentielles est parti."),
                new KillChainPhase("contacts", "Carnet d'adresses", 16 * 60, "Les contacts de toute la rédaction ont suivi."),
                new KillChainPhase("publish", "Publication", 25 * 60, "Une partie des archives a été publiée en ligne.")
            },
            Anomaly = Signature,
            Chart = new AlertChartSpec(Proxy, "method=POST", "envois / heure", 18, 60,
                "Le graphique compte les envois (POST) par heure, de 18 h à 6 h. La nuit, la rédaction dort."),
            QuietAlerts = new[] { ("INFO", "Mise à jour du CMS terminée · close"), ("BAS", "Licence du logiciel de montage expire bientôt · assignée") },
            ActionsTitle = "Proxy et EDR",
            LiveStart = 4 * 3600 + 30 * 60,
            Reconstruction = Reconstruct(scenario)
        };
    }

    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario)
    {
        var f = scenario.Facts;
        var log = Lines(scenario, Proxy);
        var leak = log.Where(l => l.Contains("host=" + f["destination"] + " ", StringComparison.Ordinal)).ToArray();
        var normal = log.Where(l => l.Contains("cms.mwangaza.org path=/medias", StringComparison.Ordinal)).Take(2).ToArray();
        return new[]
        {
            new ReplayStep("journée", "Une rédaction qui travaille", "Des photos lourdes partent vers le CMS : c'est le métier.",
                "—", normal, "Connais les gros envois légitimes : sinon chaque photo devient une alerte.", TimelineActor.Systeme),
            new ReplayStep(f["start"], "Le premier morceau", $"Le poste {f["machine"]} envoie 50 Mo vers {f["destination"]}, un site de partage public.",
                "T1567.002 Exfiltration to Cloud Storage", leak.Take(1).ToArray(),
                "Destination inconnue + heure de nuit + gros volume : trois signaux sur une ligne.", TimelineActor.Attaquant),
            new ReplayStep(f["start"] + " →", "Toujours la même taille", "Les morceaux font tous exactement 50 Mo, à quelques secondes d'intervalle.",
                "T1030 Data Transfer Size Limits", leak.Skip(1).Take(3).ToArray(),
                "Des tailles identiques et régulières trahissent un programme, pas une personne.", TimelineActor.Attaquant),
            new ReplayStep(f["start"] + " →", $"{f["uploads"]} envois", $"Au total, environ {f["volume"]} Mo quittent la rédaction.",
                "Volume", leak.Skip(leak.Length - 2).ToArray(), "Additionne bytes_out par poste et par heure : c'est la règle qui a sonné.", TimelineActor.Attaquant),
            new ReplayStep("—", "Ce que la fuite signifie", "Les archives contiennent l'identité de sources. Une fuite d'octets devient un risque pour des personnes.",
                "Impact", leak.Take(1).ToArray(), "Dans le rapport, décris l'impact humain, pas seulement technique.", TimelineActor.Systeme),
            new ReplayStep("+", "Le SOC intervient",
                $"Tu bloques {f["destination"]}, l'envoi bascule vers {f["relay"]}, tu le bloques et isoles {f["machine"]}.", "Confinement",
                new[]
                {
                    $"mwangaza-proxy squid[901]: src={f["machine"]} method=POST host={f["destination"]} status=403 action=BLOCKED",
                    $"mwangaza-proxy squid[907]: src={f["machine"]} method=POST host={f["relay"]} path=/api/upload bytes_out=52428800 status=200",
                    $"{f["machine"]} EDR: network isolation active (console GHOST only)"
                },
                "Bloquer une destination ne suffit pas : le programme sur le poste en essaiera une autre. Isole la source.", TimelineActor.Defense)
        };
    }
}
