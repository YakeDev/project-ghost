using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station.Missions;

/// <summary>
/// OP-02 "Hameçon": a phishing campaign against a fictional clinic. The operator reads the reported e-mail,
/// measures the campaign in the mail gateway log, then follows the clicks in the web proxy log.
/// </summary>
public sealed class PhishingMission : IMissionDefinition
{
    public static readonly PhishingMission Instance = new();

    public string Id => "OP-02";
    public string Code => "OP-02";
    public string Title => "Hameçon";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Un faux e-mail des RH circule dans une clinique. Mesure la campagne, trouve qui a donné son mot de passe, coupe le lien.";
    public IReadOnlyList<string> Requires => new[] { "OP-01" };

    private const string Domain = "lumensante.org";
    private static readonly string[] Staff = { "amani", "lea", "joel", "sara", "malik", "nadia", "eric", "zoe", "yann", "ruth", "paul", "ines", "omar", "chloe" };
    private static readonly string[] SenderDomains = { "lumensante-rh.com", "lumen-sante.org", "lumensante-paie.net", "rh-lumensante.com" };
    private static readonly string[] LinkDomains = { "portail-lumensante.com", "lumen-connexion.net", "paie-lumen.info", "lumensante-login.com" };
    private static readonly string[] LegitHosts = { "intranet.lumensante.org", "agenda.lumensante.org", "dossiers.lumensante.org", "actu.example.net", "meteo.example.com" };
    private static readonly string[] LegitSubjects = { "Planning des gardes de janvier", "Réunion de service jeudi", "Commande de matériel validée", "Rappel : formation incendie", "Menu de la cantine" };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var staff = random.Shuffle(Staff);
        var sender = random.Pick(SenderDomains);
        var link = random.Pick(LinkDomains);
        var second = random.Shuffle(LinkDomains.Where(d => d != link)).First();
        var victim = staff[0];
        var recipients = staff.Take(random.Next(7, 12)).ToArray();
        var clickers = recipients.Take(random.Next(3, 5)).ToArray(); // victim first
        var reporter = recipients[^1];
        var ips = staff.ToDictionary(u => u, _ => "10.30.0." + N(random.Next(10, 220)));
        var taken = new HashSet<string>();
        var senderIp = Address(random, taken);

        var mail = new List<(int, string)>();
        var proxy = new List<(int, string)>();
        // An ordinary morning: internal mail and browsing, 07:00 to 11:00.
        for (var i = 0; i < 34; i++)
        {
            var from = random.Pick(staff);
            var to = random.Pick(staff);
            mail.Add((7 * 3600 + random.Next(0, 4 * 3600), $"from=<{from}@{Domain}> to=<{to}@{Domain}> status=delivered subject=\"{random.Pick(LegitSubjects)}\""));
        }
        for (var i = 0; i < 52; i++)
        {
            var user = random.Pick(staff);
            var host = random.Pick(LegitHosts);
            proxy.Add((7 * 3600 + random.Next(0, 4 * 3600), $"user={user} src={ips[user]} method=GET host={host} path=/ status=200 bytes={N(random.Next(900, 48000))}"));
        }
        // The campaign: one burst of deliveries from the look-alike domain.
        var start = 8 * 3600 + 40 * 60 + random.Next(0, 900);
        var messageId = $"{N(random.Next(100000, 999999))}.{N(random.Next(1000, 9999))}@{sender}";
        const string Subject = "Mise à jour obligatoire de vos informations de paie";
        var t = start;
        foreach (var user in recipients)
        {
            t += random.Next(3, 12);
            mail.Add((t, $"from=<rh@{sender}> to=<{user}@{Domain}> status=delivered subject=\"{Subject}\" client={senderIp}"));
        }
        // Clicks, then the victim submits the form (POST).
        var click = t + random.Next(120, 300);
        foreach (var user in clickers)
        {
            click += random.Next(40, 160);
            proxy.Add((click, $"user={user} src={ips[user]} method=GET host={link} path=/connexion status=200 bytes={N(random.Next(4000, 6000))}"));
            if (user == victim)
            {
                proxy.Add((click + random.Next(30, 70), $"user={user} src={ips[user]} method=POST host={link} path=/connexion status=302 bytes=412"));
            }
        }
        var post = proxy.First(e => e.Item2.Contains("method=POST", StringComparison.Ordinal)).Item1;
        var report = t + random.Next(500, 900);

        string MailLine(int s, string l) => $"Dec 19 {Clock(s)} lumen-mx postfix/smtp[{N(3100 + s % 613)}]: {l}";
        string ProxyLine(int s, string l) => $"Dec 19 {Clock(s)} lumen-proxy squid[{N(880 + s % 97)}]: {l}";

        var phishing = string.Join('\n',
            $"Return-Path: <rh@{sender}>",
            $"Received: from mail.{sender} ([{senderIp}]) by lumen-mx; Thu, 19 Dec 2026 {Clock(start)} +0000",
            $"Authentication-Results: lumen-mx; spf=pass smtp.mailfrom={sender}; dkim=none; dmarc=none",
            $"From: \"Service RH Lumen Santé\" <rh@{sender}>",
            $"To: {reporter}@{Domain}",
            $"Subject: {Subject}",
            $"Message-ID: <{messageId}>",
            "",
            "Bonjour,",
            "Suite à la migration de notre logiciel de paie, merci de confirmer vos identifiants avant ce soir 18h,",
            "faute de quoi votre salaire de décembre ne pourra pas être versé.",
            "",
            "Accéder au portail : intranet.lumensante.org/paie",
            $"(adresse réelle du lien : https://{link}/connexion)",
            "",
            "Service des Ressources Humaines", "");
        var legit = string.Join('\n',
            $"Return-Path: <rh@{Domain}>",
            $"Received: from intranet.{Domain} ([10.30.0.2]) by lumen-mx; Thu, 19 Dec 2026 {Clock(start - 3600)} +0000",
            $"Authentication-Results: lumen-mx; spf=pass smtp.mailfrom={Domain}; dkim=pass; dmarc=pass",
            $"From: \"Service RH\" <rh@{Domain}>",
            $"To: tous@{Domain}",
            "Subject: Planning des gardes de janvier",
            $"Message-ID: <{Signature}.20261219@{Domain}>",
            "",
            "Bonjour à toutes et à tous,",
            "le planning des gardes de janvier est disponible sur l'intranet, rubrique Planning.",
            "", "Service RH", "");

        var files = new[]
        {
            Brief("OPÉRATION HAMEÇON\n" +
                  $"Ce matin (19 déc.), {reporter} a signalé un e-mail suspect « des RH ». Il est dans /var/mail/signalement.eml.\n" +
                  "La passerelle de messagerie journalise chaque e-mail reçu (/var/log/mail.log), le proxy web chaque page visitée (/var/log/proxy.log).\n" +
                  "Mesure la campagne et trouve qui s'est fait piéger.\n" +
                  "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve."),
            Notes($"Le seul domaine de la clinique est {Domain}. Les RH écrivent depuis rh@{Domain}.\n" +
                  "Dans le journal du proxy, method=GET veut dire « afficher une page », method=POST « envoyer un formulaire »."),
            new OperationFile("/var/mail/signalement.eml", "system", "analysts", 416, phishing),
            new OperationFile("/var/mail/archives/planning-janvier.eml", "system", "analysts", 416, legit),
            Log("/var/log/mail.log", MissionKit.Log(mail, MailLine)),
            Log("/var/log/proxy.log", MissionKit.Log(proxy, ProxyLine)),
            Host("lumen-mx")
        };

        var objectives = new[]
        {
            new OperationObjective("1", "Quel domaine a envoyé l'e-mail frauduleux ?", sender, false, new[]
            {
                "Rappel : l'expéditeur est dans l'en-tête From: de l'e-mail signalé.",
                $"Piste : compare son domaine avec celui de la clinique ({Domain}). Il ressemble, mais ce n'est pas le même.",
                "Démonstration : grep From: /var/mail/signalement.eml"
            }),
            new OperationObjective("2", "Combien de collaborateurs ont reçu cet e-mail ?", N(recipients.Length), true, new[]
            {
                "Rappel : la passerelle écrit une ligne « status=delivered » par e-mail remis.",
                "Piste : garde les lignes qui viennent du domaine frauduleux, puis compte-les.",
                "Démonstration : grep -c <domaine-frauduleux> /var/log/mail.log"
            }),
            new OperationObjective("3", "Vers quel domaine pointe réellement le lien piégé ?", link, false, new[]
            {
                "Rappel : le texte d'un lien et sa destination réelle peuvent être différents.",
                "Piste : lis le corps de l'e-mail signalé, la ligne qui donne l'adresse réelle du lien.",
                "Démonstration : grep https /var/mail/signalement.eml"
            }),
            new OperationObjective("4", "Quel compte a saisi son mot de passe sur la fausse page ?", victim, false, new[]
            {
                "Rappel : afficher une page, c'est GET. Envoyer un formulaire (un mot de passe), c'est POST.",
                "Piste : cherche dans le proxy les requêtes vers le domaine du lien, puis garde le POST.",
                "Démonstration : grep <domaine-du-lien> /var/log/proxy.log | grep POST"
            })
        };

        var deliveries = mail.Where(e => e.Item2.Contains(sender, StringComparison.Ordinal)).OrderBy(e => e.Item1).ToArray();
        var postLine = proxy.First(e => e.Item2.Contains("method=POST", StringComparison.Ordinal));
        return new OperationScenario("OP-02", "Hameçon",
            "Campagne d'hameçonnage dans une clinique fictive. Analyse l'e-mail, mesure la campagne, suis les clics.",
            new[] { "T1566.002 Phishing: Spearphishing Link", "T1078 Valid Accounts" }, files, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = $"From: \"Service RH Lumen Santé\" <rh@{sender}>",
                ["2"] = $"{N(recipients.Length)} lignes « from=<rh@{sender}> » dans mail.log",
                ["3"] = $"(adresse réelle du lien : https://{link}/connexion)",
                ["4"] = ProxyLine(postLine.Item1, postLine.Item2)
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["sender"] = sender,
                ["sender_ip"] = senderIp,
                ["link"] = link,
                ["relay"] = second,
                ["victim"] = victim,
                ["recipients"] = string.Join(' ', recipients),
                ["clickers"] = string.Join(' ', clickers.Skip(1)),
                ["others"] = string.Join(' ', staff.Except(clickers)),
                ["campaign"] = Clock(deliveries[0].Item1),
                ["click"] = Clock(proxy.Where(e => e.Item2.Contains(link, StringComparison.Ordinal)).Min(e => e.Item1)),
                ["post"] = Clock(post),
                ["report"] = Clock(report),
                ["message_id"] = messageId,
                ["anomaly"] = Signature
            }
        };
    }

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = Generate(seed);
        var f = scenario.Facts;
        string sender = f["sender"], link = f["link"], relay = f["relay"], victim = f["victim"];

        var wrongDomains = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [Domain] = "c'est le domaine de la clinique : tu couperais tout le monde.",
            [sender] = "c'est le domaine d'envoi. Le proxy filtre les sites visités : c'est la destination du lien qu'il faut couper."
        };
        Wrong(wrongDomains, LegitHosts, "ce site est visité normalement par le personnel ; rien ne le relie à la campagne.");
        var wrongAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Wrong(wrongAccounts, f["clickers"].Split(' ', StringSplitOptions.RemoveEmptyEntries),
            "cette personne a ouvert la page (GET) mais n'a rien envoyé (aucun POST). Son mot de passe n'est pas compromis.");
        Wrong(wrongAccounts, f["others"].Split(' ', StringSplitOptions.RemoveEmptyEntries),
            "ce compte n'a jamais visité le site piégé.");

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("ÉLEVÉE", "E-mail suspect signalé : « Mise à jour obligatoire de vos informations de paie »",
                "Bouton « Signaler » de la messagerie", f["report"],
                "Un collaborateur signale un e-mail « des RH » qui demande de confirmer ses identifiants. D'autres l'ont sans doute reçu."),
            "Lumen Santé",
            "Lumen Santé, clinique partenaire de GHOST, nous mandate pour analyser un e-mail suspect signalé ce matin, " +
            "mesurer l'ampleur de la campagne et protéger les comptes touchés.",
            new[]
            {
                "Autorisé : lire les e-mails signalés et les journaux de la messagerie et du proxy (lecture seule).",
                "Autorisé : bloquer un domaine sur le proxy web, réinitialiser un compte de la clinique.",
                "Interdit : visiter le site piégé, répondre à l'expéditeur ou agir sur ses serveurs."
            },
            new[]
            {
                new TutorialStep("Lis d'abord le mandat.", "cat brief.txt", "Toujours le contexte avant les preuves.", new[] { "cat", "brief" }),
                new TutorialStep("Ouvre l'e-mail signalé.", "cat /var/mail/signalement.eml",
                    "Un e-mail, ce sont des en-têtes (qui, quand, par où) puis le corps. Les en-têtes ne mentent pas sur le domaine d'envoi.",
                    new[] { "cat", "signalement" }),
                new TutorialStep("Isole l'expéditeur.", "grep From: /var/mail/signalement.eml",
                    $"Compare le domaine avec {Domain}. Un tiret, une lettre en plus : c'est un domaine sosie. Réponds à la question 1.",
                    new[] { "grep", "From" }),
                new TutorialStep("Regarde la passerelle de messagerie.", "head -n 5 /var/log/mail.log",
                    "Une ligne par e-mail remis : expéditeur (from), destinataire (to), statut, sujet.", new[] { "head", "mail.log" }),
                new TutorialStep("Compte les e-mails venus du domaine frauduleux.", "grep -c <domaine-frauduleux> /var/log/mail.log",
                    "grep -c compte les lignes au lieu de les afficher. Remplace <domaine-frauduleux> par ta réponse 1, puis réponds à la question 2.",
                    new[] { "-c", "mail.log" }),
                new TutorialStep("Trouve la vraie destination du lien.", "grep https /var/mail/signalement.eml",
                    "Le texte affiché imite l'intranet, mais l'adresse réelle est ailleurs. Réponds à la question 3.", new[] { "https", "signalement" }),
                new TutorialStep("Suis les clics dans le proxy.", "grep <domaine-du-lien> /var/log/proxy.log",
                    "Chaque ligne est une page demandée par un poste. GET = afficher, POST = envoyer un formulaire.", new[] { "grep", "proxy.log" }),
                new TutorialStep("Garde ceux qui ont envoyé le formulaire.", "grep <domaine-du-lien> /var/log/proxy.log | grep POST",
                    "Un POST vers la fausse page, c'est un mot de passe donné. Réponds à la question 4.", new[] { "proxy.log", "POST" })
            },
            new[]
            {
                new MissionAction("block", "block", "Bloquer le domaine du lien",
                    "Ajoute le domaine à la liste noire du proxy : plus aucun poste ne peut l'ouvrir.",
                    link, false, wrongDomains,
                    "Dec 19 {clock} lumen-proxy squid[901]: user=- method=GET host=" + link + " path=/connexion status=403 action=BLOCKED",
                    $"{link} ajouté à la liste noire du proxy. Les clics suivants tombent sur une page de blocage.")
                { Placeholder = "domaine", Button = "Bloquer" },
                new MissionAction("reset", "reset", "Réinitialiser le compte",
                    "Change le mot de passe, révoque les sessions ouvertes et supprime les règles de transfert de la boîte.",
                    victim, false, wrongAccounts,
                    "Dec 19 {clock} lumen-mx auth[77]: password reset for " + victim + " sessions_revoked=all forwarding_rules=removed",
                    $"Compte {victim} réinitialisé, sessions révoquées. Le mot de passe volé ne sert plus à rien.")
                { Placeholder = "compte" },
                new MissionAction("block-relay", "block", "Bloquer le nouveau lien",
                    "Une seconde vague arrive avec un autre lien. Lis le journal en direct pour trouver lequel.",
                    relay, false, wrongDomains,
                    "Dec 19 {clock} lumen-proxy squid[901]: user=- method=GET host=" + relay + " path=/connexion status=403 action=BLOCKED",
                    $"{relay} bloqué à son tour. La seconde vague ne mène plus nulle part.")
                {
                    RevealedBy = "block",
                    Placeholder = "domaine",
                    Button = "Bloquer",
                    Threat = "Dec 19 {clock} lumen-mx postfix/smtp[3150]: from=<paie@" + sender + "> to=<tous@" + Domain + "> status=delivered subject=\"Dernier rappel\" link=https://" + relay + "/connexion",
                    Reaction = "MIRA : Une seconde vague part déjà, avec un nouveau lien. Le journal en direct le montre : bloque-le."
                }
            },
            "Dec 19 {clock} lumen-proxy squid[901]: user=" + victim + " method=GET host=" + link + " path=/compte status=200",
            new[]
            {
                new ReportChoice("block", $"Bloquer {link} sur le proxy et filtrer le domaine {sender} sur la passerelle.", true,
                    "On coupe à la fois l'arrivée des e-mails et l'accès au site."),
                new ReportChoice("reset", $"Réinitialiser le compte de {victim}, révoquer ses sessions et vérifier ses règles de messagerie.", true,
                    "Un attaquant qui entre dans une boîte ajoute souvent une règle de transfert pour rester discret."),
                new ReportChoice("mfa", "Activer l'authentification multifacteur sur la messagerie.", true,
                    "Un mot de passe volé ne suffit plus pour entrer."),
                new ReportChoice("thanks", "Remercier publiquement la personne qui a signalé, rappeler le bouton « Signaler ».", true,
                    "Le signalement a déclenché toute l'enquête : c'est le réflexe à encourager."),
                new ReportChoice("blame", "Sanctionner les personnes qui ont cliqué.", false,
                    "La sanction pousse à cacher les erreurs. On veut au contraire que chacun signale vite."),
                new ReportChoice("own", $"Bloquer le domaine {Domain}.", false, "C'est le domaine de la clinique : tout le monde serait coupé."),
                new ReportChoice("reply", "Répondre à l'expéditeur pour lui demander d'arrêter.", false,
                    "On ne contacte jamais l'attaquant : cela confirme que l'adresse est lue et sort du périmètre."),
                new ReportChoice("wipe", "Réinstaller tous les postes de la clinique.", false,
                    "Rien n'indique un logiciel malveillant : le vol porte sur un mot de passe.")
            },
            new[]
            {
                new ReportChoice("T1566.002", "T1566.002 Phishing : Spearphishing Link", true, "Un e-mail ciblé avec un lien vers une fausse page."),
                new ReportChoice("T1078", "T1078 Valid Accounts", true, $"Le mot de passe de {victim} donne un accès légitime en apparence."),
                new ReportChoice("T1110", "T1110 Brute Force", false, "Aucun mot de passe n'a été deviné : il a été donné sur la fausse page."),
                new ReportChoice("T1190", "T1190 Exploit Public-Facing Application", false, "Aucune application de la clinique n'a été attaquée directement.")
            },
            new[]
            {
                new TimelineEntry(f["campaign"], $"Campagne : l'e-mail part de rh@{sender} vers {f["recipients"].Split(' ').Length} collaborateurs.", TimelineActor.Attaquant),
                new TimelineEntry(f["click"], $"Premiers clics vers {link}.", TimelineActor.Attaquant),
                new TimelineEntry(f["post"], $"{victim} envoie son mot de passe sur la fausse page.", TimelineActor.Attaquant),
                new TimelineEntry(f["report"], "Un collaborateur signale l'e-mail : l'alerte arrive au SOC.", TimelineActor.Systeme),
                new TimelineEntry("+", $"Tu bloques {link}, puis la seconde vague ({relay}), et réinitialises {victim}.", TimelineActor.Defense)
            },
            new[]
            {
                "grep -E 'From:|https' /var/mail/signalement.eml",
                "grep <domaine> /var/log/mail.log | cut -d ' ' -f 7 | sort | uniq -c",
                "grep <lien> /var/log/proxy.log | grep POST",
                "cut -d ' ' -f 7 /var/log/proxy.log | sort | uniq -c | sort -rn"
            },
            new[]
            {
                Mira("Lumen Santé nous transfère un e-mail signalé par un collaborateur. Il imite les RH. Il faut savoir qui l'a reçu, et surtout qui a mordu.", MissionStage.Alerte),
                Echo("Un e-mail se lit comme une scène de crime : d'où il vient, par où il est passé, où il veut t'emmener.", MissionStage.Contrat),
                Sam("Trois sources : l'e-mail signalé, mail.log pour la distribution, proxy.log pour les clics. Corrèle-les.", MissionStage.Enquete),
                Mira("Un mot de passe est parti. Coupe le lien et protège le compte avant qu'il serve.", MissionStage.Action),
                Sam("Plus personne n'atteint la fausse page. Le rapport aidera Lumen à expliquer l'incident au personnel.", MissionStage.Rapport),
                Echo("Le Miroir garde cette matinée : chaque e-mail, chaque clic, et la trace qu'ils ont laissée.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.T1566", "Analyser un e-mail d'hameçonnage", "Accès initial", MissionSide.Defense),
                new SkillDefinition("def.T1078", "Repérer un compte valide détourné", "Accès initial", MissionSide.Defense),
                new SkillDefinition("base.correlate", "Corréler plusieurs journaux", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK T1566.002 : attack.mitre.org/techniques/T1566/002",
                "CISA, « Phishing Guidance: Stopping the Attack Cycle at Phase One »",
                "TryHackMe, room « Phishing Analysis Fundamentals »"
            },
            "Le Miroir : revois la campagne pas à pas, de l'envoi au mot de passe volé.")
        {
            KillChain = new[]
            {
                new KillChainPhase("access", "Mot de passe volé", 0, $"L'attaquant détenait le mot de passe de {victim}."),
                new KillChainPhase("mailbox", "Accès à la boîte", 8 * 60, "Il s'est connecté à la messagerie et a lu les échanges avec la comptabilité."),
                new KillChainPhase("rule", "Règle de transfert", 16 * 60, "Il a ajouté une règle qui lui transfère discrètement chaque e-mail."),
                new KillChainPhase("fraud", "Fraude au virement", 25 * 60, "Il a demandé un virement fournisseur depuis la boîte détournée.")
            },
            Anomaly = Signature,
            Chart = new AlertChartSpec("/var/log/mail.log", "status=delivered", "e-mails remis / 20 min", 7, 20,
                "Le graphique compte les e-mails remis par la passerelle. Le pic, c'est la campagne."),
            QuietAlerts = new[] { ("INFO", "Mise à jour du filtre antispam · close"), ("BAS", "Boîte partagée accueil@ pleine à 90 % · assignée") },
            ActionsTitle = "Proxy et annuaire",
            LiveStart = 11 * 3600,
            Reconstruction = Reconstruct(scenario)
        };
    }

    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario)
    {
        var f = scenario.Facts;
        var mail = Lines(scenario, "/var/log/mail.log");
        var proxy = Lines(scenario, "/var/log/proxy.log");
        var eml = Lines(scenario, "/var/mail/signalement.eml");
        var campaign = mail.Where(l => l.Contains(f["sender"], StringComparison.Ordinal)).ToArray();
        var clicks = proxy.Where(l => l.Contains(f["link"], StringComparison.Ordinal)).ToArray();
        return new[]
        {
            new ReplayStep("07:00 → 11:00", "Une matinée ordinaire",
                "Le personnel s'écrit et consulte l'intranet. Ce bruit normal est ce qui permet de voir ce qui ne l'est pas.",
                "—", mail.Where(l => l.Contains("@" + Domain + "> to", StringComparison.Ordinal)).Take(2).Concat(proxy.Take(1)).ToArray(),
                "Connais tes domaines : ici, tout ce qui est légitime vient de " + Domain + ".", TimelineActor.Systeme),
            new ReplayStep(f["campaign"], "La campagne part",
                $"Un domaine sosie, {f["sender"]}, envoie le même e-mail à {campaign.Length} personnes en quelques minutes.",
                "T1566.002 Spearphishing Link", campaign.Take(4).ToArray(),
                "Même expéditeur externe, même sujet, beaucoup de destinataires internes en peu de temps : c'est une campagne.", TimelineActor.Attaquant),
            new ReplayStep(f["campaign"], "Ce que voit la victime",
                "L'e-mail imite les RH, crée l'urgence (« avant ce soir ») et affiche un lien qui ressemble à l'intranet.",
                "T1566.002", eml.Where(l => l.StartsWith("From:", StringComparison.Ordinal) || l.StartsWith("Authentication", StringComparison.Ordinal) || l.Contains("https", StringComparison.Ordinal)).ToArray(),
                "Domaine d'envoi différent du vrai, DKIM et DMARC absents, lien dont la destination réelle diffère du texte.", TimelineActor.Attaquant),
            new ReplayStep(f["click"], "Les clics",
                "Plusieurs collaborateurs ouvrent la fausse page. Ouvrir n'est pas encore grave : rien n'est envoyé.",
                "T1204.001 User Execution : Malicious Link", clicks.Where(l => l.Contains("GET", StringComparison.Ordinal)).ToArray(),
                "Cherche le domaine du lien dans le proxy : chaque poste qui l'a ouvert y laisse une ligne.", TimelineActor.Attaquant),
            new ReplayStep(f["post"], "Le mot de passe part",
                $"{f["victim"]} remplit le formulaire. Le POST envoie l'identifiant et le mot de passe à l'attaquant.",
                "T1078 Valid Accounts (préparation)", clicks.Where(l => l.Contains("POST", StringComparison.Ordinal)).ToArray(),
                "Un POST vers un domaine inconnu juste après un GET sur la même page : quelqu'un a soumis un formulaire.", TimelineActor.Attaquant),
            new ReplayStep("+", "Le SOC intervient",
                $"Tu bloques {f["link"]}, puis le lien de la seconde vague ({f["relay"]}), et réinitialises {f["victim"]}.",
                "Confinement",
                new[]
                {
                    $"lumen-proxy squid[901]: method=GET host={f["link"]} path=/connexion status=403 action=BLOCKED",
                    $"lumen-mx postfix/smtp[3150]: from=<paie@{f["sender"]}> status=delivered subject=\"Dernier rappel\" link=https://{f["relay"]}/connexion",
                    $"lumen-proxy squid[901]: method=GET host={f["relay"]} path=/connexion status=403 action=BLOCKED",
                    $"lumen-mx auth[77]: password reset for {f["victim"]} sessions_revoked=all"
                },
                "Après un blocage, surveille la passerelle : une campagne revient souvent avec un nouveau lien.", TimelineActor.Defense)
        };
    }
}
