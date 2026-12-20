using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station;

public enum Verdict { Escalader, Clore }

/// <summary>One alert of the Night Watch: a few log lines, a context note, and the truth behind it.</summary>
public sealed record WatchCase(string Title, string Source, IReadOnlyList<string> Evidence, string Context, Verdict Truth, string Explanation, string Skill);

/// <summary>
/// "Garde de nuit": an endless SOC shift. Alerts arrive one after another; the operator escalates real incidents and
/// closes false positives. Three mistakes end the shift. Built from the patterns of OP-01 to OP-07, each with a
/// look-alike benign twin, so the only way to score is to read the evidence.
/// </summary>
public sealed class NightWatch
{
    public const int Lives = 3, BasePoints = 100, StreakBonus = 20, MaxCases = 500;
    private readonly ulong _seed;
    private readonly List<(WatchCase Case, Verdict Given, bool Right)> _history = new();

    public NightWatch(ulong seed)
    {
        _seed = seed;
        Current = Generate(seed, 0);
    }

    public WatchCase Current { get; private set; }
    public int Index => _history.Count;
    public int Score { get; private set; }
    public int Streak { get; private set; }
    public int BestStreak { get; private set; }
    public int Mistakes => _history.Count(h => !h.Right);
    public bool Over => Mistakes >= Lives || Index >= MaxCases;
    public IReadOnlyList<(WatchCase Case, Verdict Given, bool Right)> History => _history;

    /// <summary>Judges the current alert. Returns the explanation, then moves to the next alert.</summary>
    public (bool Right, string Explanation) Judge(Verdict verdict)
    {
        if (Over) return (false, "La garde est terminée.");
        var current = Current;
        var right = verdict == current.Truth;
        _history.Add((current, verdict, right));
        if (right)
        {
            Streak++;
            BestStreak = Math.Max(BestStreak, Streak);
            Score += BasePoints + StreakBonus * Math.Min(Streak - 1, 10);
        }
        else Streak = 0;
        if (!Over) Current = Generate(_seed, Index);
        return (right, current.Explanation);
    }

    private static readonly string[] People = { "awa", "bilal", "chloe", "david", "esther", "fatou", "gael", "hugo", "irene", "jonas" };

    /// <summary>The <paramref name="index"/>-th alert of the shift seeded by <paramref name="seed"/>. Deterministic.</summary>
    public static WatchCase Generate(ulong seed, int index)
    {
        var random = new DeterministicRandom(seed * 1_000_003UL + (ulong)index * 7919UL + 17UL);
        var taken = new HashSet<string>();
        var ip = Address(random, taken);
        var user = random.Pick(People);
        var at = random.Next(0, 6 * 3600);
        string T(int offset = 0) => Clock(at + offset);
        var real = random.Next(0, 2) == 0;
        switch (random.Next(0, 7))
        {
            case 0:
                return real
                    ? new WatchCase("Échecs SSH en rafale", "auth.log", new[]
                    {
                        $"{T()} gw sshd: Failed password for invalid user admin from {ip} port 40112 ssh2",
                        $"{T(2)} gw sshd: Failed password for invalid user test from {ip} port 40188 ssh2",
                        $"{T(3)} gw sshd: Failed password for {user} from {ip} port 40201 ssh2",
                        $"… {N(random.Next(30, 80))} échecs depuis {ip} en 4 minutes",
                        $"{T(250)} gw sshd: Accepted password for {user} from {ip} port 40377 ssh2"
                    }, "Le personnel se connecte par clé depuis 10.20.0.0/24.", Verdict.Escalader,
                        "Des dizaines de noms essayés depuis une adresse externe, puis un mot de passe accepté : intrusion probable (OP-01).", "def.T1110.001")
                    : new WatchCase("Échecs SSH en rafale", "auth.log", new[]
                    {
                        $"{T()} gw sshd: Failed publickey for {user} from 10.20.0.{N(random.Next(10, 99))} port 51112 ssh2",
                        $"{T(1)} gw sshd: Failed publickey for {user} from 10.20.0.{N(random.Next(10, 99))} port 51113 ssh2",
                        $"… 12 échecs, toujours le même compte, depuis le VPN du bureau",
                        $"{T(40)} gw sshd: Accepted publickey for {user} from 10.20.0.{N(random.Next(10, 99))} port 51140 ssh2"
                    }, "Ce matin, le service informatique a remplacé les clés SSH de tout le personnel.", Verdict.Clore,
                        "Un seul compte, depuis le bureau, par clé, après un changement de clés annoncé : une clé ancienne essayée en boucle, pas une attaque.", "def.T1110.001");
            case 1:
                return real
                    ? new WatchCase("E-mail signalé : « Votre colis est bloqué »", "passerelle mail", new[]
                    {
                        "From: \"Livraison\" <suivi@livraison-colis-express.example>",
                        "Authentication-Results: spf=pass; dkim=none; dmarc=none",
                        "Lien : texte « suivi.laposte » → https://colis-reglement.example/payer",
                        $"Remis à {N(random.Next(20, 60))} collaborateurs en 3 minutes"
                    }, "L'entreprise n'attend aucun colis de ce transporteur.", Verdict.Escalader,
                        "Lien déguisé vers un domaine de paiement inconnu, envoi massif : hameçonnage (OP-02).", "def.T1566")
                    : new WatchCase("E-mail signalé : « Votre colis est bloqué »", "passerelle mail", new[]
                    {
                        "From: \"Service achats\" <achats@entreprise.example>",
                        "Authentication-Results: spf=pass; dkim=pass; dmarc=pass",
                        "Lien : texte « Suivi de commande » → https://intranet.entreprise.example/achats/suivi",
                        "Remis à 1 collaborateur"
                    }, "Le service achats envoie ses suivis de commande depuis l'intranet.", Verdict.Clore,
                        "Expéditeur interne authentifié (DKIM et DMARC valides), lien vers l'intranet : légitime. Bon réflexe de signaler quand même.", "def.T1566");
            case 2:
                return real
                    ? new WatchCase("Pic d'erreurs 404", "access.log", new[]
                    {
                        $"{ip} - - \"GET /.env HTTP/1.1\" 404 196 \"-\" \"gobuster/3.6\"",
                        $"{ip} - - \"GET /backup.zip HTTP/1.1\" 404 196 \"-\" \"gobuster/3.6\"",
                        $"… {N(random.Next(60, 140))} chemins en 5 minutes",
                        $"{ip} - - \"GET /old/config.bak HTTP/1.1\" 200 4821 \"-\" \"gobuster/3.6\""
                    }, "Aucun audit de sécurité n'est prévu ce mois-ci.", Verdict.Escalader,
                        "Liste de chemins sensibles par un outil, et un fichier de configuration trouvé : balayage avec fuite (OP-03).", "def.T1595")
                    : new WatchCase("Pic d'erreurs 404", "access.log", new[]
                    {
                        $"{ip} - - \"GET /produits/ancienne-gamme HTTP/1.1\" 404 196 \"-\" \"Mozilla/5.0 (compatible; Moteur-Recherche/2.1)\"",
                        $"{ip} - - \"GET /produits/promo-2024 HTTP/1.1\" 404 196 \"-\" \"Mozilla/5.0 (compatible; Moteur-Recherche/2.1)\"",
                        "… 40 pages produits supprimées hier, une requête par minute",
                        $"{ip} - - \"GET /robots.txt HTTP/1.1\" 200 120 \"-\" \"Mozilla/5.0 (compatible; Moteur-Recherche/2.1)\""
                    }, "Hier, la boutique a supprimé son ancienne gamme de produits.", Verdict.Clore,
                        "Un robot d'indexation revisite des pages supprimées, lentement, en lisant robots.txt : bruit normal.", "def.T1595");
            case 3:
                return real
                    ? new WatchCase("Connexion VPN depuis l'étranger", "vpn.log", new[]
                    {
                        $"{T()} vpn: user={user} src={ip} country=BR auth=password mfa=none result=success assigned=10.50.8.{N(random.Next(100, 199))}",
                        $"{T(-7200)} vpn: user={user} src=192.0.2.{N(random.Next(10, 99))} country=CD auth=password mfa=none result=success",
                        $"… {N(random.Next(20, 50))} fichiers lus sur le partage finance dans la foulée"
                    }, "Registre des déplacements : personne à l'étranger cette semaine.", Verdict.Escalader,
                        "Le même compte en RDC puis au Brésil deux heures plus tard, sans MFA, puis des lectures massives : compte volé (OP-04).", "def.T1133")
                    : new WatchCase("Connexion VPN depuis l'étranger", "vpn.log", new[]
                    {
                        $"{T()} vpn: user={user} src={ip} country=FR auth=password mfa=ok result=success assigned=10.50.8.{N(random.Next(100, 199))}",
                        $"… 3 fichiers lus : /commercial/salon-paris/*.pdf"
                    }, $"Registre des déplacements : {user} au salon professionnel de Paris toute la semaine.", Verdict.Clore,
                        "Déplacement déclaré, MFA validé, fichiers en rapport avec la mission : connexion légitime.", "def.T1133");
            case 4:
                return real
                    ? new WatchCase("Shell root inattendu", "EDR", new[]
                    {
                        $"{T()} edr: user=root auid=deploy parent=/usr/bin/vim process=/bin/sh",
                        $"{T(30)} edr: user=root auid=deploy parent=/bin/sh process=/usr/sbin/useradd cmd=\"useradd -m support2\""
                    }, "deploy est un compte de service : il n'a pas de session interactive.", Verdict.Escalader,
                        "Un shell root dont le parent est un éditeur lancé via sudo, puis un compte créé : élévation et persistance (OP-05).", "def.T1548")
                    : new WatchCase("Shell root inattendu", "EDR", new[]
                    {
                        $"{T()} edr: user=root auid={user} parent=/usr/sbin/sshd process=/bin/bash",
                        $"{T(5)} edr: user=root auid={user} parent=/bin/bash process=/usr/bin/apt cmd=\"apt upgrade\""
                    }, $"Ticket de maintenance n° {N(random.Next(1000, 9999))} : {user} applique les correctifs ce soir.", Verdict.Clore,
                        "Un administrateur connu, via sshd, dans une fenêtre de maintenance déclarée : légitime.", "def.T1548");
            case 5:
                return real
                    ? new WatchCase("Sessions en NTLM", "security.log", new[]
                    {
                        $"SRV-FIN01 4624 LogonType=3 TargetUser=adm.{user} SourceHost=PC-ACCUEIL-03 Auth=NTLM",
                        $"SRV-RH01 4624 LogonType=3 TargetUser=adm.{user} SourceHost=PC-ACCUEIL-03 Auth=NTLM",
                        "SRV-RH01 7045 ServiceName=SysHelper2 ImagePath=C:\\Windows\\Temp\\syshelper2.exe"
                    }, "Le domaine utilise Kerberos ; les administrateurs travaillent depuis PC-ADMIN.", Verdict.Escalader,
                        "Compte admin depuis un poste de l'accueil, en NTLM, puis un service inconnu : mouvement latéral (OP-06).", "def.T1021")
                    : new WatchCase("Sessions en NTLM", "security.log", new[]
                    {
                        "SRV-IMPR 4624 LogonType=3 TargetUser=svc.scan SourceHost=COPIEUR-2E Auth=NTLM",
                        "… toutes les 15 minutes depuis 2019"
                    }, "Le copieur du 2e étage, ancien, ne sait parler que NTLM. Remplacement prévu.", Verdict.Clore,
                        "Un appareil ancien connu, un compte de service dédié, un rythme stable depuis des années : dette technique, pas attaque.", "def.T1021");
            default:
                return real
                    ? new WatchCase("Volume sortant anormal", "proxy.log", new[]
                    {
                        $"{T()} proxy: user={user} src=10.80.0.{N(random.Next(100, 199))} method=POST host=depot-libre.example bytes_out=52428800",
                        $"{T(31)} proxy: user={user} src=10.80.0.{N(random.Next(100, 199))} method=POST host=depot-libre.example bytes_out=52428800",
                        $"… {N(random.Next(20, 40))} envois identiques, à 4 h du matin"
                    }, "Aucun échange de fichiers externe n'est prévu.", Verdict.Escalader,
                        "Morceaux identiques vers un site de dépôt public en pleine nuit : exfiltration (OP-07).", "def.T1567")
                    : new WatchCase("Volume sortant anormal", "proxy.log", new[]
                    {
                        $"{T()} proxy: user={user} src=10.80.0.{N(random.Next(100, 199))} method=POST host=cms.entreprise.example path=/videos bytes_out=1843200000",
                        "… 1 envoi, 1,8 Go"
                    }, "Le reportage vidéo de la semaine est publié ce soir sur le CMS de l'entreprise.", Verdict.Clore,
                        "Un seul gros envoi vers le CMS interne, annoncé : usage normal.", "def.T1567");
        }
    }
}
