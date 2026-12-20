using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station.Missions;

/// <summary>
/// OP-08 "Examen": a complete intrusion at Kivu Systems, from the phishing e-mail to the leak, across four logs.
/// No step-by-step tutorial: the operator chains everything learnt in OP-01 to OP-07. Passing it earns the Opérateur grade.
/// </summary>
public sealed class ExamMission : IMissionDefinition
{
    public static readonly ExamMission Instance = new();

    public string Id => "OP-08";
    public string Code => "OP-08";
    public string Title => "Examen";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Kivu Systems rappelle. Un incident complet, de l'e-mail à la fuite, sans pas à pas. Réussis-le pour devenir Opérateur.";
    public IReadOnlyList<string> Requires => new[] { "OP-07" };

    private const string Domain = "kivusystems.org";
    private const string Mail = "/var/log/mail.log";
    private const string Proxy = "/var/log/proxy.log";
    private const string Vpn = "/var/log/vpn.log";
    private const string Security = "/var/log/windows/security.log";
    private static readonly string[] Staff = { "mira", "sam", "noah", "lena", "tomas", "ines", "kofi", "yara", "jonas", "awa" };
    private static readonly string[] Senders = { "kivusystems-it.com", "kivu-systems.org", "kivusystems-support.net" };
    private static readonly string[] Links = { "kivu-sso.example", "portail-kivu.example", "kivu-login.example" };
    private static readonly string[] Drops = { "depot-anonyme.example", "transfert-libre.example", "stockage-gratuit.example" };
    private static readonly string[] Servers = { "SRV-DC01", "SRV-FICHIERS", "SRV-PAIE", "SRV-CLIENTS", "SRV-SAUVEGARDE", "SRV-WEB" };
    private static readonly (string Code, string Name)[] Countries = { ("RO", "Roumanie"), ("BR", "Brésil"), ("NL", "Pays-Bas") };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var staff = random.Shuffle(Staff);
        var victim = staff[0];
        var sender = random.Pick(Senders);
        var link = random.Pick(Links);
        var drop = random.Pick(Drops);
        var relay = random.Shuffle(Drops.Where(d => d != drop)).First();
        var (country, countryName) = random.Pick(Countries);
        var taken = new HashSet<string>();
        var attacker = Address(random, taken);
        var homes = staff.ToDictionary(u => u, _ => Address(random, taken));
        var desks = staff.ToDictionary(u => u, _ => "10.20.0." + N(random.Next(100, 200)));
        while (desks.Values.Distinct().Count() < desks.Count) desks[staff[random.Next(0, staff.Count)]] = "10.20.0." + N(random.Next(100, 200));
        var internalIp = "10.20.8." + N(random.Next(100, 200));
        var session = "S-" + N(random.Next(7000, 9000));
        var targets = random.Shuffle(Servers.Skip(1)).Take(random.Next(3, 5)).ToArray();

        var mail = new List<(int, string)>();
        var proxy = new List<(int, string)>();
        var vpn = new List<(int, string)>();
        var security = new List<(int, string)>();
        const int Day = 86400;

        // Day 1 (18 Dec): ordinary work.
        for (var i = 0; i < 24; i++)
            mail.Add((8 * 3600 + random.Next(0, 9 * 3600), $"from=<{random.Pick(staff)}@{Domain}> to=<{random.Pick(staff)}@{Domain}> status=delivered subject=\"Point projet\""));
        for (var i = 0; i < 36; i++)
        {
            var user = random.Pick(staff);
            proxy.Add((8 * 3600 + random.Next(0, 9 * 3600), $"user={user} src={desks[user]} method=GET host=intranet.{Domain} path=/ bytes_out={N(random.Next(300, 900))} status=200"));
        }
        foreach (var user in staff.Skip(1).Take(5))
            vpn.Add((19 * 3600 + random.Next(0, 3 * 3600), $"user={user} src={homes[user]} country=CD auth=password mfa=none result=success assigned=10.20.8.{N(random.Next(10, 99))} session=S-{N(random.Next(1000, 6999))}"));
        foreach (var user in staff.Skip(1))
            security.Add((8 * 3600 + random.Next(0, 9 * 3600), $"{random.Pick(Servers)} EventID=4624 LogonType=3 TargetUser={user} SourceIp={desks[user]} Auth=Kerberos"));

        // 1. Phishing (18 Dec, afternoon) and the password given away.
        var campaign = 14 * 3600 + random.Next(0, 3600);
        var recipients = staff.Take(random.Next(5, 8)).ToArray();
        var t = campaign;
        foreach (var user in recipients)
            mail.Add((t += random.Next(3, 10), $"from=<it@{sender}> to=<{user}@{Domain}> status=delivered subject=\"Expiration de votre mot de passe\""));
        var post = t + random.Next(400, 900);
        proxy.Add((post - 50, $"user={victim} src={desks[victim]} method=GET host={link} path=/sso bytes_out=410 status=200"));
        proxy.Add((post, $"user={victim} src={desks[victim]} method=POST host={link} path=/sso bytes_out=388 status=302"));

        // 2. VPN from abroad (19 Dec, night).
        var login = Day + 1 * 3600 + random.Next(0, 1800);
        vpn.Add((login, $"user={victim} src={attacker} country={country} auth=password mfa=none result=success assigned={internalIp} session={session}"));

        // 3. Lateral movement from the VPN address.
        t = login + random.Next(200, 500);
        foreach (var server in targets)
        {
            t += random.Next(60, 180);
            security.Add((t, $"{server} EventID=4624 LogonType=3 TargetUser={victim} SourceIp={internalIp} Auth=NTLM"));
        }

        // 4. The leak through the proxy, from the VPN address.
        var uploads = random.Next(16, 30);
        var leak = t + random.Next(300, 600);
        t = leak;
        for (var i = 0; i < uploads; i++)
            proxy.Add((t += random.Next(20, 40), $"user={victim} src={internalIp} method=POST host={drop} path=/up bytes_out=52428800 status=200"));

        string Date(int s) => s >= Day ? "Dec 19" : "Dec 18";
        string MailLine(int s, string l) => $"{Date(s)} {Clock(s)} kivu-mx postfix/smtp[{N(3000 + s % 401)}]: {l}";
        string ProxyLine(int s, string l) => $"{Date(s)} {Clock(s)} kivu-proxy squid[{N(800 + s % 97)}]: {l}";
        string VpnLine(int s, string l) => $"{Date(s)} {Clock(s)} kivu-vpn openvpn[{N(2000 + s % 307)}]: {l}";
        string SecLine(int s, string l) => $"2026-12-{(s >= Day ? "19" : "18")}T{Clock(s)}Z {l}";

        var eml = string.Join('\n',
            $"Return-Path: <it@{sender}>",
            $"Authentication-Results: kivu-mx; spf=pass smtp.mailfrom={sender}; dkim=none; dmarc=none",
            $"From: \"Support informatique Kivu\" <it@{sender}>",
            $"To: {recipients[^1]}@{Domain}",
            "Subject: Expiration de votre mot de passe",
            "",
            "Votre mot de passe expire aujourd'hui. Renouvelez-le ici : intranet.kivusystems.org/sso",
            $"(adresse réelle du lien : https://{link}/sso)", "");

        var files = new[]
        {
            Brief("OPÉRATION EXAMEN\n" +
                  "Kivu Systems rappelle GHOST : des données clients circulent sur un forum. Ils ne savent pas d'où.\n" +
                  $"Tu as tout : {Mail}, {Proxy}, {Vpn}, {Security}, et un e-mail signalé hier dans /var/mail/signalement.eml.\n" +
                  "Pas de pas à pas. Reconstitue l'intrusion de bout en bout, prouve chaque étape, puis contiens-la.\n" +
                  "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve.\n" +
                  $"Réf. dossier : {Signature}"),
            Notes($"Le domaine de Kivu est {Domain}. Personnel en RDC (country=CD). Domaine Windows en Kerberos.\n" +
                  "Le VPN attribue une adresse 10.20.8.x à chaque session : c'est elle que voient les serveurs et le proxy."),
            new OperationFile("/var/mail/signalement.eml", "system", "analysts", 416, eml),
            Log(Mail, MissionKit.Log(mail, MailLine)),
            Log(Proxy, MissionKit.Log(proxy, ProxyLine)),
            Log(Vpn, MissionKit.Log(vpn, VpnLine)),
            Log(Security, MissionKit.Log(security, SecLine)),
            Host("kivu-soc")
        };

        var objectives = new[]
        {
            new OperationObjective("1", "Quel domaine a envoyé l'e-mail piégé ?", sender, false, new[]
            {
                "Rappel : OP-02. L'expéditeur est dans l'en-tête From:.",
                $"Piste : compare avec {Domain}.",
                "Démonstration : grep From: /var/mail/signalement.eml"
            }),
            new OperationObjective("2", "Quel compte a donné son mot de passe ?", victim, false, new[]
            {
                "Rappel : OP-02. Un mot de passe envoyé, c'est un POST vers la fausse page.",
                "Piste : trouve le vrai lien dans l'e-mail, puis cherche-le dans le proxy.",
                $"Démonstration : grep <lien> {Proxy} | grep POST"
            }),
            new OperationObjective("3", "Depuis quelle adresse IP publique ce compte s'est-il connecté au VPN ?", attacker, true, new[]
            {
                "Rappel : OP-04. Le personnel se connecte depuis la RDC.",
                "Piste : garde les connexions de ce compte qui ne viennent pas de la RDC.",
                $"Démonstration : grep <compte> {Vpn} | grep -v country=CD"
            }),
            new OperationObjective("4", "Combien de serveurs la session VPN a-t-elle atteints ?", N(targets.Length), true, new[]
            {
                "Rappel : OP-06. Les serveurs voient l'adresse interne donnée par le VPN.",
                "Piste : prends l'adresse assigned= de la session, puis compte les serveurs distincts dans security.log.",
                $"Démonstration : grep <adresse-interne> {Security} | cut -d ' ' -f 2 | sort -u | wc -l"
            }),
            new OperationObjective("5", "Vers quel domaine les données sont-elles parties ?", drop, false, new[]
            {
                "Rappel : OP-07. Une fuite, ce sont des POST vers l'extérieur.",
                "Piste : compte les destinations des POST.",
                $"Démonstration : grep POST {Proxy} | cut -d ' ' -f 9 | sort | uniq -c | sort -rn"
            }),
            new OperationObjective("6", "Combien d'envois vers ce domaine ?", N(uploads), true, new[]
            {
                "Rappel : un morceau = une ligne.",
                "Piste : filtre sur le domaine, compte les POST.",
                $"Démonstration : grep <domaine> {Proxy} | grep -c POST"
            })
        };

        var postLine = proxy.First(e => e.Item1 == post);
        var vpnLine = vpn.First(e => e.Item2.Contains(session, StringComparison.Ordinal));
        var firstLeak = proxy.Where(e => e.Item2.Contains(drop, StringComparison.Ordinal)).OrderBy(e => e.Item1).First();
        return new OperationScenario("OP-08", "Examen",
            "Intrusion complète chez Kivu Systems : hameçonnage, VPN, propagation, fuite. Sans pas à pas.",
            new[] { "T1566.002", "T1078", "T1133", "T1021.002", "T1567.002" }, files, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = $"From: \"Support informatique Kivu\" <it@{sender}>",
                ["2"] = ProxyLine(postLine.Item1, postLine.Item2),
                ["3"] = VpnLine(vpnLine.Item1, vpnLine.Item2),
                ["4"] = $"{N(targets.Length)} serveurs depuis {internalIp} : {string.Join(", ", targets)}",
                ["5"] = ProxyLine(firstLeak.Item1, firstLeak.Item2),
                ["6"] = $"{N(uploads)} POST vers {drop}"
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["sender"] = sender,
                ["link"] = link,
                ["victim"] = victim,
                ["attacker"] = attacker,
                ["internal"] = internalIp,
                ["session"] = session,
                ["drop"] = drop,
                ["relay"] = relay,
                ["country"] = country,
                ["country_name"] = countryName,
                ["count"] = N(targets.Length),
                ["uploads"] = N(uploads),
                ["campaign"] = Clock(campaign),
                ["post"] = Clock(post),
                ["login"] = Clock(login),
                ["leak"] = Clock(firstLeak.Item1),
                ["staff"] = string.Join(' ', staff.Skip(1)),
                ["anomaly"] = Signature
            }
        };
    }

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = Generate(seed);
        var f = scenario.Facts;
        string victim = f["victim"], session = f["session"], drop = f["drop"], relay = f["relay"];
        var wrongAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Wrong(wrongAccounts, f["staff"].Split(' '), "ce compte n'a rien envoyé à la fausse page.");
        var wrongSessions = new Dictionary<string, string>(StringComparer.Ordinal);
        var vpn = Lines(scenario, Vpn);
        Wrong(wrongSessions, vpn.Where(l => !l.Contains(session, StringComparison.Ordinal)).Select(l => l[(l.IndexOf("session=", StringComparison.Ordinal) + 8)..]),
            "session légitime depuis la RDC.");
        var wrongDomains = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [Domain] = "c'est le domaine de Kivu Systems.",
            ["intranet." + Domain] = "c'est l'intranet de Kivu.",
            [f["link"]] = "c'est la fausse page d'hier : elle ne sert plus. Les données partent ailleurs.",
            [f["sender"]] = "c'est le domaine d'envoi de l'e-mail, pas la destination de la fuite."
        };

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("CRITIQUE", "Données clients de Kivu Systems publiées sur un forum", "Veille GHOST · signalement externe", f["leak"],
                "Un extrait de la base clients de Kivu circule en ligne. Aucune alerte interne n'a sonné. Il faut tout reconstituer."),
            "Kivu Systems",
            "Kivu Systems, ton premier client, nous rappelle. Reconstitue l'intrusion de bout en bout et contiens-la. " +
            "Cette mission est l'examen de fin de chapitre : la réussir fait de toi un Opérateur GHOST.",
            new[]
            {
                "Autorisé : lire tous les journaux fournis (lecture seule).",
                "Autorisé : réinitialiser un compte, couper une session VPN, bloquer un domaine sur le proxy.",
                "Interdit : toute action sur les infrastructures de l'attaquant ou sur le forum."
            },
            Array.Empty<TutorialStep>(),
            new[]
            {
                new MissionAction("kill", "kill", "Couper la session VPN", "Ferme la session sur le concentrateur VPN.",
                    session, true, wrongSessions,
                    "Dec 19 {clock} kivu-vpn openvpn[2010]: user=" + victim + " session=" + session + " killed by administrator",
                    $"Session {session} coupée.")
                { Placeholder = "session (S-…)", Button = "Couper" },
                new MissionAction("reset", "reset", "Réinitialiser le compte", "Nouveau mot de passe, sessions révoquées.",
                    victim, false, wrongAccounts,
                    "Dec 19 {clock} kivu-dc auth[77]: password reset for " + victim + " sessions_revoked=all",
                    $"Compte {victim} réinitialisé.")
                { Placeholder = "compte" },
                new MissionAction("block", "block", "Bloquer la destination de la fuite", "Liste noire du proxy.",
                    drop, false, wrongDomains,
                    "Dec 19 {clock} kivu-proxy squid[801]: method=POST host=" + drop + " status=403 action=BLOCKED",
                    $"{drop} bloqué.")
                { Placeholder = "domaine", Button = "Bloquer" },
                new MissionAction("block-relay", "block", "Bloquer la nouvelle destination", "La fuite bascule. Lis le journal en direct.",
                    relay, false, wrongDomains,
                    "Dec 19 {clock} kivu-proxy squid[801]: method=POST host=" + relay + " status=403 action=BLOCKED",
                    $"{relay} bloqué. Plus rien ne sort.")
                {
                    RevealedBy = "block",
                    Placeholder = "domaine",
                    Button = "Bloquer",
                    Threat = "Dec 19 {clock} kivu-proxy squid[805]: user=" + victim + " src=" + f["internal"] + " method=POST host=" + relay + " path=/up bytes_out=52428800 status=200",
                    Reaction = "MIRA : La fuite repart vers un autre site. Bloque-le, et vérifie que la session est bien coupée."
                }
            },
            "Dec 19 {clock} kivu-proxy squid[805]: user=" + victim + " src=" + f["internal"] + " method=POST host=" + drop + " path=/up bytes_out=52428800 status=200",
            new[]
            {
                new ReportChoice("mfa", "Exiger le MFA sur le VPN et la messagerie.", true, "Le mot de passe volé n'aurait servi à rien."),
                new ReportChoice("chain", "Corréler messagerie, proxy, VPN et Windows dans le SIEM pour lier ces signaux.", true,
                    "Chaque étape était visible seule ; personne ne les reliait."),
                new ReportChoice("egress", "Alerter sur les volumes sortants et les sites de partage inconnus.", true, "La fuite a duré sans déclencher d'alerte interne."),
                new ReportChoice("notify", "Notifier les clients et l'autorité de protection des données.", true, "Des données personnelles sont publiées : c'est une obligation."),
                new ReportChoice("forum", "Pirater le forum pour supprimer les données.", false, "Hors périmètre et illégal. On passe par un signalement à l'hébergeur et aux autorités."),
                new ReportChoice("blame", $"Licencier {victim}.", false, "L'erreur était prévisible ; ce sont les protections absentes (MFA, corrélation) qui ont manqué."),
                new ReportChoice("wipeall", "Effacer tous les journaux une fois l'incident clos.", false, "Ils sont la preuve de l'incident et de sa gestion."),
                new ReportChoice("ignore", "Attendre de voir si d'autres données sortent.", false, "Chaque minute compte : on contient d'abord.")
            },
            new[]
            {
                new ReportChoice("T1566.002", "T1566.002 Spearphishing Link", true, "Le point d'entrée."),
                new ReportChoice("T1133", "T1133 External Remote Services", true, "Le VPN sans MFA."),
                new ReportChoice("T1021.002", "T1021.002 SMB/Admin Shares", true, "Les sessions NTLM vers les serveurs."),
                new ReportChoice("T1567.002", "T1567.002 Exfiltration to Cloud Storage", true, "La fuite vers un site de dépôt."),
                new ReportChoice("T1110.001", "T1110.001 Password Guessing", false, "Le mot de passe a été donné, pas deviné.")
            },
            new[]
            {
                new TimelineEntry("18/12 " + f["campaign"], $"E-mail piégé depuis {f["sender"]}.", TimelineActor.Attaquant),
                new TimelineEntry("18/12 " + f["post"], $"{victim} donne son mot de passe sur {f["link"]}.", TimelineActor.Attaquant),
                new TimelineEntry(f["login"], $"Connexion VPN depuis {f["country_name"]} ({f["attacker"]}).", TimelineActor.Attaquant),
                new TimelineEntry(f["login"] + " →", $"{f["count"]} serveurs atteints en NTLM depuis {f["internal"]}.", TimelineActor.Attaquant),
                new TimelineEntry(f["leak"], $"Fuite : {f["uploads"]} envois vers {drop}.", TimelineActor.Attaquant),
                new TimelineEntry("+", "Tu coupes la session, réinitialises le compte, bloques les deux destinations.", TimelineActor.Defense)
            },
            new[]
            {
                "grep From: /var/mail/signalement.eml",
                $"grep -v country=CD {Vpn}",
                $"grep NTLM {Security}",
                $"grep POST {Proxy} | cut -d ' ' -f 9 | sort | uniq -c | sort -rn"
            },
            new[]
            {
                Mira("Kivu Systems rappelle. Leurs données clients sont sur un forum. Toi seul connais déjà leur réseau. C'est ton examen.", MissionStage.Alerte),
                Echo("Tout ce que tu as appris tient dans ce dossier. Observe tout. Ne suppose rien.", MissionStage.Contrat),
                Sam("Pas de pas à pas cette fois. Quatre journaux, une histoire. Commence par l'e-mail signalé.", MissionStage.Enquete),
                Mira("L'histoire est prouvée. Coupe tout, dans l'ordre que tu juges bon.", MissionStage.Action),
                Sam("Contenu. Le rapport final ira à la direction de Kivu.", MissionStage.Rapport),
                Echo("Opérateur. Le mot n'est pas un titre, c'est une responsabilité. Et NULL t'observe toujours.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.chain", "Reconstituer une intrusion complète", "Synthèse", MissionSide.Defense),
                new SkillDefinition("base.correlate", "Corréler plusieurs journaux", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK : attack.mitre.org",
                "NIST SP 800-61, « Computer Security Incident Handling Guide »",
                "ANSSI, « Organiser un exercice de gestion de crise cyber »"
            },
            "Le Miroir : l'intrusion complète, du premier e-mail à la dernière fuite.")
        {
            KillChain = new[]
            {
                new KillChainPhase("leak", "Fuite en cours", 0, "Les données clients partaient."),
                new KillChainPhase("backup", "Sauvegardes visées", 6 * 60, "L'attaquant a atteint le serveur de sauvegarde."),
                new KillChainPhase("dc", "Contrôleur de domaine", 12 * 60, "Il a pris le contrôle du domaine."),
                new KillChainPhase("ransom", "Rançongiciel", 18 * 60, "Il a chiffré tout le parc de Kivu.")
            },
            Anomaly = Signature,
            Chart = new AlertChartSpec(Proxy, "method=POST", "envois / heure (19 déc.)", 0, 60,
                "Le graphique compte les envois vers l'extérieur par heure. Hier, presque rien n'est parti à cette heure."),
            QuietAlerts = new[] { ("INFO", "Rapport mensuel du SOC disponible · close"), ("BAS", "Mot de passe de service bientôt expiré · assignée") },
            ActionsTitle = "VPN, annuaire et proxy",
            LiveStart = 3 * 3600,
            Reconstruction = Reconstruct(scenario)
        };
    }

    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario)
    {
        var f = scenario.Facts;
        var mail = Lines(scenario, Mail);
        var proxy = Lines(scenario, Proxy);
        var vpn = Lines(scenario, Vpn);
        var security = Lines(scenario, Security);
        return new[]
        {
            new ReplayStep("18/12 " + f["campaign"], "L'e-mail", $"Un faux support informatique ({f["sender"]}) annonce l'expiration des mots de passe.",
                "T1566.002", mail.Where(l => l.Contains(f["sender"], StringComparison.Ordinal)).Take(3).ToArray(),
                "Domaine sosie, urgence, lien déguisé : OP-02.", TimelineActor.Attaquant),
            new ReplayStep("18/12 " + f["post"], "Le mot de passe", $"{f["victim"]} ouvre la page et envoie son mot de passe.",
                "T1078 (préparation)", proxy.Where(l => l.Contains(f["link"], StringComparison.Ordinal)).ToArray(),
                "GET puis POST vers un domaine inconnu.", TimelineActor.Attaquant),
            new ReplayStep(f["login"], "L'entrée", $"Le compte se connecte au VPN depuis {f["country_name"]}, sans second facteur.",
                "T1133 · T1078", vpn.Where(l => l.Contains(f["session"], StringComparison.Ordinal)).ToArray(),
                "Pays inhabituel, nuit, mfa=none : OP-04.", TimelineActor.Attaquant),
            new ReplayStep(f["login"] + " →", "La propagation", $"Depuis {f["internal"]}, des sessions NTLM s'ouvrent sur {f["count"]} serveurs.",
                "T1021.002", security.Where(l => l.Contains(f["internal"], StringComparison.Ordinal)).ToArray(),
                "NTLM dans un domaine Kerberos, depuis une adresse VPN : OP-06.", TimelineActor.Attaquant),
            new ReplayStep(f["leak"], "La fuite", $"{f["uploads"]} morceaux de 50 Mo partent vers {f["drop"]}.",
                "T1567.002 · T1030", proxy.Where(l => l.Contains(f["drop"], StringComparison.Ordinal)).Take(3).ToArray(),
                "Volume sortant anormal depuis une adresse VPN : OP-07.", TimelineActor.Attaquant),
            new ReplayStep("+", "Le SOC intervient", "Tu coupes la session, réinitialises le compte et bloques les deux destinations.", "Confinement",
                new[]
                {
                    $"kivu-vpn openvpn[2010]: user={f["victim"]} session={f["session"]} killed by administrator",
                    $"kivu-proxy squid[801]: method=POST host={f["drop"]} status=403 action=BLOCKED",
                    $"kivu-proxy squid[801]: method=POST host={f["relay"]} status=403 action=BLOCKED"
                },
                "Chaque étape était visible seule. Le métier, c'est de les relier.", TimelineActor.Defense)
        };
    }
}
