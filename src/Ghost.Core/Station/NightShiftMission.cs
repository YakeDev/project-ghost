using Ghost.Core.Operations;

namespace Ghost.Core.Station;

/// <summary>
/// OP-01 Night Shift on the defense side: the SOC alert, the contract with Kivu Systems, the investigation of
/// auth.log, containment (block the address, lock the account), the report and the debrief.
/// </summary>
public sealed class NightShiftMission : IMissionDefinition
{
    public static readonly NightShiftMission Instance = new();

    public string Id => NightShiftOperation.Id;
    public string Code => "OP-01";
    public string Title => "Night Shift";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Une passerelle SSH attaquée en pleine nuit. Trouve l'attaquant, prouve l'intrusion, coupe l'accès.";
    public IReadOnlyList<string> Requires => Array.Empty<string>();

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = NightShiftOperation.Generate(seed);
        var f = scenario.Facts;
        string attacker = f["attacker"], victim = f["victim"], relay = f["relay"];
        var office = f["office"].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var noise = f["noise"].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var staff = f["staff"].Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var wrongAddresses = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var a in office)
            wrongAddresses[a] = "c'est une adresse du VPN du bureau (10.20.0.0/24). Tu couperais tes propres collègues.";
        foreach (var a in noise)
            wrongAddresses[a] = "cette adresse ne fait que du scan de fond (quelques essais). Ce n'est pas l'auteur de l'attaque.";
        var wrongAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["root"] = "aucune connexion à root n'a réussi : tous les essais sur root ont échoué.",
            ["operator"] = "c'est ton propre compte d'analyste."
        };
        foreach (var user in staff)
            wrongAccounts[user] = "ce compte ne s'est jamais connecté depuis l'adresse de l'attaquant. Le verrouiller bloquerait un collègue.";

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("CRITIQUE", "Échecs de connexion SSH en rafale sur kivu-gw", "SIEM GHOST · règle SSH-BF-01",
                f["first_failure"],
                "Plus de 30 échecs d'authentification SSH en quelques minutes depuis une même source, suivis d'une connexion réussie."),
            "Kivu Systems",
            "Kivu Systems, partenaire de GHOST, nous mandate pour analyser l'activité de sa passerelle SSH kivu-gw " +
            "pendant la nuit du 19 décembre, établir s'il y a eu intrusion et contenir la menace.",
            new[]
            {
                "Autorisé : lire les journaux et fichiers de kivu-gw (accès en lecture seule).",
                "Autorisé : bloquer une adresse sur le pare-feu kivu-fw, verrouiller un compte de kivu-gw.",
                "Interdit : toute action sur une machine qui n'appartient pas à Kivu Systems, y compris celle de l'attaquant."
            },
            new[]
            {
                new TutorialStep("Lis d'abord le mandat de la mission.", "cat brief.txt",
                    "cat affiche le contenu d'un fichier. Un analyste lit toujours le contexte avant de toucher aux preuves.",
                    new[] { "cat", "brief" }),
                new TutorialStep("Regarde quels journaux la machine conserve.", "ls -l /var/log",
                    "ls -l liste un dossier avec les droits et la taille. /var/log est l'endroit où Linux range ses journaux.",
                    new[] { "ls", "/var/log" }),
                new TutorialStep("Lis les premières lignes du journal d'authentification.", "head -n 5 /var/log/auth.log",
                    "head -n 5 montre les 5 premières lignes. Chaque ligne : date, heure, machine, processus, message. Un vrai journal en compte des milliers.",
                    new[] { "head", "auth.log" }),
                new TutorialStep("Garde seulement les échecs de connexion.", "grep \"Failed password\" /var/log/auth.log",
                    "grep garde les lignes qui contiennent un motif. sshd écrit « Failed password » à chaque mot de passe refusé.",
                    new[] { "grep", "Failed" }),
                new TutorialStep("Compte combien il y en a.", "grep \"Failed password\" /var/log/auth.log | wc -l",
                    "Le | envoie la sortie de grep dans wc -l, qui compte les lignes. C'est le geste de base de l'analyste.",
                    new[] { "Failed", "wc" }),
                new TutorialStep("Extrais l'adresse source de chaque échec.",
                    "grep \"Failed password\" /var/log/auth.log | grep -oE 'from [0-9.]+'",
                    "grep -o n'affiche que la partie trouvée ; -E active les expressions régulières. [0-9.]+ veut dire « des chiffres et des points ».",
                    new[] { "Failed", "-o" }),
                new TutorialStep("Classe les adresses de la plus fréquente à la moins fréquente.",
                    "grep \"Failed password\" /var/log/auth.log | grep -oE 'from [0-9.]+' | sort | uniq -c | sort -rn | head -n 3",
                    "sort regroupe les lignes identiques, uniq -c les compte, sort -rn met les plus grands nombres en haut. La première ligne, c'est ton attaquant : réponds à la question 1.",
                    new[] { "uniq", "-c" }),
                new TutorialStep("Cherche les connexions réussies.", "grep Accepted /var/log/auth.log",
                    "« Accepted publickey » depuis 10.20.0.x : ce sont tes collègues, par clé. « Accepted password » depuis l'extérieur : c'est suspect. Réponds aux questions 2 et 3.",
                    new[] { "grep", "Accepted" }),
                new TutorialStep("Compte les échecs de l'attaquant seulement.", "grep Failed /var/log/auth.log | grep -c <adresse>",
                    "Deux grep à la suite = deux filtres. -c compte au lieu d'afficher. Remplace <adresse> par l'IP trouvée, puis réponds à la question 4.",
                    new[] { "Failed", "-c" })
            },
            new[]
            {
                new MissionAction("block", "block", "Bloquer l'adresse",
                    "Ajoute une règle sur le pare-feu kivu-fw : plus aucun paquet de cette adresse n'atteint le réseau.",
                    attacker, true, wrongAddresses,
                    "{clock} kivu-fw kernel: [GHOST-BLOCK] IN=eth0 SRC=" + attacker + " DST=10.20.0.1 PROTO=TCP SPT={port} DPT=22 DROP",
                    $"Règle ajoutée sur kivu-fw : DROP {attacker}. Les paquets de l'attaquant sont rejetés.") { Placeholder = "adresse IP", Button = "Bloquer" },
                new MissionAction("disable", "disable", "Verrouiller le compte",
                    "Verrouille le compte sur kivu-gw et ferme ses sessions ouvertes.",
                    victim, false, wrongAccounts,
                    "{clock} kivu-gw sshd[4711]: User " + victim + " not allowed because account is locked",
                    $"Compte {victim} verrouillé, sessions fermées. Il faudra lui fournir un nouveau mot de passe.") { Placeholder = "compte" },
                new MissionAction("block-relay", "block", "Bloquer la nouvelle adresse",
                    "L'attaquant revient par une autre machine. Lis le journal en direct pour trouver d'où.",
                    relay, true, wrongAddresses,
                    "{clock} kivu-fw kernel: [GHOST-BLOCK] IN=eth0 SRC=" + relay + " DST=10.20.0.1 PROTO=TCP SPT={port} DPT=22 DROP",
                    $"Règle ajoutée sur kivu-fw : DROP {relay}. Il n'a plus de porte d'entrée.")
                {
                    RevealedBy = "block",
                    Threat = "{clock} kivu-gw sshd[5120]: Failed password for " + victim + " from " + relay + " port {port} ssh2",
                    Placeholder = "adresse IP",
                    Button = "Bloquer",
                    Reaction = "MIRA : Il ne lâche pas ! De nouvelles tentatives arrivent d'une autre adresse. Regarde le journal en direct et bloque-la."
                }
            },
            "{clock} kivu-gw sshd[4242]: Accepted password for " + victim + " from " + attacker + " port {port} ssh2",
            new[]
            {
                new ReportChoice("keys", "Désactiver la connexion SSH par mot de passe (PasswordAuthentication no) : le personnel utilise déjà des clés.", true,
                    "C'est la mesure qui ferme la porte : sans mot de passe accepté, deviner ne sert plus à rien."),
                new ReportChoice("mfa", "Exiger une authentification multifacteur sur les accès distants.", true,
                    "Même avec un mot de passe deviné, l'attaquant n'aurait pas eu le second facteur."),
                new ReportChoice("ratelimit", "Limiter les tentatives (fail2ban ou limitation de débit sur le port 22).", true,
                    $"{f["failures"]} essais en quelques minutes n'auraient pas été possibles."),
                new ReportChoice("reset", $"Réinitialiser le mot de passe de {victim}, révoquer ses sessions et vérifier ce qui a été fait avec son compte.", true,
                    "Le mot de passe est connu de l'attaquant : il est brûlé. Et il faut savoir ce qu'il a fait pendant qu'il était connecté."),
                new ReportChoice("reboot", "Redémarrer la passerelle pour chasser l'intrus.", false,
                    "Un redémarrage n'invalide pas le mot de passe volé et efface des traces en mémoire."),
                new ReportChoice("deletelog", "Supprimer auth.log une fois l'analyse terminée.", false,
                    "C'est la preuve de l'incident : on la conserve, idéalement copiée hors de la machine."),
                new ReportChoice("office", "Bloquer tout le réseau du bureau 10.20.0.0/24.", false,
                    "Le bureau n'est pas en cause : l'attaque vient d'Internet. Tu couperais tout le personnel."),
                new ReportChoice("port", "Changer le port SSH, cela suffit.", false,
                    "Cela réduit le bruit des robots, mais n'arrête pas un attaquant ciblé. Ce n'est pas une mesure suffisante.")
            },
            new[]
            {
                new ReportChoice("T1110.001", "T1110.001 Brute Force : Password Guessing", true,
                    "Des dizaines de mots de passe essayés à la suite depuis une même adresse."),
                new ReportChoice("T1078", "T1078 Valid Accounts", true,
                    $"L'attaquant s'est connecté avec un vrai compte ({victim}), ce qui le rend discret ensuite."),
                new ReportChoice("T1566", "T1566 Phishing", false, "Aucun e-mail dans cet incident : le mot de passe a été deviné, pas volé par hameçonnage."),
                new ReportChoice("T1486", "T1486 Data Encrypted for Impact", false, "Aucun chiffrement de données n'a été observé.")
            },
            new[]
            {
                new TimelineEntry(f["first_failure"], $"Début de la rafale : {f["failures"]} mots de passe essayés depuis {attacker}.", TimelineActor.Attaquant),
                new TimelineEntry(f["first_failure"], "Le SIEM GHOST lève l'alerte SSH-BF-01.", TimelineActor.Systeme),
                new TimelineEntry(f["breach"], $"Un essai réussit : connexion au compte {victim} par mot de passe.", TimelineActor.Attaquant),
                new TimelineEntry(f["sudo"], "Tentative d'obtenir les droits root avec sudo : refusée.", TimelineActor.Attaquant),
                new TimelineEntry("+", $"Tu prouves l'intrusion et bloques {attacker}. L'attaquant revient depuis {relay} : tu le bloques aussi et verrouilles le compte.", TimelineActor.Defense)
            },
            new[]
            {
                "grep Failed /var/log/auth.log | grep -oE 'from [0-9.]+' | sort | uniq -c | sort -rn | head -n 3",
                "grep Accepted /var/log/auth.log | grep -v publickey",
                "grep Failed /var/log/auth.log | grep -c <adresse>",
                "grep <adresse> /var/log/auth.log | tail -n 3"
            },
            new[]
            {
                new StoryMessage("MIRA", "Opérateur, Kivu Systems nous appelle en pleine nuit : leur passerelle enchaîne les échecs de connexion SSH. C'est ton premier dossier. Je compte sur toi.", MissionStage.Alerte),
                new StoryMessage("ECHO", "Observe tout. Ne suppose rien. Chaque réponse doit venir d'une ligne du journal.", MissionStage.Contrat),
                new StoryMessage("SAM", "Le journal de sshd est dans /var/log/auth.log. Une ligne = un événement : date, machine, processus, message.", MissionStage.Enquete),
                new StoryMessage("MIRA", "L'intrusion est prouvée. Kivu attend qu'on coupe l'accès maintenant : bloque l'adresse et verrouille le compte.", MissionStage.Action),
                new StoryMessage("SAM", "Accès coupé : ses paquets tombent sur le pare-feu. Reste le rapport, Kivu va s'en servir pour corriger.", MissionStage.Rapport),
                new StoryMessage("ECHO", "Bien. Tu veux comprendre comment chaque geste de l'attaquant s'est inscrit dans le journal ? Le Miroir t'attend.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.T1110.001", "Détecter une force brute", "Accès aux identifiants", MissionSide.Defense),
                new SkillDefinition("def.T1078", "Repérer un compte valide détourné", "Accès initial", MissionSide.Defense),
                new SkillDefinition("base.logs", "Filtrer un journal (grep, sort, uniq, wc)", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK T1110.001 : attack.mitre.org/techniques/T1110/001",
                "Hack The Box, Sherlock « Brutus » : force brute SSH dans auth.log",
                "TryHackMe, room « Intro to Logs »"
            },
            "Le Miroir : revois cette nuit pas à pas, avec chaque trace laissée par l'attaquant et la façon de la repérer.")
        {
            KillChain = new[]
            {
                new KillChainPhase("access", "Accès initial", 0, $"L'attaquant était connecté sur kivu-gw avec le compte {victim}."),
                new KillChainPhase("discovery", "Reconnaissance interne", 8 * 60, "Il a cartographié le réseau interne et lu /etc/passwd."),
                new KillChainPhase("privesc", "Élévation de privilèges", 16 * 60, "Il a obtenu les droits root sur la passerelle."),
                new KillChainPhase("exfil", "Exfiltration", 25 * 60, "Il a copié la base clients de Kivu Systems vers l'extérieur.")
            },
            Anomaly = scenario.Facts.TryGetValue("anomaly", out var anomaly) ? anomaly : null,
            Chart = new AlertChartSpec("/var/log/auth.log", "Failed", "échecs SSH / 30 min", 0, 30,
                "Le graphique compte les échecs de connexion SSH de la nuit, par tranche de 30 minutes. Une seule tranche explose : c'est l'attaque."),
            QuietAlerts = new[] { ("INFO", "Signatures antivirus mises à jour sur 42 postes · close"), ("BAS", "Certificat TLS de intranet.kivu expire dans 30 jours · assignée") },
            Reconstruction = Reconstruct(scenario, attacker, victim, relay)
        };
    }

    /// <summary>The night of OP-01 as the Miroir replays it, with the real lines of the generated log.</summary>
    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario, string attacker, string victim, string relay)
    {
        var f = scenario.Facts;
        var log = scenario.Files.First(x => x.Path == "/var/log/auth.log").Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var fromAttacker = log.Where(l => l.Contains("from " + attacker + " ", StringComparison.Ordinal)).ToArray();
        var failures = fromAttacker.Where(l => l.Contains("Failed password", StringComparison.Ordinal)).ToArray();
        var accepted = fromAttacker.First(l => l.Contains("Accepted password", StringComparison.Ordinal));
        var session = log.First(l => l.Contains("session opened for user " + victim, StringComparison.Ordinal) && string.CompareOrdinal(l, 0, accepted, 0, 15) >= 0);
        var sudo = log.First(l => l.Contains("pam_unix(sudo:auth)", StringComparison.Ordinal));
        var background = log.Where(l => l.Contains("invalid user", StringComparison.Ordinal) && !l.Contains(attacker, StringComparison.Ordinal)).Take(2).ToArray();
        var colleagues = log.Where(l => l.Contains("Accepted publickey", StringComparison.Ordinal)).Take(2).ToArray();

        return new[]
        {
            new ReplayStep("00:00 → 06:00", "Le bruit normal d'une nuit",
                "Avant l'attaque, le journal est déjà rempli : des collègues se connectent par clé depuis le VPN du bureau, et des robots d'Internet essaient quelques noms au hasard. Tout cela n'est pas l'incident.",
                "—", colleagues.Concat(background).ToArray(),
                "Repère la normalité d'abord : « Accepted publickey » depuis 10.20.0.x, c'est le personnel. Quelques essais isolés depuis l'extérieur, c'est du bruit de fond.",
                TimelineActor.Systeme),
            new ReplayStep(f["first_failure"], "La rafale commence",
                $"Une machine ({attacker}) essaie des mots de passe à la chaîne : des noms génériques (root, admin, test…) mélangés au vrai compte {victim}. Un essai toutes les une à trois secondes : c'est un outil automatique, pas un humain.",
                "T1110.001 Brute Force : Password Guessing", failures.Take(5).ToArray(),
                "Une même source, beaucoup d'échecs, peu de temps. Compte les échecs par adresse : grep Failed /var/log/auth.log | grep -oE 'from [0-9.]+' | sort | uniq -c | sort -rn",
                TimelineActor.Attaquant),
            new ReplayStep(f["first_failure"] + " → " + f["breach"], $"{f["failures"]} essais en quelques minutes",
                "La rafale continue. Chaque ligne est une trace : l'attaquant ne peut pas deviner sans laisser une ligne par essai. C'est ce qui le rend visible.",
                "T1110.001", failures.Skip(Math.Max(0, failures.Length - 3)).ToArray(),
                $"Le volume est la signature : {f["failures"]} lignes « Failed password » depuis une seule adresse. Une règle qui compte les échecs par source l'aurait vu tout de suite.",
                TimelineActor.Attaquant),
            new ReplayStep(f["breach"], "Un essai réussit",
                $"Le mot de passe de {victim} était assez faible pour être deviné. sshd accepte la connexion. À partir d'ici, l'attaquant utilise un vrai compte : ses actions ressemblent à celles d'un employé.",
                "T1078 Valid Accounts", new[] { accepted, session },
                "La ligne qui compte : « Accepted password » (et non publickey) depuis une adresse extérieure, juste après une rafale d'échecs depuis la même adresse.",
                TimelineActor.Attaquant),
            new ReplayStep(f["sudo"], "Il tente d'aller plus loin",
                "Connecté, l'attaquant essaie d'obtenir les droits root avec sudo. Le mot de passe ne suffit pas : refusé. Sans intervention, il aurait continué à chercher (voir l'horloge de l'incident).",
                "TA0004 Privilege Escalation (tentative)", new[] { sudo },
                "Les échecs de sudo sont dans le même journal : grep sudo /var/log/auth.log. Un compte qui vient de se connecter de l'extérieur et tente sudo, c'est une alerte.",
                TimelineActor.Attaquant),
            new ReplayStep("+", "Le SOC intervient",
                $"Tu prouves l'intrusion, tu bloques {attacker}. L'attaquant revient depuis {relay} : tu le bloques aussi, puis tu verrouilles {victim}. Ses paquets tombent désormais sur le pare-feu.",
                "Confinement",
                new[]
                {
                    $"kivu-fw kernel: [GHOST-BLOCK] IN=eth0 SRC={attacker} DST=10.20.0.1 PROTO=TCP DPT=22 DROP",
                    $"kivu-gw sshd[5120]: Failed password for {victim} from {relay} port 51022 ssh2",
                    $"kivu-fw kernel: [GHOST-BLOCK] IN=eth0 SRC={relay} DST=10.20.0.1 PROTO=TCP DPT=22 DROP",
                    $"kivu-gw sshd[4711]: User {victim} not allowed because account is locked"
                },
                "Après un confinement, on surveille : un attaquant bloqué revient souvent par une autre adresse. Le journal en direct le montre.",
                TimelineActor.Defense)
        };
    }
}


/// <summary>Every mission the game knows, in campaign order.</summary>
public static class MissionCatalog
{
    private static readonly List<IMissionDefinition> Definitions = new() { NightShiftMission.Instance, Missions.PhishingMission.Instance, Missions.WebScanMission.Instance, Missions.VpnMission.Instance, Missions.PrivilegeMission.Instance, Missions.LateralMission.Instance, Missions.ExfiltrationMission.Instance, Missions.ExamMission.Instance };

    public static IReadOnlyList<IMissionDefinition> All => Definitions;

    public static bool TryGet(string? id, out IMissionDefinition? definition)
    {
        definition = Definitions.FirstOrDefault(d => d.Id == id);
        return definition is not null;
    }
}
