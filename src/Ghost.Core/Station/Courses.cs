namespace Ghost.Core.Station;

/// <summary>A quiz question at the end of a lesson.</summary>
public sealed record QuizQuestion(string Text, IReadOnlyList<string> Options, int Answer, string Explanation);

/// <summary>
/// A lesson of the in-game course library. <see cref="Sections"/> are paragraphs; a paragraph starting with
/// "## " is a subheading. <see cref="Try"/> are commands that work in the desktop terminal.
/// </summary>
public sealed record Lesson(
    string Id, string Module, string Title, int Minutes, IReadOnlyList<string> Missions,
    IReadOnlyList<string> Sections, IReadOnlyList<string> Try, IReadOnlyList<string> KeyPoints, IReadOnlyList<QuizQuestion> Quiz);

/// <summary>
/// The course library: short lessons to read between missions, on the concepts the missions use (the analyst's job,
/// Linux, networks, logs, attacks seen from the defender's side, method). Each lesson names the missions where it
/// serves, offers commands to try on the station and ends with a quiz. Defense-oriented: attacks are described by
/// what they leave in the logs and how to detect and contain them.
/// </summary>
public static class Courses
{
    public static readonly string[] Modules = { "Fondamentaux", "Linux pour l'analyste", "Réseau", "Journaux", "Attaques vues de la défense", "Méthode" };

    private static QuizQuestion Q(string text, int answer, string explanation, params string[] options) => new(text, options, answer, explanation);

    public static IReadOnlyList<Lesson> All { get; } = new Lesson[]
    {
        // ---------- Fondamentaux ----------
        new("soc", "Fondamentaux", "Le métier d'analyste SOC", 4, new[] { "OP-01" },
            new[]
            {
                "Un SOC (centre des opérations de sécurité) surveille les systèmes d'une organisation jour et nuit. Les outils produisent des alertes ; l'analyste décide lesquelles comptent.",
                "## Trois niveaux",
                "Le niveau 1 trie : il lit l'alerte, vérifie qu'elle correspond à quelque chose de réel et l'escalade si besoin. Le niveau 2 enquête : il délimite l'incident, reconstruit la chronologie et propose le confinement. Le niveau 3 chasse ce que les alertes n'ont pas vu et améliore les détections.",
                "## Le réflexe de base",
                "Une alerte est une hypothèse, pas un fait. Avant de conclure, l'analyste cherche une deuxième source qui confirme : un autre journal, un autre outil, un autre horodatage. C'est la devise du poste : observe tout, ne suppose rien.",
                "## Le faux positif",
                "La plupart des alertes sont des faux positifs : un comportement normal qui ressemble à une attaque. Les reconnaître vite est une compétence aussi importante que repérer les vraies."
            },
            new[] { "cat ~/Documents/fiches/01-trier-une-alerte.md" },
            new[] { "Une alerte est une hypothèse à confirmer.", "Toujours chercher une deuxième source.", "Trier, enquêter, chasser : trois métiers complémentaires." },
            new[]
            {
                Q("Une alerte « échecs de connexion en rafale » tombe. Première chose à faire ?", 1, "On confirme d'abord dans la source : le journal dit-il la même chose que l'alerte ?",
                    "Bloquer immédiatement toutes les adresses", "Vérifier dans le journal que les échecs existent bien", "Fermer l'alerte, c'est sûrement un faux positif"),
                Q("Qu'est-ce qu'un faux positif ?", 0, "Le comportement est légitime mais il a déclenché une règle de détection.",
                    "Une alerte déclenchée par une activité légitime", "Une attaque que personne n'a détectée", "Une alerte effacée par l'attaquant"),
            }),
        new("cid", "Fondamentaux", "Confidentialité, intégrité, disponibilité", 3, Array.Empty<string>(),
            new[]
            {
                "La sécurité protège trois propriétés. La confidentialité : seules les bonnes personnes lisent l'information. L'intégrité : personne ne la modifie sans droit. La disponibilité : elle reste accessible quand on en a besoin.",
                "## Classer un incident",
                "Un vol de fichiers atteint la confidentialité. Une page web défigurée atteint l'intégrité. Un rançongiciel qui chiffre les serveurs atteint la disponibilité, et souvent la confidentialité quand les données sont aussi volées.",
                "## Pourquoi c'est utile",
                "Nommer la propriété touchée aide à choisir la réponse et à expliquer l'impact à un client qui n'est pas technicien. C'est aussi le premier paragraphe d'un bon rapport."
            },
            Array.Empty<string>(),
            new[] { "Trois propriétés : confidentialité, intégrité, disponibilité.", "Un incident peut en toucher plusieurs.", "Nommer l'impact aide à choisir la réponse." },
            new[]
            {
                Q("Des fichiers RH sont copiés vers un stockage externe. Quelle propriété est atteinte ?", 0, "Des personnes non autorisées peuvent lire ces fichiers : c'est la confidentialité.",
                    "Confidentialité", "Intégrité", "Disponibilité"),
                Q("Un site de vente est saturé et ne répond plus. Quelle propriété est atteinte ?", 2, "Le service n'est plus accessible : c'est la disponibilité.",
                    "Confidentialité", "Intégrité", "Disponibilité"),
            }),

        // ---------- Linux ----------
        new("linux-lire", "Linux pour l'analyste", "Se déplacer et lire des fichiers", 5, new[] { "OP-01" },
            new[]
            {
                "Sous Linux, tout est fichier, rangé dans une seule arborescence qui part de / (la racine). Ton dossier personnel est /home/<ton-compte>, abrégé ~.",
                "## Les commandes de base",
                "pwd affiche où tu es. ls liste un dossier (ls -l ajoute les droits, le propriétaire et la taille ; ls -a montre les fichiers cachés, ceux qui commencent par un point). cd change de dossier : cd .. remonte d'un niveau, cd ~ ramène chez toi.",
                "cat affiche un fichier entier, head ses premières lignes, tail les dernières, less permet de le parcourir. wc -l compte les lignes.",
                "## Où regarder",
                "Les journaux sont dans /var/log, la configuration dans /etc, les comptes dans /etc/passwd. Sur un serveur, connaître ces trois endroits suffit pour commencer presque toutes les enquêtes.",
                "## Les droits",
                "Dans ls -l, rwxr-x--- se lit par paquets de trois : le propriétaire peut lire, écrire, exécuter ; le groupe peut lire et exécuter ; les autres rien. Un fichier sensible lisible par tous est déjà une trouvaille."
            },
            new[] { "pwd", "ls -la ~", "cat ~/LISEZMOI.txt", "head -n 3 /var/log/journal/system.log", "wc -l /var/log/journal/system.log" },
            new[] { "/var/log, /etc, /home : les trois endroits à connaître.", "ls -la montre les fichiers cachés et les droits.", "head, tail et wc -l avant de tout lire." },
            new[]
            {
                Q("Quelle commande montre aussi les fichiers cachés ?", 1, "L'option -a affiche les fichiers dont le nom commence par un point.",
                    "ls -l", "ls -a", "cat -a"),
                Q("Où se trouvent habituellement les journaux d'un serveur Linux ?", 2, "Par convention, /var/log.",
                    "/etc", "/home", "/var/log"),
            }),
        new("linux-filtrer", "Linux pour l'analyste", "Filtrer : grep, cut, sort, uniq", 6, new[] { "OP-01", "OP-03" },
            new[]
            {
                "Un journal fait des milliers de lignes. L'analyste ne les lit pas : il les filtre.",
                "## grep",
                "grep motif fichier garde les lignes qui contiennent le motif. -i ignore la casse, -v inverse (garde les autres), -c compte, -n numérote, -o n'affiche que la partie trouvée, -r cherche dans tout un dossier. -A 2 et -B 2 montrent deux lignes de contexte après ou avant.",
                "## cut et awk",
                "cut -d ' ' -f 1 découpe chaque ligne aux espaces et garde le premier champ. awk '{print $NF}' affiche le dernier champ, $(NF-3) le quatrième en partant de la fin. Pratique quand la position d'une adresse varie d'une ligne à l'autre.",
                "## sort et uniq",
                "uniq -c compte les lignes identiques qui se suivent, d'où l'enchaînement classique : sort | uniq -c | sort -nr. Il donne un classement, du plus fréquent au plus rare. C'est la commande la plus utile du métier.",
                "## Exemple complet",
                "grep \"Failed password\" /var/log/auth.log | awk '{print $(NF-3)}' | sort | uniq -c | sort -nr | head -5 : les cinq adresses qui ont le plus échoué."
            },
            new[] { "grep -c warning /var/log/journal/system.log", "journalctl | awk '{print $5}' | sort | uniq -c | sort -nr", "grep -n -i signature /var/log/journal/system.log" },
            new[] { "Filtrer avant de lire.", "sort | uniq -c | sort -nr donne un classement.", "awk '{print $(NF-3)}' compte depuis la fin de la ligne." },
            new[]
            {
                Q("Que fait sort | uniq -c | sort -nr ?", 0, "On regroupe les lignes identiques, on les compte, puis on trie du plus grand au plus petit.",
                    "Classe les lignes de la plus fréquente à la plus rare", "Supprime les doublons et trie par ordre alphabétique", "Compte le nombre total de lignes"),
                Q("Quelle option de grep garde les lignes qui NE contiennent PAS le motif ?", 2, "-v inverse la sélection.",
                    "-c", "-o", "-v"),
            }),
        new("linux-enchainer", "Linux pour l'analyste", "Enchaîner : pipes, redirections, && et ||", 4, Array.Empty<string>(),
            new[]
            {
                "## Le pipe |",
                "a | b envoie la sortie de a à l'entrée de b. Chaque commande fait une chose, le pipe les assemble.",
                "## Les redirections",
                "> écrit la sortie dans un fichier (et l'écrase), >> l'ajoute à la fin, < lit un fichier comme entrée. 2>/dev/null fait taire les messages d'erreur. Écris tes résultats dans ton dossier : ce sont tes notes de travail.",
                "## Conditions",
                "a && b lance b seulement si a a réussi ; a || b lance b seulement si a a échoué ; a ; b lance les deux. Exemple : grep -q motif fichier && echo trouvé.",
                "## Bon réflexe",
                "Garde une trace de tes commandes : history les liste, !! relance la dernière, !3 la troisième. Dans un rapport, une preuve sans la commande qui l'a produite est difficile à vérifier."
            },
            new[] { "journalctl -p err > erreurs.txt && cat erreurs.txt", "echo \"piste : nul1d\" >> notes.txt ; cat notes.txt", "cat absent 2>/dev/null || echo introuvable", "history" },
            new[] { "| assemble des commandes simples.", "> écrase, >> ajoute.", "&& si succès, || si échec." },
            new[]
            {
                Q("Quelle redirection ajoute à la fin d'un fichier sans l'effacer ?", 1, ">> ajoute ; > remplace le contenu.",
                    ">", ">>", "<"),
                Q("Dans « a || b », quand b est-il lancé ?", 2, "|| signifie « sinon » : b ne s'exécute que si a échoue.",
                    "Toujours", "Si a réussit", "Si a échoue"),
            }),

        // ---------- Réseau ----------
        new("ip", "Réseau", "Adresses IP et plages privées", 4, new[] { "OP-01", "OP-04" },
            new[]
            {
                "Une adresse IPv4 s'écrit en quatre nombres de 0 à 255 : 203.0.113.47. Elle identifie une machine sur un réseau.",
                "## Privées ou publiques",
                "Trois plages sont réservées aux réseaux internes et ne circulent pas sur Internet : 10.0.0.0/8, 172.16.0.0/12 et 192.168.0.0/16. Une connexion depuis 10.20.0.41 vient donc de l'intérieur (bureau, VPN) ; une connexion depuis 198.51.100.176 vient de l'extérieur.",
                "## La notation /24",
                "10.20.0.0/24 veut dire « les 24 premiers bits sont fixes » : toutes les adresses de 10.20.0.0 à 10.20.0.255. Les notes de mission donnent souvent la plage du personnel ; tout ce qui en sort mérite un regard.",
                "## Adresses de documentation",
                "192.0.2.0/24, 198.51.100.0/24 et 203.0.113.0/24 sont réservées aux exemples. Le jeu les utilise pour les adresses « externes » : aucune ne correspond à une vraie machine."
            },
            new[] { "journalctl -u firewall" },
            new[] { "10.x, 172.16-31.x, 192.168.x : internes.", "Une /24 = 256 adresses.", "Comparer chaque source à la plage attendue." },
            new[]
            {
                Q("Laquelle de ces adresses est privée ?", 1, "10.0.0.0/8 est une plage privée.",
                    "203.0.113.47", "10.20.0.41", "198.51.100.176"),
                Q("Combien d'adresses contient une plage /24 ?", 2, "8 bits libres : 2⁸ = 256 adresses.",
                    "24", "128", "256"),
            }),
        new("ports", "Réseau", "Ports et protocoles courants", 4, new[] { "OP-01", "OP-02", "OP-04", "OP-06" },
            new[]
            {
                "Une adresse désigne une machine, un port désigne un service sur cette machine. Une connexion, c'est une adresse source, un port source, une adresse destination et un port destination.",
                "## À connaître par cœur",
                "22 SSH (administration à distance) · 25 SMTP (envoi d'e-mails) · 53 DNS (noms de domaine) · 80 HTTP et 443 HTTPS (web) · 88 Kerberos (authentification Windows) · 445 SMB (partages de fichiers Windows) · 1194 OpenVPN · 3389 RDP (bureau à distance Windows).",
                "## Ce que ça change pour l'analyste",
                "Un port ouvert est une porte. SSH, RDP ou SMB exposés sur Internet attirent les tentatives de connexion automatiques. Un poste de bureau qui parle en SMB à dix serveurs en une minute est suspect, même si chaque connexion est autorisée.",
                "## Sortant et entrant",
                "Le pare-feu de ton poste refuse les sorties par défaut. Une sortie bloquée répétée vers une adresse inconnue est souvent plus parlante qu'une entrée."
            },
            new[] { "journalctl -g BLOCK" },
            new[] { "Adresse = machine, port = service.", "22, 25, 53, 80/443, 88, 445, 3389 : les incontournables.", "Regarder aussi ce qui sort." },
            new[]
            {
                Q("Quel service écoute habituellement sur le port 22 ?", 0, "22 est le port de SSH.",
                    "SSH", "HTTP", "SMB"),
                Q("Un poste échange en SMB avec de nombreux serveurs. Quel port ?", 2, "SMB utilise le port 445.",
                    "25", "88", "445"),
            }),
        new("capture", "Réseau", "Lire une capture réseau", 5, new[] { "OP-03", "OP-07" },
            new[]
            {
                "Une capture enregistre les paquets qui passent sur un réseau. Chaque ligne donne l'heure, la source, la destination, le protocole, la taille et un résumé.",
                "## Filtrer avant tout",
                "Comme pour les journaux, on ne lit pas une capture : on la filtre. ip.addr==X garde ce qui concerne une adresse, ip.src==X ce qu'elle envoie, tcp.port==22 un service, && combine deux conditions, != exclut.",
                "## Les conversations",
                "Le tableau des conversations regroupe les paquets par paire source-destination-port. Une conversation avec des milliers de petits paquets en quelques minutes ressemble à une tentative automatique ; une conversation avec peu de paquets mais beaucoup d'octets sortants ressemble à un transfert de données.",
                "## Dans GHOST OS",
                "L'application Réseau reconstitue une capture à partir des journaux du dossier ouvert : chaque ligne de journal devient le paquet qui l'a provoquée. Compare ce que tu y vois avec ce que dit la console SIEM."
            },
            new[] { "capture" },
            new[] { "Filtrer par adresse, port, protocole.", "Beaucoup de petits paquets : automatisation.", "Peu de paquets mais gros volume sortant : transfert." },
            new[]
            {
                Q("Quel filtre garde le trafic SSH d'une seule adresse ?", 1, "On combine l'adresse et le port 22.",
                    "proto==http && ip.addr==X", "ip.addr==X && tcp.port==22", "tcp.port!=22"),
                Q("Une conversation : 4 paquets, 2 Go sortants vers un stockage en ligne. Hypothèse ?", 0, "Peu d'échanges, gros volume sortant : possible exfiltration.",
                    "Un transfert de données vers l'extérieur", "Une force brute", "Un scan de ports"),
            }),

        // ---------- Journaux ----------
        new("syslog", "Journaux", "Anatomie d'une ligne de journal", 4, new[] { "OP-01" },
            new[]
            {
                "Dec 19 01:15:46 kivu-gw sshd[3307]: Failed password for invalid user oracle from 192.0.2.127 port 40204 ssh2",
                "## Se lit de gauche à droite",
                "La date et l'heure (Dec 19 01:15:46), la machine (kivu-gw), le programme et son numéro de processus (sshd[3307]), puis le message. Le message est le seul champ libre : chaque programme écrit le sien.",
                "## Attention aux fuseaux",
                "Les serveurs écrivent souvent en UTC, les postes en heure locale. Avant de croiser deux journaux, vérifie qu'ils parlent de la même heure ; sinon la chronologie sera fausse.",
                "## Le journal de ton poste",
                "journalctl lit le journal système : -n 20 les vingt dernières lignes, -u firewall un seul programme, -p warning les avertissements et pire, -g motif une recherche, -r du plus récent au plus ancien."
            },
            new[] { "journalctl -n 5", "journalctl -p warning", "journalctl -u ghost-siem" },
            new[] { "Date, machine, programme[pid], message.", "Vérifier le fuseau avant de croiser.", "journalctl -u, -p, -g pour filtrer." },
            new[]
            {
                Q("Dans « sshd[3307] », que représente 3307 ?", 1, "C'est le numéro du processus (PID) qui a écrit la ligne.",
                    "Le port", "Le numéro de processus", "Le numéro de ligne"),
                Q("Avant de croiser deux journaux, que faut-il vérifier ?", 0, "Des fuseaux différents décalent toute la chronologie.",
                    "Qu'ils utilisent le même fuseau horaire", "Qu'ils ont la même taille", "Qu'ils viennent du même programme"),
            }),
        new("authlog", "Journaux", "auth.log et SSH", 5, new[] { "OP-01", "OP-05" },
            new[]
            {
                "/var/log/auth.log reçoit les authentifications : connexions SSH, sudo, changements de compte.",
                "## Les lignes clés",
                "« Failed password for X from A » : échec avec un compte existant. « Failed password for invalid user X » : le compte n'existe même pas, signe d'essais au hasard. « Accepted password » ou « Accepted publickey » : connexion réussie, par mot de passe ou par clé.",
                "## Le motif à repérer",
                "Une rafale d'échecs depuis une même adresse, puis un « Accepted » depuis cette même adresse : le mot de passe a été trouvé. Si le personnel se connecte normalement par clé, une réussite par mot de passe est déjà anormale.",
                "## sudo",
                "Les lignes « sudo: compte : ... COMMAND=... » montrent qui a exécuté quoi en tant qu'administrateur. Une commande inattendue lancée par un compte de service mérite toujours une explication."
            },
            new[] { "cat ~/Documents/fiches/02-lire-auth-log.md" },
            new[] { "invalid user : essais au hasard.", "Échecs puis réussite depuis la même adresse : compte compromis.", "sudo COMMAND= : qui a fait quoi en administrateur." },
            new[]
            {
                Q("200 échecs depuis 192.0.2.127, puis « Accepted password for sam from 192.0.2.127 ». Conclusion ?", 2, "La réussite après la rafale, depuis la même adresse, indique que le mot de passe de sam a été deviné.",
                    "Sam s'est trompé de mot de passe", "Rien d'anormal", "Le compte sam est probablement compromis"),
                Q("Que signifie « invalid user » ?", 0, "Le nom essayé ne correspond à aucun compte de la machine.",
                    "Le compte n'existe pas sur la machine", "Le compte est désactivé", "Le mot de passe est expiré"),
            }),
        new("weblog", "Journaux", "Journaux web (Apache)", 4, new[] { "OP-03" },
            new[]
            {
                "203.0.113.33 - - [19/Dec/2026:09:01:34 +0000] \"GET /admin HTTP/1.1\" 404 196 \"-\" \"Mozilla/5.0 …\"",
                "## Les champs",
                "L'adresse du client, la date, la requête (méthode, chemin, version), le code de réponse, la taille, la page d'origine et l'agent utilisateur (le logiciel qui a fait la requête).",
                "## Les codes",
                "2xx : réussi (200). 3xx : redirection. 4xx : erreur du client (404 introuvable, 403 interdit). 5xx : erreur du serveur. Une avalanche de 404 depuis une même adresse, sur des chemins comme /admin, /backup ou /.env, ressemble à une énumération automatique.",
                "## L'agent utilisateur",
                "Il se déclare lui-même, donc il peut mentir. Mais un outil d'énumération qui ne prend pas la peine de se déguiser se trahit souvent là. Le croiser avec le rythme des requêtes et le taux de 404 donne une conclusion solide."
            },
            new[] { "siem" },
            new[] { "Code 404 en rafale : énumération.", "Croiser adresse, chemins, rythme et agent.", "L'agent utilisateur peut mentir." },
            new[]
            {
                Q("Que signifie un code 404 ?", 1, "La ressource demandée n'existe pas.",
                    "Accès interdit", "Ressource introuvable", "Erreur du serveur"),
                Q("Une adresse fait 900 requêtes en 2 minutes, presque toutes en 404. Hypothèse ?", 0, "Un volume élevé de chemins inexistants signale une énumération automatique.",
                    "Une énumération automatique de chemins", "Un client mécontent", "Une panne du serveur"),
            }),
        new("windows", "Journaux", "Événements Windows", 5, new[] { "OP-06", "OP-08" },
            new[]
            {
                "Sur un domaine Windows, le contrôleur de domaine journalise les authentifications avec des numéros d'événement (EventID).",
                "## Les numéros à connaître",
                "4624 : ouverture de session réussie. 4625 : échec. 4672 : session avec privilèges spéciaux (administrateur). 4768 : ticket Kerberos initial demandé. 4769 : ticket de service Kerberos demandé. 7045 : nouveau service installé.",
                "## Le type de session",
                "Dans un 4624, LogonType précise comment : 2 au clavier, 3 par le réseau (partage de fichiers), 10 bureau à distance. Un compte de service qui ouvre des sessions de type 3 sur des dizaines de machines en peu de temps évoque un mouvement latéral.",
                "## Lire comme une chronologie",
                "Un 4624 type 3 depuis un poste, puis un 7045 sur la machine cible, c'est souvent quelqu'un qui installe un service à distance pour exécuter une commande. Les deux lignes ensemble racontent l'histoire ; séparées, elles semblent banales."
            },
            Array.Empty<string>(),
            new[] { "4624 réussite, 4625 échec, 4672 privilèges.", "LogonType 3 = réseau, 10 = bureau à distance.", "4624 type 3 + 7045 : exécution à distance probable." },
            new[]
            {
                Q("Quel EventID correspond à un échec d'ouverture de session ?", 1, "4625 = échec ; 4624 = réussite.",
                    "4624", "4625", "4769"),
                Q("Un compte ouvre des sessions LogonType 3 sur 30 serveurs en 5 minutes. Hypothèse ?", 2, "Des connexions réseau en série depuis un même compte évoquent un mouvement latéral.",
                    "Une mise à jour Windows", "Un utilisateur qui oublie son mot de passe", "Un mouvement latéral"),
            }),

        // ---------- Attaques vues de la défense ----------
        new("bruteforce", "Attaques vues de la défense", "Force brute et identifiants valides", 5, new[] { "OP-01", "OP-04" },
            new[]
            {
                "ATT&CK T1110 (Brute Force) : essayer beaucoup de mots de passe jusqu'à trouver le bon. T1078 (Valid Accounts) : utiliser ensuite ce compte, qui a l'air légitime.",
                "## Ce que ça laisse",
                "Une rafale d'échecs, souvent sur des noms courants (admin, test, oracle), depuis une ou quelques adresses ; puis une réussite. Après, l'activité du compte change : heures inhabituelles, nouvelles adresses, nouvelles commandes.",
                "## Détecter",
                "Une règle à seuil (plus de 20 échecs en 10 minutes depuis une adresse) attrape la rafale. Plus utile encore : une alerte sur toute réussite qui suit des échecs depuis la même source.",
                "## Contenir et prévenir",
                "Bloquer l'adresse, verrouiller le compte touché, changer son mot de passe, chercher ce qu'il a fait depuis. À terme : authentification par clé ou à deux facteurs, et pas de SSH exposé sans nécessité."
            },
            new[] { "cat ~/Documents/fiches/03-ecrire-une-regle.md" },
            new[] { "Rafale d'échecs puis réussite.", "Contenir : bloquer, verrouiller, réinitialiser, vérifier.", "Prévenir : clés, MFA, moins d'exposition." },
            new[]
            {
                Q("Après une force brute réussie, quelle mesure est la plus urgente ?", 0, "Le compte est entre de mauvaises mains : on coupe son accès avant tout.",
                    "Verrouiller le compte compromis et bloquer la source", "Écrire le rapport", "Supprimer les journaux pour libérer de l'espace"),
                Q("Quelle mesure empêche le mieux la force brute sur SSH ?", 2, "Sans mot de passe à deviner, la force brute ne sert plus à rien.",
                    "Changer le port de SSH", "Allonger la bannière d'accueil", "Imposer l'authentification par clé"),
            }),
        new("phishing", "Attaques vues de la défense", "Hameçonnage", 5, new[] { "OP-02", "OP-08" },
            new[]
            {
                "ATT&CK T1566 (Phishing) : un e-mail qui imite un expéditeur de confiance pour faire cliquer, ouvrir une pièce jointe ou saisir un mot de passe.",
                "## Lire les en-têtes",
                "Return-Path et Received disent d'où vient vraiment le message. SPF, DKIM et DMARC disent si le domaine l'autorise. Un domaine qui ressemble à celui de l'organisation (lumensante-rh.com au lieu de lumensante.org) est un signal fort, même si SPF passe : SPF valide le domaine de l'expéditeur, pas sa ressemblance.",
                "## Qui a reçu, qui a cliqué",
                "Le journal de messagerie dit qui a reçu le message. Le journal du proxy dit qui a visité le lien. Une requête POST vers le faux site signifie qu'un formulaire a été envoyé : probablement un mot de passe.",
                "## Contenir",
                "Bloquer le domaine au proxy, retirer le message des boîtes, réinitialiser les comptes qui ont soumis le formulaire, et remercier la personne qui a signalé : c'est grâce à elle qu'on a pu agir."
            },
            new[] { "siem" },
            new[] { "En-têtes : la vraie origine.", "Mail.log : qui a reçu ; proxy.log : qui a cliqué.", "POST vers le faux site : identifiants envoyés." },
            new[]
            {
                Q("SPF « pass » prouve-t-il que l'e-mail est légitime ?", 1, "SPF prouve seulement que le domaine expéditeur autorise ce serveur ; ce domaine peut être un sosie.",
                    "Oui, toujours", "Non, il valide seulement le domaine expéditeur, qui peut être un sosie", "Oui, si DKIM est absent"),
                Q("Dans proxy.log, quelle méthode montre qu'un formulaire a été envoyé ?", 0, "POST envoie des données ; GET affiche une page.",
                    "POST", "GET", "HEAD"),
            }),
        new("recon-web", "Attaques vues de la défense", "Reconnaissance d'un site web", 4, new[] { "OP-03" },
            new[]
            {
                "ATT&CK T1595 (Active Scanning) : avant d'attaquer, on explore. Sur un site web, cela prend la forme de milliers de requêtes vers des chemins devinés.",
                "## Ce que ça laisse",
                "Un pic de 404 dans le journal d'accès, une seule adresse ou un petit groupe, des chemins tirés d'une liste (admin, backup, wp-login, .git), un rythme régulier et rapide, souvent un agent utilisateur d'outil.",
                "## La question qui compte",
                "Parmi toutes ces requêtes, lesquelles ont répondu 200 ? Une seule page sensible trouvée (une sauvegarde, une console d'administration) change la gravité de l'incident.",
                "## Contenir",
                "Bloquer la source, retirer ou protéger ce qui a été trouvé, limiter le débit des requêtes. Et ajouter une règle qui alerte sur un taux de 404 anormal."
            },
            Array.Empty<string>(),
            new[] { "Pic de 404 depuis une source : exploration.", "Chercher les rares 200 au milieu des 404.", "Protéger ce qui a été découvert." },
            new[]
            {
                Q("Pendant une exploration, quelle ligne est la plus importante ?", 2, "Une réponse 200 sur un chemin sensible signifie que l'explorateur a trouvé quelque chose.",
                    "La première 404", "La dernière 404", "Une 200 sur /backup.zip"),
                Q("Quelle mesure réduit l'efficacité de l'exploration ?", 0, "Limiter le débit ralentit fortement les outils automatiques.",
                    "Limiter le nombre de requêtes par adresse", "Changer la couleur du site", "Désactiver les journaux"),
            }),
        new("privileges", "Attaques vues de la défense", "Élévation de privilèges", 5, new[] { "OP-05" },
            new[]
            {
                "ATT&CK T1548.003 : abuser d'une règle sudo trop large pour devenir administrateur. T1136 : créer un compte pour revenir plus tard.",
                "## Ce que ça laisse",
                "Dans auth.log, des lignes sudo avec COMMAND= inattendue, lancées par un compte de service. Dans le journal EDR, un processus parent légitime (sudo, un script de sauvegarde) qui lance un enfant inhabituel. Dans /etc/passwd, un compte apparu récemment.",
                "## Lire une règle sudoers",
                "« backup-svc ALL=(root) NOPASSWD: /usr/bin/awk » autorise ce compte à lancer awk en root sans mot de passe. Or awk peut exécuter d'autres commandes : la règle donne en pratique un accès root complet. Moins de droits, des commandes précises, jamais d'interpréteur.",
                "## Contenir",
                "Retirer la règle trop large, désactiver le compte créé, vérifier ce qui a été fait en root, et chercher d'autres moyens de persistance (tâches planifiées, services, clés SSH ajoutées)."
            },
            Array.Empty<string>(),
            new[] { "sudo COMMAND= inattendue : premier indice.", "Une règle sudo sur un interpréteur = root complet.", "Après l'élévation, chercher la persistance." },
            new[]
            {
                Q("Pourquoi autoriser awk en sudo est-il dangereux ?", 1, "awk peut lancer d'autres commandes : c'est donner root.",
                    "awk est lent", "awk peut exécuter d'autres commandes avec les droits root", "awk modifie les journaux"),
                Q("Après une élévation de privilèges, que faut-il chercher en plus ?", 0, "L'intrus cherche à revenir : comptes, services, tâches, clés.",
                    "Des mécanismes de persistance", "Des fautes d'orthographe", "Les mises à jour en attente"),
            }),
        new("lateral", "Attaques vues de la défense", "Mouvement latéral et exfiltration", 6, new[] { "OP-04", "OP-06", "OP-07" },
            new[]
            {
                "Une fois dans le réseau, l'intrus se déplace de machine en machine (T1021.002, partages SMB d'administration ; T1569.002, exécution via un service) puis emporte des données (T1567.002, vers un stockage en ligne).",
                "## Mouvement latéral",
                "Un compte qui ouvre des sessions réseau sur beaucoup de machines, des services installés à distance (7045), des connexions SMB depuis un poste utilisateur vers des serveurs. Le compte est valide ; c'est le comportement qui trahit.",
                "## Exfiltration",
                "Dans le proxy, des envois (POST, octets sortants élevés) vers un service de stockage, souvent découpés en morceaux de taille régulière pour passer sous les seuils (T1030). Hors des heures de travail, depuis un compte qui n'en a pas l'usage.",
                "## Contenir",
                "Isoler les machines touchées, désactiver le compte, bloquer la destination, puis mesurer ce qui est parti : c'est ce que le client demandera en premier."
            },
            new[] { "capture" },
            new[] { "Compte valide, comportement anormal.", "Envois réguliers et volumineux vers un stockage : exfiltration.", "Mesurer ce qui est parti." },
            new[]
            {
                Q("Des envois de 50 Mo exactement, toutes les 10 minutes la nuit, vers un stockage en ligne. Hypothèse ?", 2, "Des morceaux réguliers hors horaires évoquent une exfiltration découpée.",
                    "Une sauvegarde planifiée officielle, forcément", "Une mise à jour Windows", "Une exfiltration découpée pour passer sous les seuils"),
                Q("Quel événement Windows signale l'installation d'un service ?", 1, "7045 = nouveau service installé.",
                    "4624", "7045", "4625"),
            }),

        // ---------- Méthode ----------
        new("attack", "Méthode", "MITRE ATT&CK", 5, new[] { "OP-01", "OP-02", "OP-03", "OP-04", "OP-05", "OP-06", "OP-07", "OP-08" },
            new[]
            {
                "MITRE ATT&CK est une base publique qui décrit les comportements des attaquants observés dans de vrais incidents. Elle est rangée en tactiques (le but : accès initial, persistance, élévation de privilèges, mouvement latéral, exfiltration…) et en techniques (le moyen : T1110 force brute, T1566 hameçonnage…).",
                "## À quoi ça sert au défenseur",
                "Nommer précisément ce qu'on a vu, avec un identifiant que toute l'équipe et les clients comprennent. Vérifier pour chaque technique si on sait la détecter. Prévoir l'étape suivante : après un accès initial vient souvent une découverte, puis une élévation.",
                "## Dans GHOST OS",
                "Chaque rapport te demande les techniques observées. L'intranet (Applications → Intranet → ATT&CK) ouvre une fiche pour chaque technique rencontrée dans tes dossiers clos.",
                "Référence : attack.mitre.org"
            },
            new[] { "navigateur" },
            new[] { "Tactique = le but, technique = le moyen.", "Un identifiant commun pour toute l'équipe.", "Chercher l'étape suivante probable." },
            new[]
            {
                Q("Dans ATT&CK, « Persistance » est…", 0, "Une tactique : un objectif de l'attaquant, atteint par différentes techniques.",
                    "Une tactique", "Une technique", "Un logiciel"),
                Q("T1110 désigne…", 1, "T1110 = Brute Force.",
                    "L'hameçonnage", "La force brute", "L'exfiltration"),
            }),
        new("reponse", "Méthode", "Répondre à un incident", 5, new[] { "OP-01", "OP-08" },
            new[]
            {
                "Le guide NIST SP 800-61 découpe la réponse à incident en étapes : préparation ; détection et analyse ; confinement, éradication et restauration ; retour d'expérience.",
                "## Dans l'ordre",
                "Confirmer avant d'agir. Contenir avant d'éradiquer : on arrête la propagation (bloquer, isoler, verrouiller), puis on retire ce que l'intrus a laissé (comptes, services, fichiers), puis on remet en service.",
                "## Le périmètre du mandat",
                "Un analyste n'agit que dans ce que le client a autorisé par écrit. Une action hors mandat, même bien intentionnée, peut casser une preuve ou un service. Et on ne riposte jamais contre l'attaquant : on documente et on transmet.",
                "## La persistance d'abord",
                "Arrêter un processus malveillant qu'un service relance ne sert à rien : neutralise d'abord ce qui le relance (service, tâche planifiée), puis arrête-le."
            },
            new[] { "cat ~/Documents/fiches/04-rapport-incident.md" },
            new[] { "Confirmer, contenir, éradiquer, restaurer, apprendre.", "Rester dans le mandat ; ne jamais riposter.", "Neutraliser la persistance avant le processus." },
            new[]
            {
                Q("Un processus malveillant revient après chaque arrêt. Que faire d'abord ?", 1, "Tant que le mécanisme qui le relance existe, il reviendra.",
                    "L'arrêter plus vite", "Neutraliser le service qui le relance", "Redémarrer la machine"),
                Q("L'intrus est identifié. Peut-on se connecter à sa machine pour l'arrêter ?", 2, "Hors mandat et illégal : on documente, on bloque chez soi, on transmet.",
                    "Oui, si c'est rapide", "Oui, avec l'accord de l'équipe", "Non : on se défend chez soi et on transmet"),
            }),
        new("regles", "Méthode", "Écrire une règle de détection", 5, new[] { "OP-01", "OP-03" },
            new[]
            {
                "Une règle de détection transforme ce que tu as appris en alerte automatique pour la prochaine fois. Dans GHOST OS, une règle a un titre, des mots-clés et un seuil.",
                "## Une bonne règle",
                "Elle se déclenche sur l'attaque et pas sur l'activité normale. Trop large, elle noie l'équipe sous les faux positifs ; trop étroite, elle rate une variante. Teste-la sur des données réelles : la Garde de nuit sert à ça.",
                "## Exemple",
                "title: Force brute SSH · keywords: Failed password · threshold: 20. Elle ignore les quelques erreurs de frappe du personnel et attrape les rafales.",
                "## Pour aller plus loin",
                "Le format Sigma est le standard ouvert pour partager des règles entre outils. La logique est la même : où regarder, quoi chercher, à partir de quand alerter."
            },
            new[] { "cat ~/Documents/fiches/03-ecrire-une-regle.md" },
            new[] { "Déclencher sur l'attaque, pas sur le normal.", "Tester sur des données réelles.", "Sigma : le format standard." },
            new[]
            {
                Q("Une règle alerte 300 fois par jour, presque toujours à tort. Que faire ?", 0, "Un seuil plus juste ou des exclusions réduisent le bruit sans perdre l'attaque.",
                    "La rendre plus précise (seuil, exclusions)", "La garder telle quelle", "Supprimer toutes les règles"),
                Q("À quoi sert le seuil dans une règle de force brute ?", 2, "Le seuil sépare les erreurs humaines occasionnelles des rafales automatiques.",
                    "À choisir la couleur de l'alerte", "À compter les utilisateurs", "À ignorer les quelques échecs normaux"),
            }),
    };

    public static Lesson? Get(string id) => All.FirstOrDefault(l => l.Id == id);

    /// <summary>Lessons useful for a mission, in library order.</summary>
    public static IReadOnlyList<Lesson> For(string missionId) => All.Where(l => l.Missions.Contains(missionId)).ToArray();

    /// <summary>Records a quiz result; a lesson counts as learned when every answer is right. Returns true when it just became learned.</summary>
    public static bool Answer(OperatorProfile profile, Lesson lesson, IReadOnlyList<int> answers)
    {
        if (!profile.Lessons.Contains(lesson.Id)) profile.Lessons.Add(lesson.Id);
        var right = answers.Count == lesson.Quiz.Count && lesson.Quiz.Select((q, i) => q.Answer == answers[i]).All(x => x);
        if (!right || profile.LessonsMastered.Contains(lesson.Id)) return false;
        profile.LessonsMastered.Add(lesson.Id);
        return true;
    }

    /// <summary>Marks a lesson as opened (read).</summary>
    public static void Read(OperatorProfile profile, Lesson lesson)
    {
        if (!profile.Lessons.Contains(lesson.Id)) profile.Lessons.Add(lesson.Id);
    }
}
