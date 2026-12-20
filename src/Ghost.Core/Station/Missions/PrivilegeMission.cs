using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station.Missions;

/// <summary>
/// OP-05 "Racine": a service account with a too-generous sudo rule becomes root on a Linux server.
/// The operator reads sudo in auth.log, the EDR process tree and the sudoers file: which account, through which
/// allowed program, when root appeared, and what it left behind. Detection only: the log shows telemetry, not a recipe.
/// </summary>
public sealed class PrivilegeMission : IMissionDefinition
{
    public static readonly PrivilegeMission Instance = new();

    public string Id => "OP-05";
    public string Code => "OP-05";
    public string Title => "Racine";
    public MissionSide Side => MissionSide.Defense;
    public string Summary => "Un shell root apparaît sur un serveur sans qu'aucun administrateur l'ait ouvert. Remonte l'arbre des processus.";
    public IReadOnlyList<string> Requires => new[] { "OP-04" };

    private const string Auth = "/var/log/auth.log";
    private const string Edr = "/var/log/edr/process.log";
    private static readonly string[] Admins = { "amina", "basile", "celine", "dieudonne", "elodie" };
    private static readonly string[] Services = { "deploy", "ci-runner", "backup-svc", "app-sync" };
    private static readonly string[] Binaries = { "/usr/bin/find", "/usr/bin/awk", "/usr/bin/less", "/usr/bin/vim" };
    private static readonly string[] Backdoors = { "sysupdate", "kworker", "mysql-adm", "netsvc" };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var admins = random.Shuffle(Admins);
        var account = random.Pick(Services);
        var binary = random.Pick(Binaries);
        var backdoor = random.Pick(Backdoors);
        var taken = new HashSet<string>();
        var attacker = Address(random, taken);
        var relay = Address(random, taken);
        var office = Enumerable.Range(0, 3).Select(_ => "10.70.0." + N(random.Next(10, 99))).Distinct().ToArray();
        var pid = random.Next(2000, 9000);

        var auth = new List<(int, string)>();
        var edr = new List<(int, string)>();
        string Proc(string user, string login, int p, int parentPid, string parent, string process, string cmd) =>
            $"user={user} auid={login} pid={N(p)} ppid={N(parentPid)} parent={parent} process={process} cmd=\"{cmd}\"";

        // A normal day: administrators by key, the service account running its allowed maintenance commands.
        for (var i = 0; i < 16; i++)
        {
            var admin = random.Pick(admins);
            var at = 8 * 3600 + random.Next(0, 10 * 3600);
            auth.Add((at, $"sshd[{N(pid + i)}]: Accepted publickey for {admin} from {random.Pick(office)} port {N(random.Next(40000, 65000))} ssh2"));
            if (i % 3 == 0)
            {
                auth.Add((at + 40, $"sudo: {admin} : TTY=pts/{N(i % 4)} ; PWD=/home/{admin} ; USER=root ; COMMAND=/usr/bin/systemctl restart kasai-app"));
                edr.Add((at + 40, Proc("root", admin, pid + 500 + i, pid + 400 + i, "/usr/bin/sudo", "/usr/bin/systemctl", "systemctl restart kasai-app")));
            }
        }
        for (var i = 0; i < 6; i++)
        {
            var at = 2 * 3600 + i * 4 * 3600 + random.Next(0, 600);
            auth.Add((at, $"sudo: {account} : TTY=unknown ; PWD=/srv/kasai ; USER=root ; COMMAND={binary} /var/log/kasai -name *.gz -mtime +30"));
            edr.Add((at, Proc("root", account, pid + 700 + i, pid + 690 + i, "/usr/bin/sudo", binary, $"{binary[(binary.LastIndexOf('/') + 1)..]} /var/log/kasai -name *.gz -mtime +30")));
            edr.Add((at + 60 * 15, Proc("root", "-", pid + 800 + i, 1, "/usr/sbin/cron", "/usr/bin/logrotate", "logrotate /etc/logrotate.conf")));
        }

        // The incident: the service account logs in from outside, then a root shell appears under the allowed program.
        var login = 22 * 3600 + random.Next(0, 3600);
        auth.Add((login, $"sshd[{N(pid + 90)}]: Accepted password for {account} from {attacker} port {N(random.Next(30000, 65000))} ssh2"));
        var escalate = login + random.Next(90, 400);
        var shell = pid + 950;
        auth.Add((escalate, $"sudo: {account} : TTY=pts/3 ; PWD=/tmp ; USER=root ; COMMAND={binary} /tmp"));
        edr.Add((escalate, Proc("root", account, shell - 1, shell - 2, "/usr/bin/sudo", binary, $"{binary[(binary.LastIndexOf('/') + 1)..]} /tmp")));
        edr.Add((escalate + 1, Proc("root", account, shell, shell - 1, binary, "/bin/sh", "sh")));
        edr.Add((escalate + random.Next(20, 60), Proc("root", account, shell + 1, shell, "/bin/sh", "/usr/bin/id", "id")));
        var persist = escalate + random.Next(70, 200);
        edr.Add((persist, Proc("root", account, shell + 2, shell, "/bin/sh", "/usr/sbin/useradd", $"useradd -m -s /bin/bash {backdoor}")));
        edr.Add((persist + 9, Proc("root", account, shell + 3, shell, "/bin/sh", "/usr/sbin/usermod", $"usermod -aG sudo {backdoor}")));
        auth.Add((persist, $"useradd[{N(shell + 2)}]: new user: name={backdoor}, UID=1007, GID=1007, home=/home/{backdoor}, shell=/bin/bash"));
        // NULL: an empty file, created at 03:33:33 the night before, never opened.
        edr.Add((3 * 3600 + 33 * 60 + 33, $"user=nobody auid=- event=file_create path=/tmp/{Signature} size=0"));

        string Line(int s, string l) => $"Dec {(s >= 0 ? "19" : "18")} {Clock(s)} kasai-app {l}";
        string EdrLine(int s, string l) => $"Dec {(s >= 0 ? "19" : "18")} {Clock(s)} kasai-app edr: {l}";

        var passwd = "root:x:0:0:root:/root:/bin/bash\n" +
                     string.Concat(admins.Select((a, i) => $"{a}:x:{N(1000 + i)}:{N(1000 + i)}:Kasai Énergie:/home/{a}:/bin/bash\n")) +
                     $"{account}:x:998:998:compte de service:/srv/kasai:/bin/bash\n" +
                     $"{backdoor}:x:1007:1007::/home/{backdoor}:/bin/bash\n";
        var files = new[]
        {
            Brief("OPÉRATION RACINE\n" +
                  "L'EDR de Kasai Énergie a vu un shell root sur le serveur kasai-app cette nuit (19 déc.), sans administrateur connecté.\n" +
                  $"Tu as {Auth} (connexions et sudo), {Edr} (chaque processus lancé, avec son parent) et /etc/sudoers.d/.\n" +
                  "Trouve le compte, le programme autorisé qui a servi, l'heure, et ce qui a été laissé derrière.\n" +
                  "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve."),
            Notes("Dans le journal EDR : user = sous quel compte tourne le processus, auid = qui s'est connecté au départ,\n" +
                  "parent = le programme qui l'a lancé. Un shell (/bin/sh) dont le parent n'est pas un terminal mérite toujours une question.\n" +
                  "Les administrateurs se connectent par clé depuis 10.70.0.0/24."),
            Log(Auth, MissionKit.Log(auth, Line)),
            Log(Edr, MissionKit.Log(edr, EdrLine)),
            new OperationFile($"/etc/sudoers.d/{account}", "system", "analysts", 416,
                $"# Maintenance des journaux de kasai-app\n{account} ALL=(root) NOPASSWD: {binary}, /usr/bin/systemctl restart kasai-app\n"),
            new OperationFile("/etc/passwd", "system", "system", 420, passwd),
            new OperationFile($"/tmp/{Signature}", "nobody", "nogroup", 420, ""),
            Host("kasai-app")
        };

        var objectives = new[]
        {
            new OperationObjective("1", "Quel compte a obtenu les droits root ?", account, false, new[]
            {
                "Rappel : dans l'EDR, auid garde le compte qui s'est connecté, même quand le processus tourne en root.",
                "Piste : cherche les shells (/bin/sh) qui tournent en root, puis lis leur auid.",
                $"Démonstration : grep process=/bin/sh {Edr}"
            }),
            new OperationObjective("2", "Par quel programme autorisé dans sudo est-il passé (chemin complet) ?", binary, true, new[]
            {
                "Rappel : le parent d'un processus est le programme qui l'a lancé.",
                "Piste : regarde le parent du shell root, puis compare avec ce que sudoers autorise.",
                $"Démonstration : grep process=/bin/sh {Edr} | grep -oE 'parent=[^ ]+'"
            }),
            new OperationObjective("3", "À quelle heure (HH:MM:SS) le shell root est-il apparu ?", Clock(escalate + 1), true, new[]
            {
                "Rappel : l'heure est le troisième champ de la ligne.",
                "Piste : c'est la ligne du shell root dans l'EDR.",
                $"Démonstration : grep process=/bin/sh {Edr} | cut -d ' ' -f 3"
            }),
            new OperationObjective("4", "Quel compte a été créé pour revenir plus tard ?", backdoor, false, new[]
            {
                "Rappel : un attaquant qui devient root s'assure souvent de pouvoir revenir.",
                "Piste : cherche ce que le shell root a lancé ensuite, notamment la création d'un compte.",
                $"Démonstration : grep useradd {Edr}"
            })
        };

        var shellLine = edr.First(e => e.Item2.Contains("process=/bin/sh", StringComparison.Ordinal));
        var useradd = edr.First(e => e.Item2.Contains("useradd", StringComparison.Ordinal));
        return new OperationScenario("OP-05", "Racine",
            "Élévation de privilèges sur un serveur Linux fictif. Remonte l'arbre des processus.",
            new[] { "T1548.003 Abuse Elevation Control Mechanism: Sudo", "T1136.001 Create Account: Local Account" }, files, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = EdrLine(shellLine.Item1, shellLine.Item2),
                ["2"] = EdrLine(shellLine.Item1, shellLine.Item2),
                ["3"] = EdrLine(shellLine.Item1, shellLine.Item2),
                ["4"] = EdrLine(useradd.Item1, useradd.Item2)
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["account"] = account,
                ["binary"] = binary,
                ["backdoor"] = backdoor,
                ["attacker"] = attacker,
                ["relay"] = relay,
                ["login"] = Clock(login),
                ["root"] = Clock(escalate + 1),
                ["persist"] = Clock(persist),
                ["admins"] = string.Join(' ', admins),
                ["anomaly"] = Signature
            }
        };
    }

    public MissionBlueprint Build(ulong seed)
    {
        var scenario = Generate(seed);
        var f = scenario.Facts;
        string account = f["account"], binary = f["binary"], backdoor = f["backdoor"], attacker = f["attacker"], relay = f["relay"];
        var wrongAccounts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["root"] = "verrouiller root casserait le serveur. Coupe plutôt le compte qui a obtenu ces droits.",
            ["nobody"] = "compte système sans session ; rien ne le relie au shell root."
        };
        Wrong(wrongAccounts, f["admins"].Split(' '), "cet administrateur s'est connecté par clé depuis le bureau et n'a lancé que systemctl.");
        var wrongBackdoor = new Dictionary<string, string>(wrongAccounts, StringComparer.OrdinalIgnoreCase)
        {
            [account] = "déjà verrouillé. Regarde le journal en direct : qui se connecte maintenant ?"
        };
        var wrongBinaries = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["/usr/bin/systemctl"] = "la règle systemctl ne permet que « restart kasai-app » : elle n'a pas servi.",
            ["/usr/bin/sudo"] = "sudo lui-même est nécessaire aux administrateurs. C'est la règle trop large qu'il faut retirer.",
            ["/bin/sh"] = "c'est le résultat, pas la porte d'entrée. Quelle règle sudo a permis de l'obtenir ?"
        };

        return new MissionBlueprint(
            Id, Code, Title, Side, scenario,
            new MissionAlert("CRITIQUE", "Shell root sans terminal d'administrateur sur kasai-app", "EDR GHOST · règle LNX-ROOT-SHELL", f["root"],
                $"Un processus /bin/sh tourne en root et son parent est {binary}, lancé via sudo par un compte de service."),
            "Kasai Énergie",
            "Kasai Énergie, partenaire de GHOST, nous mandate pour établir comment un shell root est apparu sur kasai-app, " +
            "ce qui a été modifié et pour couper l'accès.",
            new[]
            {
                "Autorisé : lire les journaux, l'EDR et la configuration de kasai-app (lecture seule).",
                "Autorisé : verrouiller un compte, retirer une règle sudo.",
                "Interdit : toute action contre l'adresse de connexion ou ses services."
            },
            new[]
            {
                new TutorialStep("Lis d'abord le mandat.", "cat brief.txt", "Toujours le contexte avant les preuves.", new[] { "cat", "brief" }),
                new TutorialStep("Apprends à lire l'EDR.", "cat notes.txt", "user, auid, parent : trois champs qui racontent qui a fait quoi.", new[] { "cat", "notes" }),
                new TutorialStep("Regarde quelques processus.", $"head -n 5 {Edr}",
                    "Chaque ligne : le compte, le compte d'origine (auid), le parent, le programme, la commande.", new[] { "head", "process.log" }),
                new TutorialStep("Cherche les shells.", $"grep process=/bin/sh {Edr}",
                    "Un shell root dont le parent n'est ni un terminal ni sshd : c'est l'alerte. Lis auid (question 1) et l'heure (question 3).",
                    new[] { "grep", "/bin/sh" }),
                new TutorialStep("Lis la règle sudo du compte.", $"cat /etc/sudoers.d/{account}",
                    "NOPASSWD : ce programme peut être lancé en root sans mot de passe. Compare avec le parent du shell : question 2.",
                    new[] { "cat", "sudoers" }),
                new TutorialStep("Regarde ce que le shell a lancé ensuite.", $"grep pid= {Edr} | grep parent=/bin/sh",
                    "Les enfants du shell root : ce que l'attaquant a fait une fois root. Question 4.", new[] { "parent=/bin/sh" }),
                new TutorialStep("Vérifie que le compte existe vraiment.", "tail -n 2 /etc/passwd",
                    "Un compte apparu cette nuit, sans description : il a été créé pour revenir.", new[] { "tail", "passwd" })
            },
            new[]
            {
                new MissionAction("lock", "lock", "Verrouiller le compte",
                    "Verrouille le compte et ferme ses sessions.",
                    account, false, wrongAccounts,
                    "Dec 19 {clock} kasai-app sshd[4711]: User " + account + " not allowed because account is locked",
                    $"Compte {account} verrouillé, sessions fermées.")
                { Placeholder = "compte" },
                new MissionAction("revoke", "revoke", "Retirer la règle sudo",
                    "Retire le programme de la règle sudo trop large.",
                    binary, true, wrongBinaries,
                    "Dec 19 {clock} kasai-app ghost-ops: /etc/sudoers.d/" + account + " : " + binary + " removed (visudo -c OK)",
                    $"{binary} retiré de la règle sudo. Plus personne ne passe root par là.")
                { Placeholder = "programme (chemin)", Button = "Retirer" },
                new MissionAction("lock-2", "lock", "Verrouiller le compte créé",
                    "Quelqu'un se connecte avec le compte créé cette nuit. Lis le journal en direct.",
                    backdoor, false, wrongBackdoor,
                    "Dec 19 {clock} kasai-app sshd[5120]: User " + backdoor + " not allowed because account is locked",
                    $"Compte {backdoor} verrouillé. La porte de secours est fermée.")
                {
                    RevealedBy = "lock",
                    Placeholder = "compte",
                    Threat = "Dec 19 {clock} kasai-app sshd[5120]: Accepted password for " + backdoor + " from " + relay + " port {port} ssh2",
                    Reaction = "MIRA : Compte coupé… mais quelqu'un vient d'entrer avec le compte créé cette nuit, depuis une autre adresse. Ferme-le."
                }
            },
            "Dec 19 {clock} kasai-app edr: user=root auid=" + account + " parent=/bin/sh process=/usr/bin/cat cmd=\"cat /etc/shadow\"",
            new[]
            {
                new ReportChoice("sudo", $"Retirer {binary} de la règle sudo et n'autoriser que des commandes précises, sans shell possible.", true,
                    "Certains programmes savent lancer d'autres programmes : les autoriser en root, c'est autoriser un shell root."),
                new ReportChoice("backdoor", $"Supprimer le compte {backdoor} et chercher toute autre persistance (clés SSH, tâches planifiées).", true,
                    "Un attaquant root laisse rarement une seule porte."),
                new ReportChoice("password", $"Interdire la connexion par mot de passe pour {account} : un compte de service n'a pas besoin de session interactive.", true,
                    "Le compte de service s'est connecté par mot de passe depuis l'extérieur : il n'aurait jamais dû pouvoir."),
                new ReportChoice("rebuild", "Considérer le serveur comme compromis : le reconstruire depuis une image saine après collecte des preuves.", true,
                    "Root a eu la main : on ne peut plus faire confiance à ce que contient la machine."),
                new ReportChoice("deleteedr", "Désinstaller l'EDR, il a ralenti le serveur cette nuit.", false, "C'est lui qui a vu le shell root."),
                new ReportChoice("rootpw", "Changer seulement le mot de passe root.", false, "Root n'a jamais été utilisé par mot de passe : la porte était la règle sudo."),
                new ReportChoice("chmod", "Retirer les droits d'exécution de /bin/sh.", false, "Le système en a besoin partout. On corrige la règle, pas le shell."),
                new ReportChoice("admins", "Verrouiller tous les comptes administrateurs par précaution.", false,
                    "Ils n'ont rien fait d'anormal ; tu bloquerais l'équipe qui doit réparer.")
            },
            new[]
            {
                new ReportChoice("T1548.003", "T1548.003 Abuse Elevation Control Mechanism : Sudo", true, "Une règle sudo trop large a donné un shell root."),
                new ReportChoice("T1136.001", "T1136.001 Create Account : Local Account", true, $"Le compte {backdoor} a été créé pour revenir."),
                new ReportChoice("T1078", "T1078 Valid Accounts", true, $"L'entrée s'est faite avec le vrai mot de passe de {account}."),
                new ReportChoice("T1068", "T1068 Exploitation for Privilege Escalation", false, "Aucune faille logicielle : c'est une mauvaise configuration.")
            },
            new[]
            {
                new TimelineEntry(f["login"], $"Connexion de {account} par mot de passe depuis {attacker}.", TimelineActor.Attaquant),
                new TimelineEntry(f["root"], $"Shell root lancé par {binary} via sudo.", TimelineActor.Attaquant),
                new TimelineEntry(f["root"], "L'EDR lève l'alerte LNX-ROOT-SHELL.", TimelineActor.Systeme),
                new TimelineEntry(f["persist"], $"Création du compte {backdoor}, ajouté au groupe sudo.", TimelineActor.Attaquant),
                new TimelineEntry("+", $"Tu verrouilles {account}, retires la règle, puis fermes {backdoor} quand il sert.", TimelineActor.Defense)
            },
            new[]
            {
                $"grep 'user=root' {Edr} | grep process=/bin/sh",
                $"grep COMMAND= {Auth} | grep -v systemctl",
                $"grep parent=/bin/sh {Edr}",
                "cat /etc/sudoers.d/*"
            },
            new[]
            {
                Mira("L'EDR de Kasai Énergie vient de voir un shell root apparaître de nulle part. Personne de l'équipe n'est connecté.", MissionStage.Alerte),
                Echo("Chaque processus a un parent. Remonte la lignée et tu trouveras la porte.", MissionStage.Contrat),
                Sam("L'EDR note chaque processus. auid garde le compte d'origine, même après sudo. C'est ton fil.", MissionStage.Enquete),
                Mira("Root a créé un compte. Il faut fermer toutes les portes, pas seulement la première.", MissionStage.Action),
                Sam("Plus de shell root. Kasai doit savoir que la cause est une règle sudo, pas une faille.", MissionStage.Rapport),
                Echo("Le Miroir garde cette lignée de processus. Revois-la : c'est la même logique sur tous les systèmes.", MissionStage.Debrief)
            },
            new[]
            {
                new SkillDefinition("def.T1548", "Repérer une élévation de privilèges", "Élévation de privilèges", MissionSide.Defense),
                new SkillDefinition("def.T1136", "Repérer une persistance par compte", "Persistance", MissionSide.Defense),
                new SkillDefinition("base.process", "Lire un arbre de processus", "Fondamentaux", MissionSide.Defense)
            },
            new[]
            {
                "MITRE ATT&CK T1548.003 : attack.mitre.org/techniques/T1548/003",
                "ANSSI, « Recommandations de configuration d'un système GNU/Linux » (sudo)",
                "TryHackMe, room « Linux Forensics »"
            },
            "Le Miroir : remonte la lignée des processus, de la connexion au compte créé.")
        {
            KillChain = new[]
            {
                new KillChainPhase("root", "Shell root", 0, "L'attaquant était root sur kasai-app."),
                new KillChainPhase("creds", "Vol des empreintes", 8 * 60, "Il a lu /etc/shadow et les clés SSH des administrateurs."),
                new KillChainPhase("pivot", "Rebond interne", 16 * 60, "Il a utilisé les clés volées pour entrer sur d'autres serveurs."),
                new KillChainPhase("impact", "Arrêt de production", 25 * 60, "Il a arrêté la supervision des turbines.")
            },
            Anomaly = Signature,
            Chart = new AlertChartSpec(Edr, "user=root", "processus root / heure", 18, 60,
                "Le graphique compte les processus lancés en root par heure. La nuit, ce sont normalement les tâches planifiées."),
            QuietAlerts = new[] { ("INFO", "Mise à jour du noyau planifiée dimanche · close"), ("BAS", "Disque /var rempli à 78 % · assignée") },
            ActionsTitle = "Comptes et sudo",
            LiveStart = 23 * 3600,
            Reconstruction = Reconstruct(scenario)
        };
    }

    private static IReadOnlyList<ReplayStep> Reconstruct(OperationScenario scenario)
    {
        var f = scenario.Facts;
        var auth = Lines(scenario, Auth);
        var edr = Lines(scenario, Edr);
        var normalSudo = auth.Where(l => l.Contains("COMMAND=" + f["binary"] + " /var/log", StringComparison.Ordinal)).Take(1)
            .Concat(auth.Where(l => l.Contains("systemctl", StringComparison.Ordinal)).Take(1)).ToArray();
        var login = auth.First(l => l.Contains("Accepted password for " + f["account"], StringComparison.Ordinal));
        var sudo = auth.First(l => l.Contains("PWD=/tmp", StringComparison.Ordinal));
        var tree = edr.Where(l => l.Contains("auid=" + f["account"], StringComparison.Ordinal) && string.CompareOrdinal(l, 0, sudo, 0, 15) >= 0 && !l.Contains("logrotate", StringComparison.Ordinal)).ToArray();
        return new[]
        {
            new ReplayStep("journée", "Ce qui est normal ici",
                $"Les administrateurs redémarrent l'application ; {f["account"]} lance chaque nuit {f["binary"]} en root pour nettoyer les journaux.",
                "—", normalSudo, "Connais les usages légitimes de sudo : c'est par rapport à eux qu'une anomalie se voit.", TimelineActor.Systeme),
            new ReplayStep(f["login"], "Une session qui ne devrait pas exister",
                $"{f["account"]} est un compte de service. Il se connecte pourtant par mot de passe, depuis l'extérieur.",
                "T1078 Valid Accounts", new[] { login }, "Un compte de service avec une session interactive : signal immédiat.", TimelineActor.Attaquant),
            new ReplayStep(f["root"], "La règle sudo détournée",
                $"Le compte lance {f["binary"]} en root, comme l'autorise sudoers. Mais ce programme sait lancer d'autres programmes : un shell root apparaît.",
                "T1548.003 Sudo", new[] { sudo }.Concat(tree.Take(2)).ToArray(),
                "Un shell dont le parent est un utilitaire (find, awk, less, vim…) en root : la règle sudo est trop large.", TimelineActor.Attaquant),
            new ReplayStep(f["root"], "Il vérifie qui il est", "Premier réflexe une fois root : vérifier ses droits.",
                "Découverte", tree.Where(l => l.Contains("/usr/bin/id", StringComparison.Ordinal)).ToArray(),
                "Les enfants du shell suspect racontent la suite : grep parent=/bin/sh.", TimelineActor.Attaquant),
            new ReplayStep(f["persist"], "Une porte pour revenir", $"Il crée {f["backdoor"]} et l'ajoute au groupe sudo.",
                "T1136.001 Local Account", tree.Where(l => l.Contains("useradd", StringComparison.Ordinal) || l.Contains("usermod", StringComparison.Ordinal)).ToArray(),
                "useradd et usermod lancés par un shell root non administrateur : persistance.", TimelineActor.Attaquant),
            new ReplayStep("+", "Le SOC intervient",
                $"Tu verrouilles {f["account"]}, retires {f["binary"]} de sudoers ; l'attaquant revient avec {f["backdoor"]} depuis {f["relay"]}, tu le fermes.", "Confinement",
                new[]
                {
                    $"kasai-app sshd[4711]: User {f["account"]} not allowed because account is locked",
                    $"kasai-app sshd[5120]: Accepted password for {f["backdoor"]} from {f["relay"]} port 50112 ssh2",
                    $"kasai-app sshd[5120]: User {f["backdoor"]} not allowed because account is locked"
                },
                "Après avoir coupé l'entrée principale, vérifie les portes de secours : comptes créés, clés ajoutées.", TimelineActor.Defense)
        };
    }
}
