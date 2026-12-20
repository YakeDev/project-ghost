using System.Globalization;
using System.Text;
using Ghost.Core.Shell;
using Ghost.Core.World;

namespace Ghost.Core.Station;

/// <summary>One line of the station's system journal.</summary>
public sealed record JournalLine(TimeSpan At, string Unit, int Pid, string Priority, string Message);

/// <summary>One process of the station, as ps and the task manager show it.</summary>
public sealed record StationProcess(int Pid, string User, double Cpu, double Memory, string State, string Command, bool Hidden = false);

/// <summary>
/// The operator's own computer, outside any mission: a home folder with field guides and a few traces left by
/// the previous night-shift analyst, the system journal (journalctl), processes (ps, top) and shortcuts that open
/// station applications. Everything is generated; nothing reaches the host.
/// </summary>
public sealed class HomeStation
{
    private readonly CommandShell _shell;
    private readonly WorldShellFileSystem _fileSystem;

    public string User { get; }
    public string Host { get; }
    public string Home => "/home/" + User;
    public IReadOnlyList<JournalLine> Journal { get; }
    private readonly List<StationProcess> _processes;
    private readonly NullFinale? _finale;

    /// <summary>Processes running now (the intruder's disappears once stopped).</summary>
    public IReadOnlyList<StationProcess> Processes =>
        _finale is { Active: true, Stopped: false } || _finale is null ? _processes : _processes.Where(p => p.Pid != NullFinale.Pid).ToArray();

    /// <summary>Raised when a command asks the station to open an application (mission, missions, mail…).</summary>
    public event Action<string>? Route;

    public HomeStation(string callsign, IReadOnlyCollection<string> completedMissions, DateTime bootedAt, NullFinale? finale = null)
    {
        _finale = finale;
        var intrusion = finale is { Active: true } or { Done: true };
        var clean = OperatorCard.CleanCallsign(callsign).ToLowerInvariant().Replace('_', '-');
        User = clean.Length >= 2 ? clean : "operateur";
        Host = "poste-" + User;
        Journal = BuildJournal(completedMissions, intrusion);
        _processes = BuildProcesses();
        if (intrusion && finale is { Stopped: false })
            _processes.Insert(_processes.Count - 1, new(NullFinale.Pid, "siem", 7.9, 1.2, "S", NullFinale.Binary));
        var identity = new VirtualIdentity(User, "analysts");
        var nodes = new List<VirtualNode>();
        void Dir(string path, string owner = "root", int mode = 493) => nodes.Add(new(path, true, owner, owner == "root" ? "root" : "analysts", mode));
        void File(string path, string content, string owner = "root", int mode = 420) =>
            nodes.Add(new(path, false, owner, owner == "root" ? "root" : "analysts", mode, content));
        foreach (var d in new[] { "/", "/etc", "/var", "/var/log", "/var/log/journal", "/home", "/opt", "/opt/ghost" }) Dir(d);
        foreach (var d in new[] { Home, Home + "/Documents", Home + "/Documents/fiches", Home + "/.releve" }) Dir(d, User, 488);
        File("/etc/hostname", Host + "\n");
        File("/etc/os-release", "NAME=\"GHOST/OS\"\nVERSION=\"4.2 (Veille)\"\nID=ghost\nPRETTY_NAME=\"GHOST/OS 4.2\"\nHOME_URL=\"intranet://ghost\"\n");
        File("/etc/motd", "Poste d'analyste GHOST. Toute activité est journalisée.\nBac à sable : aucune connexion réelle ne sort de ce poste.\n");
        File("/opt/ghost/VERSION", "ghost-desktop 4.2.0\nghost-siem 3.8.1\nghsh 1.4\n");
        File("/var/log/journal/system.log", string.Join("\n", Journal.Select(l => Format(l, bootedAt))) + "\n", "root", 420);
        File(Home + "/LISEZMOI.txt", Readme, User);
        File(Home + "/Documents/raccourcis-terminal.txt", Shortcuts, User);
        File(Home + "/Documents/fiches/01-trier-une-alerte.md", Triage, User);
        File(Home + "/Documents/fiches/02-lire-auth-log.md", AuthLog, User);
        File(Home + "/Documents/fiches/03-ecrire-une-regle.md", Rule, User);
        File(Home + "/Documents/fiches/04-rapport-incident.md", Report, User);
        File(Home + "/.releve/note-precedente.txt", Previous, User, 384);
        if (intrusion)
        {
            foreach (var d in new[] { "/etc/systemd", "/etc/systemd/system", "/opt/ghost/plugins", "/opt/ghost/plugins/.cache" }) Dir(d);
            if (finale is { Quarantined: false }) File(NullFinale.Persistence, NullFinale.Service);
            File(NullFinale.Binary, "ELF 64 bits · non signé · chaîne trouvée : 0x4E554C4C\n", "root", 448);
            File("/etc/systemd/system/ghost-siem.service", "[Unit]\nDescription=Agent SIEM GHOST\n\n[Service]\nExecStart=/usr/bin/ghost-siem --agent\nRestart=always\nUser=siem\n");
        }
        _fileSystem = new WorldShellFileSystem(new VirtualFileSystem(nodes), identity, Home);
        _shell = new CommandShell(_fileSystem, FileCommands.All.Concat(TextCommands.All).Concat(Commands()));
        BootedAt = bootedAt;
    }

    public DateTime BootedAt { get; }

    public string WorkingDirectory => _shell.FileSystem?.WorkingDirectory ?? Home;

    /// <summary>The prompt, with the home folder shortened to ~ like bash.</summary>
    public string Prompt()
    {
        var wd = WorkingDirectory;
        if (wd == Home) wd = "~";
        else if (wd.StartsWith(Home + "/", StringComparison.Ordinal)) wd = "~" + wd[Home.Length..];
        return $"{User}@{Host}:{wd}$";
    }

    public IReadOnlyCollection<string> CommandNames => _shell.CommandNames;

    public IReadOnlyList<ShellEntry> VisiblePaths()
    {
        var (result, entries) = _fileSystem.Walk("/");
        return result.IsSuccess ? entries : Array.Empty<ShellEntry>();
    }

    /// <summary>Installed system version, shown by ghostfetch.</summary>
    public string Version { get; set; } = SystemProgress.BaseVersion;

    /// <summary>Raised when a command reveals something hidden on the machine (see SystemProgress.Discovery).</summary>
    public event Action<string>? Discovered;

    public ShellResult Execute(string? input)
    {
        var result = _shell.Execute(input);
        if (SystemProgress.Discovery(input ?? "", result.Output) is { } found) Discovered?.Invoke(found);
        return result;
    }

    // ---------- commands ----------

    private IEnumerable<IShellCommand> Commands()
    {
        yield return new DelegateCommand("journalctl", "journalctl [-n N] [-u unité] [-p err|warning] [-g motif] [-r]", JournalCtl);
        yield return new DelegateCommand("ps", "ps [aux]", Ps);
        yield return new DelegateCommand("top", "top  (instantané des processus)", _ => ShellResult.Ok(Top()));
        yield return new DelegateCommand("kill", "kill <pid>", Kill);
        if (_finale is not null)
        {
            yield return new DelegateCommand("enquete", "enquete  (état de l'incident sur ton poste)", _ =>
                _finale.Active || _finale.Done ? ShellResult.Ok(_finale.Status()) : ShellResult.Ok("Aucun incident ouvert sur ce poste."));
            yield return new DelegateCommand("signaler", "signaler <n°> <réponse>", i => _finale.Report(i.Arguments));
            yield return new DelegateCommand("indice", "indice <n°>", i => _finale.Hint(i.Arguments));
            yield return new DelegateCommand("quarantaine", "quarantaine <chemin>", i => _finale.Quarantine(i.Arguments));
        }
        yield return new DelegateCommand("ghostfetch", "ghostfetch  (résumé du poste)", _ => ShellResult.Ok(Fetch()));
        yield return new DelegateCommand("neofetch", "neofetch  (résumé du poste)", _ => ShellResult.Ok(Fetch()));
        foreach (var (name, route, what) in new[]
        {
            ("mission", "continue", "ouvre ou reprend la mission en cours"),
            ("missions", "missions", "ouvre la liste des missions"),
            ("messagerie", "mail", "ouvre la messagerie"),
            ("notes", "notes", "ouvre le bloc-notes"),
            ("taches", "tasks", "ouvre le gestionnaire de tâches"),
            ("navigateur", "browser", "ouvre l'intranet GHOST"),
            ("siem", "siem", "ouvre la console SIEM"),
            ("cours", "courses", "ouvre la bibliothèque de cours"),
            ("capture", "network", "ouvre l'analyseur réseau"),
        })
            yield return new DelegateCommand(name, $"{name}  ({what})", i =>
            {
                if (i.Arguments.Count > 0) return ShellResult.Fail(ShellStatus.InvalidArguments, $"usage: {name}");
                Route?.Invoke(route);
                return ShellResult.Ok($"{what[0].ToString().ToUpperInvariant()}{what[1..]}…");
            });
    }

    private ShellResult JournalCtl(ShellInvocation invocation)
    {
        const string usage = "usage: journalctl [-n N] [-u unité] [-p err|warning] [-g motif] [-r]";
        var args = invocation.Arguments;
        IEnumerable<JournalLine> lines = Journal;
        var count = int.MaxValue;
        var reverse = false;
        for (var i = 0; i < args.Count; i++)
        {
            string Next() => i + 1 < args.Count ? args[++i] : "";
            switch (args[i])
            {
                case "-n" or "--lines":
                    if (!int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out count) || count <= 0)
                        return ShellResult.Fail(ShellStatus.InvalidArguments, usage);
                    break;
                case "-u" or "--unit":
                    var unit = Next().Replace(".service", "", StringComparison.Ordinal);
                    if (unit.Length == 0) return ShellResult.Fail(ShellStatus.InvalidArguments, usage);
                    lines = lines.Where(l => l.Unit == unit);
                    break;
                case "-p" or "--priority":
                    var level = Next();
                    var rank = Rank(level);
                    if (rank < 0) return ShellResult.Fail(ShellStatus.InvalidArguments, "journalctl : priorité attendue : err, warning, notice ou info.");
                    lines = lines.Where(l => Rank(l.Priority) <= rank);
                    break;
                case "-g" or "--grep":
                    var pattern = Next();
                    if (pattern.Length == 0) return ShellResult.Fail(ShellStatus.InvalidArguments, usage);
                    lines = lines.Where(l => l.Message.Contains(pattern, StringComparison.OrdinalIgnoreCase));
                    break;
                case "-r" or "--reverse": reverse = true; break;
                case "-b" or "--no-pager" or "-e": break;
                case "-f" or "--follow":
                    return ShellResult.Fail(ShellStatus.InvalidArguments, "journalctl -f : le suivi en direct n'existe pas ici. Relance la commande, ou utilise -n 20.");
                default: return ShellResult.Fail(ShellStatus.InvalidArguments, usage);
            }
        }
        var list = lines.ToList();
        if (count < list.Count) list = list.Skip(list.Count - count).ToList();
        if (reverse) list.Reverse();
        if (list.Count == 0) return ShellResult.Ok("-- Aucune entrée --");
        return ShellResult.Ok(string.Join("\n", list.Select(l => Format(l, BootedAt))));
    }

    private static int Rank(string priority) => priority switch
    {
        "emerg" or "0" => 0, "alert" or "1" => 1, "crit" or "2" => 2, "err" or "3" => 3, "warning" or "4" => 4,
        "notice" or "5" => 5, "info" or "6" => 6, "debug" or "7" => 7, _ => -1
    };

    private ShellResult Ps(ShellInvocation invocation)
    {
        var all = invocation.Arguments.Count == 1 && invocation.Arguments[0] is "aux" or "-ef" or "-e" or "ax" or "-aux";
        if (invocation.Arguments.Count > 0 && !all) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage: ps [aux]");
        var sb = new StringBuilder();
        if (all)
        {
            sb.Append("USER        PID %CPU %MEM STAT COMMAND");
            foreach (var p in Processes)
                sb.Append('\n').Append(string.Create(CultureInfo.InvariantCulture, $"{p.User,-10} {p.Pid,4} {p.Cpu,4:0.0} {p.Memory,4:0.0} {p.State,-4} {p.Command}"));
        }
        else
        {
            sb.Append("  PID TTY      CMD");
            foreach (var p in Processes.Where(p => p.User == User))
                sb.Append('\n').Append($"{p.Pid,5} pts/0    {p.Command.Split(' ')[0]}");
        }
        return ShellResult.Ok(sb.ToString());
    }

    private string Top()
    {
        var sb = new StringBuilder();
        var up = DateTime.Now - BootedAt;
        sb.Append(CultureInfo.InvariantCulture, $"top - {DateTime.Now:HH:mm:ss} up {(int)up.TotalMinutes} min,  1 utilisateur,  charge : 0,42 0,38 0,31\n");
        sb.Append(CultureInfo.InvariantCulture, $"Tâches : {Processes.Count} au total, 1 en cours, {Processes.Count(p => p.State.StartsWith('Z'))} zombie\n");
        sb.Append("  PID USER       %CPU %MEM COMMAND");
        foreach (var p in Processes.OrderByDescending(p => p.Cpu).Take(10))
            sb.Append('\n').Append(string.Create(CultureInfo.InvariantCulture, $"{p.Pid,5} {p.User,-10} {p.Cpu,4:0.0} {p.Memory,4:0.0} {p.Command}"));
        return sb.ToString();
    }

    private ShellResult Kill(ShellInvocation invocation)
    {
        var args = invocation.Arguments.Where(a => !a.StartsWith('-')).ToArray();
        if (args.Length != 1 || !int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
            return ShellResult.Fail(ShellStatus.InvalidArguments, "usage: kill <pid>");
        if (_finale?.Kill(pid) is { } stopped) return stopped;
        var process = Processes.FirstOrDefault(p => p.Pid == pid);
        if (process is null) return ShellResult.Fail(ShellStatus.NotFound, $"kill : ({pid}) - processus inexistant");
        if (process.Hidden)
            return ShellResult.Fail(ShellStatus.PermissionDenied, $"kill : ({pid}) - le processus est déjà terminé (zombie). Son parent ne l'a jamais récupéré. Note son nom : quelqu'un l'a lancé.");
        return ShellResult.Fail(ShellStatus.PermissionDenied, $"kill : ({pid}) - opération non permise : ce service protège le poste.");
    }

    private string Fetch()
    {
        var up = DateTime.Now - BootedAt;
        string[] logo = { "   ▄▄▄▄▄▄   ", "  █ ▄▄▄▄ █  ", "  █ █  █ █  ", "  █ ▀▀▀▀ █  ", "  █ ▄ ▄▄ █  ", "  ▀▀ ▀▀ ▀▀  " };
        string[] info =
        {
            $"{User}@{Host}", new string('-', User.Length + Host.Length + 1),
            $"Système : GHOST/OS {Version} ({SystemProgress.Updates.LastOrDefault(u => u.Version == Version)?.Title ?? "Veille"})", "Noyau : 6.12-ghost", $"Activité : {(int)up.TotalMinutes} min",
            "Shell : ghsh 1.4", "Terminal : ghost-term", "Mémoire : 4 812 Mo / 32 768 Mo"
        };
        var lines = new List<string>();
        for (var i = 0; i < info.Length; i++) lines.Add((i < logo.Length ? logo[i] : new string(' ', 12)) + "  " + info[i]);
        return string.Join("\n", lines);
    }

    // ---------- content ----------

    private string Format(JournalLine line, DateTime bootedAt)
    {
        var at = bootedAt.Date + line.At;
        string[] months = { "janv.", "févr.", "mars", "avr.", "mai", "juin", "juil.", "août", "sept.", "oct.", "nov.", "déc." };
        return $"{months[at.Month - 1]} {at.Day:00} {at:HH:mm:ss} {Host} {line.Unit}[{line.Pid}]: {line.Message}";
    }

    private static List<JournalLine> BuildJournal(IReadOnlyCollection<string> completed, bool intrusion = false)
    {
        var t = new TimeSpan(0, 58, 2);
        TimeSpan Step(int seconds) => t = t.Add(TimeSpan.FromSeconds(seconds));
        var lines = new List<JournalLine>
        {
            new(Step(0), "kernel", 0, "info", "Linux version 6.12-ghost (GHOST/OS 4.2)"),
            new(Step(0), "kernel", 0, "info", "Secure Boot: activé · TPM 2.0 présent"),
            new(Step(1), "systemd", 1, "info", "Montage du disque chiffré (AES-256-XTS)… fait."),
            new(Step(1), "systemd", 1, "info", "Démarrage du journal système."),
            new(Step(2), "firewall", 402, "info", "Politique chargée : refuser par défaut, 3 règles sortantes."),
            new(Step(1), "ghost-tunnel", 517, "info", "Tunnel vers le réseau GHOST établi (23 ms)."),
            new(Step(3), "ghost-siem", 812, "info", "Agent démarré, 4 sources synchronisées."),
            new(Step(0), "ghost-siem", 812, "warning", "Source « pare-feu » en retard de 42 s, rattrapage."),
            new(Step(5), "sshd", 611, "info", "Écoute désactivée sur ce poste (politique d'analyste)."),
            new(Step(4), "systemd-logind", 690, "info", "Nouvelle session de l'opérateur."),
            new(Step(2), "ghost-desktop", 1204, "info", "Session graphique prête."),
            new(Step(61), "ghost-update", 1330, "notice", "GHOST/OS 4.2 à jour. Prochaine vérification dans 24 h."),
            new(Step(312), "kernel", 0, "warning", "audit: binaire non signé « nul1d » refusé (pid 4141, parent 1)."),
            new(Step(1), "kernel", 0, "err", "audit: pid 4141 : signature 4E 55 4C 4C, origine inconnue."),
            new(Step(2), "ghost-siem", 812, "notice", "Événement transmis à l'équipe de veille (priorité basse)."),
        };
        foreach (var id in completed.OrderBy(x => x, StringComparer.Ordinal))
            lines.Add(new(Step(600), "ghost-siem", 812, "info", $"Dossier {id} clos et archivé par l'opérateur."));
        if (intrusion) lines.AddRange(NullFinale.Journal(Step));
        return lines;
    }

    private List<StationProcess> BuildProcesses() => new()
    {
        new(1, "root", 0.0, 0.1, "Ss", "/sbin/init"),
        new(402, "root", 0.1, 0.2, "Ss", "firewalld --policy=deny"),
        new(517, "root", 0.3, 0.4, "Ss", "ghost-tunnel --isolé"),
        new(611, "root", 0.0, 0.1, "Ss", "sshd -D (écoute désactivée)"),
        new(690, "root", 0.0, 0.1, "Ss", "systemd-logind"),
        new(812, "siem", 2.4, 3.1, "Sl", "ghost-siem --agent"),
        new(1204, User, 4.8, 6.2, "Sl", "ghost-desktop"),
        new(1288, User, 0.6, 1.4, "S", "ghost-mail"),
        new(1330, "root", 0.0, 0.2, "S", "ghost-update --timer"),
        new(1402, User, 0.2, 0.3, "Ss", "ghsh"),
        new(4141, "?", 0.0, 0.0, "Z", "[nul1d] <defunct>", Hidden: true),
    };

    private const string Readme =
        "Bienvenue sur ton poste.\n\n" +
        "Ce dossier est le tien : tu peux y écrire (echo … > fichier, tee, cp).\n" +
        "Les fiches réflexes sont dans Documents/fiches. Lis-les avec cat ou less.\n\n" +
        "Commandes utiles ici :\n" +
        "  mission        reprend la mission en cours\n" +
        "  journalctl     journal du système (-n 20, -p warning, -u ghost-siem)\n" +
        "  ps aux, top    processus du poste\n" +
        "  ghostfetch     résumé du poste\n" +
        "  man <cmd>      aide d'une commande\n\n" +
        "Règle d'or : observe tout, ne suppose rien.\n";

    private const string Shortcuts =
        "Tab        complète une commande ou un chemin\n" +
        "↑ / ↓      rappelle les commandes précédentes\n" +
        "Ctrl+A/E   début / fin de ligne\n" +
        "Ctrl+U/K   coupe avant / après le curseur\n" +
        "Ctrl+W     coupe le mot précédent\n" +
        "Ctrl+L     efface l'écran (ou : clear)\n" +
        "Ctrl+C     abandonne la ligne\n" +
        "!!         relance la dernière commande ; !3 la troisième\n" +
        "cmd > f    écrit la sortie dans f ; >> ajoute à la fin\n" +
        "a && b     lance b si a réussit ; a || b sinon\n";

    private const string Triage =
        "# Trier une alerte en 5 minutes\n\n" +
        "1. Lis l'alerte : quoi, où, depuis quand, quelle gravité.\n" +
        "2. Confirme dans les journaux : la source dit-elle la même chose ?\n" +
        "3. Délimite : quelle machine, quel compte, quelle adresse ?\n" +
        "4. Décide : faux positif, incident à suivre, incident à contenir.\n" +
        "5. Écris ce que tu as vu avant d'agir : l'heure, la commande, le résultat.\n";

    private const string AuthLog =
        "# Lire /var/log/auth.log\n\n" +
        "Échecs :        grep \"Failed password\" /var/log/auth.log\n" +
        "Par adresse :   grep \"Failed password\" /var/log/auth.log | awk '{print $(NF-3)}' | sort | uniq -c | sort -nr\n" +
        "Réussites :     grep \"Accepted\" /var/log/auth.log\n" +
        "Un échec suivi d'une réussite depuis la même adresse mérite toujours un second regard.\n";

    private const string Rule =
        "# Écrire une règle de détection\n\n" +
        "title: Force brute SSH\n" +
        "keywords: Failed password\n" +
        "threshold: 20\n\n" +
        "Une bonne règle déclenche sur l'attaque, pas sur le lundi matin. Teste-la sur la Garde de nuit.\n";

    private const string Report =
        "# Rapport d'incident\n\n" +
        "Résumé (3 lignes) · Chronologie (heure, fait, preuve) · Périmètre · Actions menées · Recommandations.\n" +
        "Chaque affirmation renvoie à une preuve. Pas de preuve : écris « non confirmé ».\n";

    private const string Previous =
        "Relève — note de l'analyste de nuit précédent\n\n" +
        "Le poste est propre, les mises à jour passent. Un détail quand même :\n" +
        "le noyau a refusé un binaire non signé au démarrage. Nom bizarre, « nul1d ».\n" +
        "Je l'ai signalé, priorité basse. Regarde journalctl -p err si tu as cinq minutes.\n" +
        "Et si tu croises encore 4E 55 4C 4C quelque part, note-le. J'ai l'impression de le voir partout.\n";
}
