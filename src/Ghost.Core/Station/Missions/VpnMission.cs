using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station.Missions;

/// <summary>
/// OP-04 "Pont": a VPN without multi-factor authentication lets an outsider in with a valid password.
/// The operator spots the session from an unexpected country, follows its internal address to the file server
/// and measures what it read.
/// </summary>
public sealed class VpnMission : IMissionDefinition
{
    public static readonly VpnMission Instance = new();

    public string Id => "OP-04";
    public string Code => "OP-04";
    public string Title => "Pont";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Une connexion VPN en pleine nuit, depuis l'autre bout du monde, avec un vrai mot de passe. Suis-la jusqu'aux fichiers.";
    public IReadOnlyList<string> Requires => new[] { "OP-03" };

    private const string VpnLog = "/var/log/vpn.log";
    private const string FileLog = "/var/log/fileserver.log";
    private static readonly string[] Staff = { "kofi", "aline", "bruno", "esther", "fiston", "grace", "herve", "jules", "lydia", "moise", "nora", "patrick" };
    private static readonly (string Code, string Name)[] Countries = { ("RO", "Roumanie"), ("BR", "Brésil"), ("VN", "Viêt Nam"), ("NL", "Pays-Bas"), ("CA", "Canada") };
    private static readonly string[] Shares = { "finance", "rh", "logistique", "direction" };
    private static readonly string[] Documents = { "factures", "contrats", "salaires", "fournisseurs", "devis", "bilan", "budget", "clients" };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var staff = random.Shuffle(Staff);
        var victim = staff[0];
        var second = staff[1];
        var (country, countryName) = random.Pick(Countries);
        var taken = new HashSet<string>();
        var homes = staff.ToDictionary(u => u, _ => Address(random, taken));
        var attacker = Address(random, taken);
        var internals = random.Shuffle(Enumerable.Range(100, 100)).Select(n => "10.50.8." + N(n)).ToArray();
        var next = 0;
        var sessionNo = random.Next(4000, 6000);

        var vpn = new List<(int, string)>();
        var files = new List<(int, string)>();
        string Doc() => $"/{random.Pick(Shares)}/2026/{random.Pick(Documents)}-{N(random.Next(1, 12))}.pdf";

        // Evening sessions from home (Kinshasa), and a few daytime reads on the file server.
        foreach (var user in staff.Skip(2).Concat(new[] { victim, victim }))
        {
            var start = 18 * 3600 + random.Next(0, 5 * 3600);
            var ip = internals[next++];
            var session = "S-" + N(sessionNo++);
            vpn.Add((start, $"user={user} src={homes[user]} country=CD auth=password mfa=none result=success assigned={ip} session={session}"));
            vpn.Add((start + random.Next(600, 5400), $"user={user} session={session} country=CD disconnected"));
            for (int i = 0, n = random.Next(0, 4); i < n; i++)
                files.Add((start + random.Next(60, 600), $"user={user} src={ip} action=read file={Doc()}"));
        }
        for (var i = 0; i < 30; i++)
        {
            var user = random.Pick(staff);
            files.Add((8 * 3600 + random.Next(0, 9 * 3600), $"user={user} src=10.50.1.{N(random.Next(20, 90))} action=read file={Doc()}"));
        }

        // The outsider: right password at the first try, no second factor asked.
        var breach = 24 * 3600 + 2 * 3600 + random.Next(0, 2400);
        var internal1 = internals[next++];
        var stolen = "S-" + N(sessionNo++);
        vpn.Add((breach, $"user={victim} src={attacker} country={country} auth=password mfa=none result=success assigned={internal1} session={stolen}"));
        var reads = random.Next(22, 46);
        var t = breach + random.Next(60, 180);
        for (var i = 0; i < reads; i++)
        {
            t += random.Next(2, 9);
            files.Add((t, $"user={victim} src={internal1} action=read file=/finance/2026/{random.Pick(Documents)}-{N(i + 1)}.pdf"));
        }
        // NULL: a session opened and closed in the same second, the night before, by an account that does not exist.
        vpn.Add((3 * 3600 + 33 * 60 + 33, $"user={Signature} src=203.0.113.33 country=CD auth=password mfa=none result=success assigned=10.50.8.33 session=S-3333"));
        vpn.Add((3 * 3600 + 33 * 60 + 33, $"user={Signature} session=S-3333 country=CD disconnected"));

        string Day(int s) => s >= 86400 ? "Dec 19" : s >= 0 ? "Dec 18" : "Dec 17";
        string VpnLine(int s, string l) => $"{Day(s)} {Clock(s)} ndovu-vpn openvpn[{N(2200 + ((s % 509) + 509) % 509)}]: {l}";
        string FileLine(int s, string l) => $"{Day(s)} {Clock(s)} ndovu-fs smbd[{N(700 + ((s % 211) + 211) % 211)}]: {l}";

        var scenarioFiles = new[]
        {
            Brief("OPÉRATION PONT\n" +
                  "Ndovu Logistique (Kinshasa) a reçu une alerte : accès massif au partage finance cette nuit (19 déc.).\n" +
                  $"Les connexions VPN sont dans {VpnLog}, les lectures du serveur de fichiers dans {FileLog}.\n" +
                  "Trouve la session en cause, d'où elle venait, et ce qu'elle a lu.\n" +
                  "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve."),
            Notes("Tout le personnel travaille depuis la RDC (country=CD). Personne n'est en déplacement cette semaine.\n" +
                  "Le VPN donne à chaque session une adresse interne (assigned=10.50.8.x). C'est cette adresse que voit le serveur de fichiers.\n" +
                  "Le VPN ne demande qu'un mot de passe (mfa=none) : le projet MFA est prévu « pour l'an prochain »."),
            Log(VpnLog, MissionKit.Log(vpn, VpnLine)),
            Log(FileLog, MissionKit.Log(files, FileLine)),
            Host("ndovu-vpn")
        };

        var objectives = new[]
        {
            new OperationObjective("1", "Quel compte a été utilisé depuis l'étranger ?", victim, false, new[]
            {
                "Rappel : chaque connexion VPN indique le pays d'origine (country=).",
                "Piste : écarte les connexions depuis la RDC (grep -v), puis garde celles qui ont réussi.",
                $"Démonstration : grep -v country=CD {VpnLog} | grep success"
            }),
            new OperationObjective("2", "Depuis quel pays (code à deux lettres) ?", country, false, new[]
            {
                "Rappel : le code pays suit country= sur la ligne de connexion.",
                "Piste : c'est la même ligne que pour la question 1.",
                $"Démonstration : grep -v country=CD {VpnLog} | grep success"
            }),
            new OperationObjective("3", "Quelle adresse interne le VPN a-t-il donnée à cette session ?", internal1, true, new[]
            {
                "Rappel : assigned= donne l'adresse interne de la session.",
                "Piste : c'est encore la même ligne : lis le champ assigned.",
                $"Démonstration : grep -v country=CD {VpnLog} | grep -oE 'assigned=[0-9.]+'"
            }),
            new OperationObjective("4", "Combien de fichiers cette session a-t-elle lus ?", N(reads), true, new[]
            {
                "Rappel : le serveur de fichiers voit l'adresse interne, pas le compte seul. Le même compte a aussi travaillé normalement.",
                "Piste : filtre fileserver.log sur l'adresse interne de la session, puis compte.",
                $"Démonstration : grep <adresse-interne> {FileLog} | grep -c read"
            })
        };

        var line = vpn.First(e => e.Item2.Contains(stolen, StringComparison.Ordinal));
        return new OperationScenario("OP-04", "Pont",
            "Connexion VPN suspecte chez un logisticien fictif. Corrèle le VPN et le serveur de fichiers.",
            new[] { "T1133 External Remote Services", "T1078 Valid Accounts", "T1039 Data from Network Shared Drive" }, scenarioFiles, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = VpnLine(line.Item1, line.Item2),
                ["2"] = VpnLine(line.Item1, line.Item2),
                ["3"] = VpnLine(line.Item1, line.Item2),
                ["4"] = $"{N(reads)} lectures depuis {internal1} dans fileserver.log"
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["victim"] = victim,
                ["second"] = second,
                ["attacker"] = attacker,
                ["country"] = country,
                ["country_name"] = countryName,
                ["internal"] = internal1,
                ["session"] = stolen,
                ["reads"] = N(reads),
                ["breach"] = Clock(breach),
                ["first_read"] = Clock(files.Where(e => e.Item2.Contains("src=" + internal1 + " ", StringComparison.Ordinal)).Min(e => e.Item1)),
                ["staff"] = string.Join(' ', staff.Skip(2)),
                ["sessions"] = string.Join(' ', vpn.Where(e => e.Item2.Contains("result=success", StringComparison.Ordinal) && !e.Item2.Contains(stolen, StringComparison.Ordinal) && !e.Item2.Contains("S-3333", StringComparison.Ordinal))
                    .Select(e => e.Item2[(e.Item2.IndexOf("session=", StringComparison.Ordinal) + 8)..])),
                ["anomaly"] = Signature
            }
        };
    }

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = Generate(seed);
        var f = scenario.Facts;
        string victim = f["victim"], second = f["second"], session = f["session"], attacker = f["attacker"];

        var wrongAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [Signature] = "ce compte n'existe pas dans l'annuaire. Étrange, mais ce n'est pas la session de cette nuit."
        };
        Wrong(wrongAccounts, f["staff"].Split(' '), "ce compte ne s'est connecté que depuis la RDC, à des heures normales.");
        var wrongSecond = new Dictionary<string, string>(wrongAccounts, StringComparer.OrdinalIgnoreCase)
        {
            [victim] = "déjà verrouillé. Regarde le journal en direct : un autre compte se connecte."
        };
        var wrongSessions = new Dictionary<string, string>(StringComparer.Ordinal) { ["S-3333"] = "cette session s'est fermée la nuit dernière, une seconde après son ouverture." };
        Wrong(wrongSessions, f["sessions"].Split(' '), "c'est une session légitime depuis la RDC, déjà terminée ou sans lien.");

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("CRITIQUE", "Lectures massives sur le partage finance en pleine nuit", "SIEM GHOST · règle FS-NIGHT-READ", f["first_read"],
                "Des dizaines de fichiers lus en quelques minutes sur \\\\ndovu-fs\\finance, à une heure où personne ne travaille."),
            "Ndovu Logistique",
            "Ndovu Logistique, partenaire de GHOST, nous mandate pour identifier la session à l'origine des lectures nocturnes, " +
            "mesurer ce qui a été consulté et couper l'accès.",
            new[]
            {
                "Autorisé : lire les journaux du VPN et du serveur de fichiers (lecture seule).",
                "Autorisé : couper une session VPN, verrouiller un compte de l'annuaire.",
                "Interdit : toute action sur l'adresse d'origine de la connexion ou ses services."
            },
            new[]
            {
                new TutorialStep("Lis d'abord le mandat.", "cat brief.txt", "Toujours le contexte avant les preuves.", new[] { "cat", "brief" }),
                new TutorialStep("Lis ce qui est normal chez ce client.", "cat notes.txt",
                    "Tout le monde se connecte depuis la RDC : c'est la référence. Ce qui s'en écarte devient suspect.", new[] { "cat", "notes" }),
                new TutorialStep("Regarde quelques connexions VPN.", $"head -n 4 {VpnLog}",
                    "Compte, adresse publique, pays, méthode, MFA, résultat, adresse interne, numéro de session.", new[] { "head", "vpn.log" }),
                new TutorialStep("Écarte tout ce qui vient de la RDC.", $"grep -v country=CD {VpnLog}",
                    "grep -v garde les lignes qui NE contiennent PAS le motif. Il reste ce qui sort de l'ordinaire : questions 1, 2 et 3.",
                    new[] { "-v", "country" }),
                new TutorialStep("Passe au serveur de fichiers.", $"head -n 4 {FileLog}",
                    "Le serveur de fichiers voit l'adresse interne (src=10.50.8.x), pas l'adresse publique.", new[] { "head", "fileserver" }),
                new TutorialStep("Suis l'adresse interne de la session.", $"grep <adresse-interne> {FileLog} | head -n 5",
                    "Remplace <adresse-interne> par ta réponse 3. Toutes ces lectures viennent de la session suspecte.", new[] { "grep", "fileserver" }),
                new TutorialStep("Compte-les.", $"grep <adresse-interne> {FileLog} | grep -c read",
                    "Attention : le même compte a aussi lu des fichiers depuis la RDC. Filtrer par compte compterait trop. Question 4.",
                    new[] { "fileserver", "-c" })
            },
            new[]
            {
                new MissionAction("kill", "kill", "Couper la session VPN",
                    "Ferme immédiatement la session sur le concentrateur VPN.",
                    session, true, wrongSessions,
                    "Dec 19 {clock} ndovu-vpn openvpn[2210]: user=" + victim + " session=" + session + " killed by administrator",
                    $"Session {session} coupée. L'adresse {f["internal"]} n'a plus accès au réseau.")
                { Placeholder = "session (S-…)", Button = "Couper" },
                new MissionAction("disable", "disable", "Verrouiller le compte",
                    "Verrouille le compte dans l'annuaire : plus de connexion VPN possible avec ce mot de passe.",
                    victim, false, wrongAccounts,
                    "Dec 19 {clock} ndovu-vpn openvpn[2210]: user=" + victim + " src=" + attacker + " result=failure reason=account_locked",
                    $"Compte {victim} verrouillé. Il faudra lui remettre un mot de passe en main propre.")
                { Placeholder = "compte" },
                new MissionAction("disable-2", "disable", "Verrouiller le second compte",
                    "La même adresse revient avec un autre compte. Lis le journal en direct.",
                    second, false, wrongSecond,
                    "Dec 19 {clock} ndovu-vpn openvpn[2210]: user=" + second + " src=" + attacker + " result=failure reason=account_locked",
                    $"Compte {second} verrouillé. Les deux mots de passe en circulation sont neutralisés.")
                {
                    RevealedBy = "disable",
                    Placeholder = "compte",
                    Threat = "Dec 19 {clock} ndovu-vpn openvpn[2210]: user=" + second + " src=" + attacker + " country=" + f["country"] + " auth=password mfa=none result=success",
                    Reaction = "MIRA : Même adresse, même pays, autre compte. Ils ont plusieurs mots de passe. Verrouille celui-là aussi."
                }
            },
            "Dec 19 {clock} ndovu-fs smbd[733]: user=" + victim + " src=" + f["internal"] + " action=read file=/finance/2026/salaires-12.pdf",
            new[]
            {
                new ReportChoice("mfa", "Exiger l'authentification multifacteur sur le VPN, sans attendre l'an prochain.", true,
                    "Avec un second facteur, un mot de passe connu ne suffisait pas."),
                new ReportChoice("geo", "Alerter sur les connexions depuis un pays inhabituel ou des déplacements impossibles.", true,
                    "La session venait d'un pays où personne ne travaille : c'était détectable dès la connexion."),
                new ReportChoice("reset", $"Réinitialiser les mots de passe de {victim} et {second}, et chercher où ils ont fuité.", true,
                    "Deux mots de passe valides en main d'un inconnu : ils viennent d'une fuite ou d'un vol plus ancien."),
                new ReportChoice("least", "Limiter le partage finance aux seules personnes qui en ont besoin.", true,
                    "Le compte détourné n'aurait pas dû pouvoir lire les salaires et les contrats."),
                new ReportChoice("shutdown", "Fermer le VPN définitivement.", false, "Le personnel en a besoin : il faut le sécuriser, pas le supprimer."),
                new ReportChoice("geoonly", "Bloquer seulement le pays d'origine, cela suffit.", false,
                    "L'attaquant changera de pays en une minute. La vraie faiblesse est l'absence de second facteur."),
                new ReportChoice("blame", $"Sanctionner {victim} pour avoir perdu son mot de passe.", false,
                    "On ne sait pas comment il a fuité. Et la sanction décourage de signaler."),
                new ReportChoice("purge", "Supprimer les journaux de la nuit une fois l'incident clos.", false,
                    "Ils prouvent ce qui a été lu : ils servent à l'enquête et aux obligations de notification.")
            },
            new[]
            {
                new ReportChoice("T1133", "T1133 External Remote Services", true, "L'entrée s'est faite par le VPN, un service d'accès distant."),
                new ReportChoice("T1078", "T1078 Valid Accounts", true, "Un vrai compte et son vrai mot de passe, sans second facteur."),
                new ReportChoice("T1039", "T1039 Data from Network Shared Drive", true, "Des dizaines de fichiers lus sur le partage finance."),
                new ReportChoice("T1110.001", "T1110.001 Password Guessing", false, "Aucune rafale d'échecs : le mot de passe était déjà connu.")
            },
            new[]
            {
                new TimelineEntry(f["breach"], $"Connexion VPN au compte {victim} depuis {f["country_name"]} ({attacker}), sans second facteur.", TimelineActor.Attaquant),
                new TimelineEntry(f["first_read"], $"Début des lectures sur le partage finance depuis {f["internal"]} : {f["reads"]} fichiers.", TimelineActor.Attaquant),
                new TimelineEntry(f["first_read"], "Le SIEM lève l'alerte FS-NIGHT-READ.", TimelineActor.Systeme),
                new TimelineEntry("+", $"Tu coupes la session {session}, verrouilles {victim}, puis {second} quand l'attaquant revient avec.", TimelineActor.Defense)
            },
            new[]
            {
                $"grep -v country=CD {VpnLog}",
                $"grep <adresse-interne> {FileLog} | grep -c read",
                $"grep -oE 'country=[A-Z]+' {VpnLog} | sort | uniq -c",
                $"grep <compte> {FileLog} | cut -d ' ' -f 7 | sort | uniq -c"
            },
            new[]
            {
                Mira("Ndovu Logistique voit quelqu'un vider son partage finance en pleine nuit. Trouve d'où ça vient.", MissionStage.Alerte),
                Echo("Un mot de passe valide ne prouve pas que c'est la bonne personne. Le contexte, si.", MissionStage.Contrat),
                Sam("Deux journaux : le VPN dit qui entre et avec quelle adresse interne, le serveur de fichiers dit ce que cette adresse fait.", MissionStage.Enquete),
                Mira("La session est toujours ouverte. Coupe-la et verrouille le compte.", MissionStage.Action),
                Sam("Plus aucune session étrangère. Le rapport doit convaincre Ndovu d'activer le MFA maintenant.", MissionStage.Rapport),
                Echo("Le Miroir garde cette nuit : une connexion, une adresse interne, des dizaines de fichiers.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.T1133", "Repérer un accès distant anormal", "Accès initial", MissionSide.Defense),
                new SkillDefinition("def.T1078", "Repérer un compte valide détourné", "Accès initial", MissionSide.Defense),
                new SkillDefinition("base.correlate", "Corréler plusieurs journaux", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK T1133 : attack.mitre.org/techniques/T1133",
                "CISA, « Implementing Phishing-Resistant MFA »",
                "Blue Team Labs Online, enquêtes sur journaux d'accès distants"
            },
            "Le Miroir : suis la session pas à pas, du VPN au partage finance.")
        {
            KillChain = new[]
            {
                new KillChainPhase("access", "Accès VPN", 0, $"L'attaquant était sur le réseau avec le compte {victim}."),
                new KillChainPhase("collect", "Copie du partage", 8 * 60, "Il a copié tout le partage finance."),
                new KillChainPhase("discovery", "Recherche d'un compte admin", 16 * 60, "Il a cherché des identifiants d'administration dans les documents."),
                new KillChainPhase("impact", "Rançongiciel déposé", 25 * 60, "Il a déposé un rançongiciel sur le serveur de fichiers.")
            },
            Anomaly = Signature,
            Chart = new AlertChartSpec(FileLog, "action=read", "lectures de fichiers / heure", 18, 60,
                "Le graphique compte les lectures sur le serveur de fichiers, de 18 h à 6 h. La nuit devrait être calme."),
            QuietAlerts = new[] { ("INFO", "Sauvegarde nocturne terminée · close"), ("BAS", "Imprimante du 2e étage hors ligne · assignée") },
            ActionsTitle = "VPN et annuaire",
            Reconstruction = Reconstruct(scenario)
        };
    }

    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario)
    {
        var f = scenario.Facts;
        var vpn = Lines(scenario, VpnLog);
        var files = Lines(scenario, FileLog);
        var login = vpn.First(l => l.Contains(f["session"], StringComparison.Ordinal));
        var reads = files.Where(l => l.Contains("src=" + f["internal"] + " ", StringComparison.Ordinal)).ToArray();
        var normal = vpn.Where(l => l.Contains("country=CD", StringComparison.Ordinal) && !l.Contains(Signature, StringComparison.Ordinal)).Take(2).ToArray();
        var victimDay = files.Where(l => l.Contains("user=" + f["victim"] + " ", StringComparison.Ordinal) && !reads.Contains(l)).Take(1).ToArray();
        return new[]
        {
            new ReplayStep("18:00 →", "Les soirées normales", "Le personnel se connecte depuis la RDC, travaille un peu et se déconnecte.",
                "—", normal, "La référence : même pays, heures de bureau prolongées, quelques fichiers lus.", TimelineActor.Systeme),
            new ReplayStep(f["breach"], "Une connexion venue d'ailleurs",
                $"Le compte {f["victim"]} se connecte depuis {f["country_name"]}, en pleine nuit. Le VPN ne demande qu'un mot de passe : il passe.",
                "T1133 External Remote Services · T1078 Valid Accounts", new[] { login },
                "Pays inhabituel, heure inhabituelle, mfa=none : chaque champ de cette ligne est un signal.", TimelineActor.Attaquant),
            new ReplayStep(f["breach"], "Une adresse interne",
                $"Le VPN donne {f["internal"]} à la session. À partir d'ici, les autres serveurs ne voient plus que cette adresse.",
                "Pivot d'enquête", new[] { login },
                "Note toujours l'adresse interne d'une session suspecte : c'est elle qui la relie aux autres journaux.", TimelineActor.Attaquant),
            new ReplayStep(f["first_read"], "Le partage finance se vide",
                $"Depuis {f["internal"]}, {f["reads"]} fichiers sont lus en quelques minutes.",
                "T1039 Data from Network Shared Drive", reads.Take(4).ToArray(),
                "Des lectures en rafale, la nuit, sur un partage sensible : une règle par adresse et par heure le voit.", TimelineActor.Attaquant),
            new ReplayStep("—", "Le piège du compte",
                $"Le même compte {f["victim"]} a aussi lu des fichiers légitimement. Compter par compte mélangerait les deux.",
                "Méthode", victimDay.Concat(reads.Take(1)).ToArray(),
                "Filtre par adresse interne de la session, pas seulement par compte.", TimelineActor.Systeme),
            new ReplayStep("+", "Le SOC intervient",
                $"Tu coupes {f["session"]} et verrouilles {f["victim"]}. L'attaquant revient avec {f["second"]} : tu le verrouilles aussi.", "Confinement",
                new[]
                {
                    $"ndovu-vpn openvpn[2210]: user={f["victim"]} session={f["session"]} killed by administrator",
                    $"ndovu-vpn openvpn[2210]: user={f["second"]} src={f["attacker"]} country={f["country"]} auth=password mfa=none result=success",
                    $"ndovu-vpn openvpn[2210]: user={f["second"]} src={f["attacker"]} result=failure reason=account_locked"
                },
                "Un attaquant qui a un mot de passe en a souvent d'autres. Surveille son adresse après le premier verrouillage.", TimelineActor.Defense)
        };
    }
}
