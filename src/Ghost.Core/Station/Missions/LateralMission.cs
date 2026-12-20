using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station.Missions;

/// <summary>
/// OP-06 "Domaine": an administrator account hops from a reception workstation to server after server in a Windows
/// domain. The operator reads the security events (4624, 7045, 4769): source workstation, account, reach, service.
/// </summary>
public sealed class LateralMission : IMissionDefinition
{
    public static readonly LateralMission Instance = new();

    public string Id => "OP-06";
    public string Code => "OP-06";
    public string Title => "Domaine";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Un compte administrateur saute de serveur en serveur depuis le poste de l'accueil. Arrête la propagation.";
    public IReadOnlyList<string> Requires => new[] { "OP-05" };

    private const string Log = "/var/log/windows/security.log";
    private static readonly string[] People = { "kabila", "mukendi", "ilunga", "tshala", "kasongo", "mbuyi", "ngoy", "kalala", "banza", "mwamba" };
    private static readonly string[] Servers = { "SRV-FIN01", "SRV-RH01", "SRV-FICHIERS", "SRV-SAUVEGARDE", "SRV-SQL02", "SRV-PORTAIL", "SRV-COMPTA", "SRV-IMPR" };
    private static readonly string[] Pcs = { "PC-ACCUEIL-07", "PC-ACCUEIL-02", "PC-QUAI-11", "PC-DOUANE-04", "PC-COMPTA-09", "PC-RH-03", "PC-DIR-01", "PC-LOGI-15" };
    private static readonly string[] ServiceNames = { "WinUpdHelper", "SysMonAgent2", "NetCfgSvc", "PrintSpoolX" };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var people = random.Shuffle(People);
        var pcs = random.Shuffle(Pcs);
        var source = pcs[0];
        var second = pcs[1];
        var admin = "adm." + people[0];
        var service = random.Pick(ServiceNames);
        var ip = pcs.ToDictionary(p => p, _ => "10.60.4." + N(random.Next(10, 99)));
        var targets = random.Shuffle(Servers).Take(random.Next(4, 7)).ToArray();

        var events = new List<(int, string)>();
        string Ev(string computer, string body) => $"{computer} {body}";
        // A normal day: people open their sessions, file servers see Kerberos network logons, the real admin works from PC-DIR-01.
        foreach (var (person, i) in people.Skip(1).Select((p, i) => (p, i)))
        {
            var pc = pcs[i % (pcs.Count - 2) + 2];
            var at = 7 * 3600 + random.Next(0, 3600);
            events.Add((at, Ev(pc, $"EventID=4624 LogonType=2 TargetUser={person} SourceIp=- SourceHost={pc} Auth=Kerberos")));
            for (int k = 0, n = random.Next(1, 4); k < n; k++)
                events.Add((at + random.Next(300, 9 * 3600), Ev(random.Pick(Servers), $"EventID=4624 LogonType=3 TargetUser={person} SourceIp={ip[pc]} SourceHost={pc} Auth=Kerberos")));
        }
        for (var k = 0; k < 4; k++)
            events.Add((9 * 3600 + random.Next(0, 7 * 3600), Ev(random.Pick(Servers), $"EventID=4624 LogonType=3 TargetUser={admin} SourceIp=10.60.4.200 SourceHost=PC-ADMIN Auth=Kerberos")));
        events.Add((14 * 3600 + random.Next(0, 3600), Ev("SRV-SAUVEGARDE", "EventID=7045 ServiceName=SauvegardeNuit ImagePath=C:\\Program Files\\Sauvegarde\\agent.exe Account=LocalSystem")));

        // The hop: NTLM network logons with the admin account, from a reception PC, then a new service on each server.
        var start = 21 * 3600 + random.Next(0, 3600);
        var t = start;
        foreach (var server in targets)
        {
            t += random.Next(40, 150);
            events.Add((t, Ev(server, $"EventID=4624 LogonType=3 TargetUser={admin} SourceIp={ip[source]} SourceHost={source} Auth=NTLM")));
            events.Add((t + 1, Ev(server, $"EventID=4672 TargetUser={admin} Privileges=SeDebugPrivilege,SeBackupPrivilege")));
            events.Add((t + random.Next(3, 9), Ev(server, $"EventID=7045 ServiceName={service} ImagePath=C:\\Windows\\Temp\\{service.ToLowerInvariant()}.exe Account=LocalSystem")));
        }
        // NULL: a ticket request for a service that does not exist, at 03:33:33.
        events.Add((3 * 3600 + 33 * 60 + 33, Ev("DC01", $"EventID=4769 TargetUser=- ServiceName={Signature} Status=0x7 SourceIp=10.60.4.33")));

        string Line(int s, string l) => $"2026-12-19T{Clock(s)}Z {l}";
        var files = new[]
        {
            Brief("OPÉRATION DOMAINE\n" +
                  "Tanganyika Port : l'antivirus d'un serveur signale un service inconnu ce soir (19 déc.). D'autres serveurs suivent.\n" +
                  $"Les événements de sécurité Windows de tout le domaine sont regroupés dans {Log}.\n" +
                  "Trouve d'où part la propagation, avec quel compte, jusqu'où elle est allée et ce qu'elle installe.\n" +
                  "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve."),
            Notes("4624 = ouverture de session (LogonType=2 au clavier, 3 par le réseau). 4672 = session avec privilèges d'administration.\n" +
                  "7045 = nouveau service installé. 4769 = demande de ticket Kerberos.\n" +
                  $"Le domaine utilise Kerberos ; NTLM est un reste du passé. L'administrateur travaille depuis PC-ADMIN (10.60.4.200).\n" +
                  "Champs : 1 date, 2 machine qui écrit l'événement, 3 type d'événement, puis les détails."),
            MissionKit.Log(Log, MissionKit.Log(events, Line)),
            Host("soc-collecteur")
        };

        var objectives = new[]
        {
            new OperationObjective("1", "De quel poste partent les connexions suspectes ?", source, false, new[]
            {
                "Rappel : une ouverture de session réseau (LogonType=3) indique le poste d'origine (SourceHost).",
                "Piste : dans un domaine Kerberos, les sessions NTLM détonnent. Garde-les et compte les postes d'origine.",
                $"Démonstration : grep NTLM {Log} | cut -d ' ' -f 7 | sort | uniq -c | sort -rn"
            }),
            new OperationObjective("2", "Quel compte est utilisé ?", admin, false, new[]
            {
                "Rappel : TargetUser est le compte qui ouvre la session.",
                "Piste : affiche les sessions qui partent du poste trouvé.",
                $"Démonstration : grep <poste> {Log} | head -n 3"
            }),
            new OperationObjective("3", "Combien de serveurs différents a-t-il atteints ?", N(targets.Length), true, new[]
            {
                "Rappel : le deuxième champ est la machine qui a reçu la session.",
                "Piste : garde les 4624 du poste source, extrais le deuxième champ, retire les doublons, compte.",
                $"Démonstration : grep <poste> {Log} | grep 4624 | cut -d ' ' -f 2 | sort -u | wc -l"
            }),
            new OperationObjective("4", "Quel service a-t-il installé sur ces serveurs ?", service, false, new[]
            {
                "Rappel : l'installation d'un service écrit un événement 7045.",
                "Piste : liste les 7045 et compare avec le seul service légitime de la journée.",
                $"Démonstration : grep 7045 {Log}"
            })
        };

        var first = events.Where(e => e.Item2.Contains("Auth=NTLM", StringComparison.Ordinal)).OrderBy(e => e.Item1).First();
        var install = events.Where(e => e.Item2.Contains("ServiceName=" + service, StringComparison.Ordinal)).OrderBy(e => e.Item1).First();
        return new OperationScenario("OP-06", "Domaine",
            "Propagation dans un domaine Windows fictif. Lis les événements de sécurité.",
            new[] { "T1021.002 Remote Services: SMB/Windows Admin Shares", "T1569.002 System Services: Service Execution", "T1078.002 Valid Accounts: Domain Accounts" },
            files, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = Line(first.Item1, first.Item2),
                ["2"] = Line(first.Item1, first.Item2),
                ["3"] = $"{N(targets.Length)} serveurs : {string.Join(", ", targets)}",
                ["4"] = Line(install.Item1, install.Item2)
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["source"] = source,
                ["second"] = second,
                ["admin"] = admin,
                ["service"] = service,
                ["targets"] = string.Join(' ', targets),
                ["count"] = N(targets.Length),
                ["start"] = Clock(first.Item1),
                ["install"] = Clock(install.Item1),
                ["pcs"] = string.Join(' ', pcs.Skip(2)),
                ["people"] = string.Join(' ', people.Skip(1)),
                ["second_ip"] = ip[second],
                ["anomaly"] = Signature
            }
        };
    }

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = Generate(seed);
        var f = scenario.Facts;
        string source = f["source"], second = f["second"], admin = f["admin"], service = f["service"];
        var wrongHosts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["PC-ADMIN"] = "c'est le poste du vrai administrateur : ses sessions sont en Kerberos, aux heures de bureau.",
            ["DC01"] = "isoler le contrôleur de domaine arrêterait toute l'entreprise."
        };
        Wrong(wrongHosts, Servers, "c'est une destination, pas la source. L'isoler couperait la production sans arrêter la propagation.");
        Wrong(wrongHosts, f["pcs"].Split(' '), "ce poste n'a ouvert que des sessions Kerberos normales.");
        var wrongSecond = new Dictionary<string, string>(wrongHosts, StringComparer.OrdinalIgnoreCase)
        {
            [source] = "déjà isolé. Regarde le journal en direct : d'où viennent les nouvelles sessions ?"
        };
        var wrongAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Administrateur"] = "ce compte n'apparaît pas dans la propagation."
        };
        Wrong(wrongAccounts, f["people"].Split(' '), "ce compte ne s'est connecté que depuis son poste, en Kerberos.");

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("CRITIQUE", $"Service inconnu « {service} » installé sur plusieurs serveurs", "SIEM GHOST · règle WIN-7045-NEW", f["install"],
                "Un même service, jamais vu, apparaît sur plusieurs serveurs en quelques minutes, juste après des sessions administrateur en NTLM."),
            "Tanganyika Port",
            "Tanganyika Port, partenaire de GHOST, nous mandate pour identifier l'origine de la propagation dans son domaine Windows " +
            "et l'arrêter avant qu'elle n'atteigne les sauvegardes.",
            new[]
            {
                "Autorisé : lire les événements de sécurité de tout le domaine (lecture seule).",
                "Autorisé : isoler un poste du réseau (EDR), désactiver un compte du domaine.",
                "Interdit : arrêter les serveurs de production, agir hors du domaine du client."
            },
            new[]
            {
                new TutorialStep("Lis d'abord le mandat.", "cat brief.txt", "Toujours le contexte avant les preuves.", new[] { "cat", "brief" }),
                new TutorialStep("Apprends les numéros d'événements.", "cat notes.txt", "4624, 4672, 7045, 4769 : quatre numéros, quatre histoires.", new[] { "cat", "notes" }),
                new TutorialStep("Regarde quelques événements.", $"head -n 5 {Log}", "Date, machine, numéro d'événement, puis les détails.", new[] { "head", "security.log" }),
                new TutorialStep("Isole les sessions NTLM.", $"grep NTLM {Log}",
                    "Le domaine parle Kerberos. NTLM ici, c'est quelqu'un qui réutilise un secret sans passer par le contrôleur.", new[] { "grep", "NTLM" }),
                new TutorialStep("Compte les postes d'origine.", $"grep NTLM {Log} | cut -d ' ' -f 7 | sort | uniq -c | sort -rn",
                    "Le 7e champ est SourceHost. Un poste de l'accueil qui ouvre des sessions administrateur : questions 1 et 2.", new[] { "NTLM", "uniq" }),
                new TutorialStep("Compte les serveurs atteints.", $"grep <poste> {Log} | grep 4624 | cut -d ' ' -f 2 | sort -u | wc -l",
                    "sort -u retire les doublons, wc -l compte. Question 3.", new[] { "sort -u", "wc" }),
                new TutorialStep("Liste les services installés.", $"grep 7045 {Log}",
                    "Un service légitime (sauvegarde) et un nom qui revient sur chaque serveur touché : question 4.", new[] { "grep", "7045" })
            },
            new[]
            {
                new MissionAction("isolate", "isolate", "Isoler le poste",
                    "L'EDR coupe le poste du réseau, sauf de la console de sécurité.",
                    source, false, wrongHosts,
                    "2026-12-19T{clock}Z " + source + " EDR: network isolation active (console GHOST only)",
                    $"{source} isolé. Il ne peut plus joindre aucun serveur.")
                { Placeholder = "nom du poste", Button = "Isoler" },
                new MissionAction("disable", "disable", "Désactiver le compte",
                    "Désactive le compte dans l'annuaire : plus aucune session ne s'ouvre avec.",
                    admin, false, wrongAccounts,
                    "2026-12-19T{clock}Z DC01 EventID=4725 TargetUser=" + admin + " (compte désactivé)",
                    $"Compte {admin} désactivé. Prévois un nouveau compte d'administration, distinct pour chaque usage.")
                { Placeholder = "compte" },
                new MissionAction("isolate-2", "isolate", "Isoler le second poste",
                    "La propagation repart d'un autre poste. Lis le journal en direct.",
                    second, false, wrongSecond,
                    "2026-12-19T{clock}Z " + second + " EDR: network isolation active (console GHOST only)",
                    $"{second} isolé à son tour. La propagation est arrêtée.")
                {
                    RevealedBy = "isolate",
                    Placeholder = "nom du poste",
                    Button = "Isoler",
                    Threat = "2026-12-19T{clock}Z SRV-SAUVEGARDE EventID=4625 LogonType=3 TargetUser=" + admin + " SourceIp=" + f["second_ip"] + " SourceHost=" + second + " Auth=NTLM",
                    Reaction = "MIRA : Le premier poste est coupé, mais des tentatives partent d'un autre poste vers les sauvegardes. Isole-le."
                }
            },
            "2026-12-19T{clock}Z SRV-FICHIERS EventID=4624 LogonType=3 TargetUser=" + admin + " SourceHost=" + source + " Auth=NTLM",
            new[]
            {
                new ReportChoice("tiering", "Séparer les comptes d'administration par niveau et interdire leur usage sur les postes utilisateurs.", true,
                    "Le secret de l'administrateur était présent sur un poste de l'accueil : c'est ce qui a permis la propagation."),
                new ReportChoice("ntlm", "Restreindre NTLM et alerter sur toute session administrateur en NTLM.", true,
                    "Dans ce domaine, NTLM était le signal le plus clair."),
                new ReportChoice("laps", "Donner à chaque machine un mot de passe administrateur local unique (LAPS).", true,
                    "Un même secret partout transforme un poste compromis en clé de tout le parc."),
                new ReportChoice("reimage", $"Réinstaller {source}, {second} et les serveurs où {service} a été installé, puis réinitialiser {admin}.", true,
                    "Chaque machine touchée a exécuté un programme inconnu en LocalSystem."),
                new ReportChoice("dc", "Éteindre le contrôleur de domaine jusqu'à nouvel ordre.", false, "Toute l'entreprise s'arrêterait et la propagation passe par les postes, pas par lui."),
                new ReportChoice("av", "Ajouter le nom du service à l'antivirus, cela suffit.", false, "L'attaquant changera de nom. La cause est le compte et le poste."),
                new ReportChoice("blame", "Sanctionner la personne de l'accueil.", false, "On ne sait pas encore comment le poste a été compromis. Et la sanction décourage de signaler."),
                new ReportChoice("purge", "Vider le journal de sécurité pour repartir de zéro.", false, "C'est la seule trace de la propagation.")
            },
            new[]
            {
                new ReportChoice("T1021.002", "T1021.002 Remote Services : SMB/Windows Admin Shares", true, "Des sessions réseau administrateur de serveur en serveur."),
                new ReportChoice("T1569.002", "T1569.002 System Services : Service Execution", true, $"Le service {service} installé sur chaque cible."),
                new ReportChoice("T1078.002", "T1078.002 Valid Accounts : Domain Accounts", true, $"Le vrai compte {admin}."),
                new ReportChoice("T1566", "T1566 Phishing", false, "Rien dans ces événements ne montre un e-mail : l'origine du poste compromis reste à établir.")
            },
            new[]
            {
                new TimelineEntry(f["start"], $"Première session NTLM de {admin} depuis {source}.", TimelineActor.Attaquant),
                new TimelineEntry(f["install"], $"Installation de {service} : le SIEM lève WIN-7045-NEW.", TimelineActor.Systeme),
                new TimelineEntry(f["install"], $"{f["count"]} serveurs atteints en quelques minutes.", TimelineActor.Attaquant),
                new TimelineEntry("+", $"Tu isoles {source}, désactives {admin}, puis isoles {second} quand la propagation repart.", TimelineActor.Defense)
            },
            new[]
            {
                $"grep NTLM {Log} | cut -d ' ' -f 7 | sort | uniq -c | sort -rn",
                $"grep 7045 {Log} | cut -d ' ' -f 4 | sort | uniq -c",
                $"grep <poste> {Log} | grep 4624 | cut -d ' ' -f 2 | sort -u",
                $"grep 4769 {Log}"
            },
            new[]
            {
                Mira("Tanganyika Port voit un service inconnu pousser sur ses serveurs. Ça se propage. Trouve la source.", MissionStage.Alerte),
                Echo("Une propagation laisse une trace sur chaque machine qu'elle touche. Assemble-les.", MissionStage.Contrat),
                Sam("Tout le domaine est dans security.log. Les numéros d'événements sont ta grammaire : relis notes.txt.", MissionStage.Enquete),
                Mira("Les sauvegardes sont la prochaine cible. Isole le poste source et coupe le compte, maintenant.", MissionStage.Action),
                Sam("Propagation arrêtée. Le rapport doit expliquer pourquoi un compte admin traînait sur un poste de l'accueil.", MissionStage.Rapport),
                Echo("Le Miroir garde ce saut de machine en machine. Rejoue-le : chaque saut a laissé trois événements.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.T1021", "Repérer un mouvement latéral", "Mouvement latéral", MissionSide.Defense),
                new SkillDefinition("def.T1569", "Repérer un service malveillant", "Exécution", MissionSide.Defense),
                new SkillDefinition("base.wineventlog", "Lire les événements Windows", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK T1021.002 : attack.mitre.org/techniques/T1021/002",
                "ANSSI, « Recommandations relatives à l'administration sécurisée des SI »",
                "CyberDefenders, labs d'analyse d'événements Windows"
            },
            "Le Miroir : suis la propagation, serveur après serveur.")
        {
            KillChain = new[]
            {
                new KillChainPhase("lateral", "Propagation", 0, $"{admin} ouvrait des sessions sur les serveurs."),
                new KillChainPhase("dc", "Contrôleur de domaine", 8 * 60, "Il a atteint le contrôleur de domaine."),
                new KillChainPhase("backup", "Sauvegardes supprimées", 16 * 60, "Il a supprimé les sauvegardes."),
                new KillChainPhase("ransom", "Rançongiciel", 25 * 60, "Il a chiffré les serveurs du port.")
            },
            Anomaly = Signature,
            Chart = new AlertChartSpec(Log, "Auth=NTLM", "sessions NTLM / heure", 12, 60,
                "Le graphique compte les sessions NTLM par heure. Dans ce domaine, il devrait rester à zéro."),
            QuietAlerts = new[] { ("INFO", "Correctifs mensuels déployés sur 120 postes · close"), ("BAS", "Compte de test inactif depuis 90 jours · assignée") },
            ActionsTitle = "EDR et annuaire",
            LiveStart = 22 * 3600,
            Reconstruction = Reconstruct(scenario)
        };
    }

    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario)
    {
        var f = scenario.Facts;
        var log = Lines(scenario, Log);
        var hops = log.Where(l => l.Contains("SourceHost=" + f["source"], StringComparison.Ordinal)).ToArray();
        var privs = log.Where(l => l.Contains("4672", StringComparison.Ordinal)).ToArray();
        var services = log.Where(l => l.Contains("ServiceName=" + f["service"], StringComparison.Ordinal)).ToArray();
        var normal = log.Where(l => l.Contains("Auth=Kerberos", StringComparison.Ordinal)).Take(2)
            .Concat(log.Where(l => l.Contains("SauvegardeNuit", StringComparison.Ordinal))).ToArray();
        return new[]
        {
            new ReplayStep("journée", "Un domaine Kerberos ordinaire",
                "Les employés ouvrent leur session, les serveurs de fichiers voient des sessions réseau en Kerberos, une sauvegarde s'installe comme prévu.",
                "—", normal, "La référence : Kerberos partout, l'administrateur depuis PC-ADMIN.", TimelineActor.Systeme),
            new ReplayStep(f["start"], "Une session qui détonne",
                $"{f["admin"]} ouvre une session réseau depuis {f["source"]}, un poste de l'accueil, en NTLM.",
                "T1078.002 Domain Accounts", hops.Take(1).ToArray(),
                "Compte administrateur + poste utilisateur + NTLM : trois anomalies sur une ligne.", TimelineActor.Attaquant),
            new ReplayStep(f["start"] + " →", "De serveur en serveur",
                $"Le même schéma se répète sur {f["count"]} serveurs, à une ou deux minutes d'intervalle.",
                "T1021.002 SMB/Admin Shares", hops.Skip(1).Take(3).ToArray(),
                "Compte les destinations d'une même source : grep <poste> | cut -d ' ' -f 2 | sort -u.", TimelineActor.Attaquant),
            new ReplayStep(f["start"] + " →", "Avec les pleins pouvoirs", "Chaque session obtient les privilèges d'administration.",
                "Privilèges", privs.Take(2).ToArray(), "Un 4672 juste après un 4624 suspect confirme une session administrateur.", TimelineActor.Attaquant),
            new ReplayStep(f["install"], "Un service sur chaque serveur", $"{f["service"]} est installé et lancé en LocalSystem sur chaque cible.",
                "T1569.002 Service Execution", services.Take(3).ToArray(),
                "Un même nouveau service sur plusieurs serveurs en peu de temps : alerte immédiate (7045).", TimelineActor.Attaquant),
            new ReplayStep("+", "Le SOC intervient",
                $"Tu isoles {f["source"]}, désactives {f["admin"]} ; la propagation repart de {f["second"]}, tu l'isoles aussi.", "Confinement",
                new[]
                {
                    $"{f["source"]} EDR: network isolation active (console GHOST only)",
                    $"SRV-SAUVEGARDE EventID=4625 LogonType=3 TargetUser={f["admin"]} SourceHost={f["second"]} Auth=NTLM",
                    $"{f["second"]} EDR: network isolation active (console GHOST only)"
                },
                "Une propagation a souvent plusieurs têtes : surveille les échecs (4625) après le premier confinement.", TimelineActor.Defense)
        };
    }
}
