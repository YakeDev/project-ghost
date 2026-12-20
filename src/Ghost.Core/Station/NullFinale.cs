using Ghost.Core.Shell;

namespace Ghost.Core.Station;

/// <summary>
/// The last night: once every case is closed, NULL plants a fake SIEM extension on the operator's own station.
/// The operator investigates their machine with the ordinary tools (journalctl, ps, cat, grep), proves three facts,
/// neutralises the persistence then the process. Defense only: the intruder is never contacted or attacked back.
/// State lives in the profile, so the finale survives a restart.
/// </summary>
public sealed class NullFinale
{
    public const int Pid = 6660;
    public const string Persistence = "/etc/systemd/system/ghost-siem-plugin.service";
    public const string Binary = "/opt/ghost/plugins/.cache/nul1d";
    public const string Relay = "198.51.100.66";

    public sealed record Question(string Id, string Text, string Answer, string Hint);

    public static IReadOnlyList<Question> Questions { get; } = new Question[]
    {
        new("1", "Quel processus suspect tourne sur ton poste ? (son PID)", Pid.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "Liste tous les processus, même ceux des autres comptes : ps aux."),
        new("2", "Quel fichier le relance à chaque démarrage ? (chemin complet)", Persistence,
            "Le journal dit qui l'a démarré : journalctl -g plugin. Les services vivent dans /etc/systemd/system."),
        new("3", "Vers quelle adresse tente-t-il de sortir ?", Relay,
            "Le pare-feu journalise ce qu'il bloque : journalctl -u firewall."),
    };

    private readonly OperatorProfile _profile;

    public NullFinale(OperatorProfile profile) => _profile = profile;

    /// <summary>Every case is closed: the finale can begin.</summary>
    public static bool Available(OperatorProfile profile) => MissionCatalog.All.All(d => profile.Completed(d.Id));

    public bool Active => _profile.FinaleStage == 1;
    public bool Done => _profile.FinaleStage == 2;
    public bool Found(string step) => _profile.FinaleFound.Contains(step);
    public bool Quarantined => Found("quarantaine");
    public bool Stopped => Found("terminer");

    /// <summary>Raised after each step (answer, quarantine, stop); the argument is the step's id.</summary>
    public event Action<string>? Progress;

    /// <summary>Starts the finale if every case is closed and it never started. Returns true when it just began.</summary>
    public bool Begin()
    {
        if (_profile.FinaleStage != 0 || !Available(_profile)) return false;
        _profile.FinaleStage = 1;
        return true;
    }

    public string Status()
    {
        var lines = new List<string> { Done ? "INCIDENT CLOS · poste de l'opérateur" : "INCIDENT EN COURS · ton propre poste", "" };
        foreach (var q in Questions) lines.Add($"[{(Found(q.Id) ? "x" : " ")}] {q.Id}. {q.Text}");
        lines.Add($"[{(Quarantined ? "x" : " ")}] Mettre la persistance en quarantaine : quarantaine <chemin>");
        lines.Add($"[{(Stopped ? "x" : " ")}] Arrêter le processus : kill <pid>");
        lines.Add("");
        lines.Add(Done ? "Echo a reçu ton rapport." : "Réponds avec : signaler <n°> <réponse>   ·   indice <n°>");
        return string.Join("\n", lines);
    }

    internal ShellResult Report(IReadOnlyList<string> args)
    {
        if (!Active) return ShellResult.Fail(ShellStatus.InvalidArguments, "signaler : aucun incident en cours sur ce poste.");
        if (args.Count < 2) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage: signaler <n°> <réponse>");
        var q = Questions.FirstOrDefault(x => x.Id == args[0]);
        if (q is null) return ShellResult.Fail(ShellStatus.InvalidArguments, "signaler : question 1, 2 ou 3.");
        var answer = string.Join(' ', args.Skip(1)).Trim();
        if (!string.Equals(answer, q.Answer, StringComparison.OrdinalIgnoreCase))
            return ShellResult.Fail(ShellStatus.InvalidArguments, $"Echo : « {answer} » ne tient pas. Reprends la preuve. (indice {q.Id})");
        Mark(q.Id);
        return ShellResult.Ok($"Echo : confirmé, question {q.Id} : {q.Answer}. " + (Questions.All(x => Found(x.Id)) ? "Les faits sont établis. Neutralise maintenant." : "Continue."));
    }

    internal ShellResult Hint(IReadOnlyList<string> args)
    {
        var q = args.Count == 1 ? Questions.FirstOrDefault(x => x.Id == args[0]) : null;
        return q is null ? ShellResult.Fail(ShellStatus.InvalidArguments, "usage: indice <1|2|3>") : ShellResult.Ok("Indice : " + q.Hint);
    }

    internal ShellResult Quarantine(IReadOnlyList<string> args)
    {
        if (!Active) return ShellResult.Fail(ShellStatus.InvalidArguments, "quarantaine : rien à isoler sur ce poste.");
        if (args.Count != 1) return ShellResult.Fail(ShellStatus.InvalidArguments, "usage: quarantaine <chemin>");
        if (args[0] == Binary)
            return ShellResult.Fail(ShellStatus.InvalidArguments, "Le binaire est verrouillé tant que son service le relance. Trouve ce qui le démarre.");
        if (args[0] != Persistence)
            return ShellResult.Fail(ShellStatus.NotFound, $"quarantaine : {args[0]} n'est pas la persistance de l'intrus.");
        Mark("quarantaine");
        return ShellResult.Ok($"{Persistence} déplacé en quarantaine. Le service ne relancera plus le processus.");
    }

    /// <summary>kill on the intruder's process; null when the pid is not the finale's.</summary>
    internal ShellResult? Kill(int pid)
    {
        if (!Active || pid != Pid || Stopped) return null;
        if (!Quarantined)
            return ShellResult.Fail(ShellStatus.InvalidArguments, $"kill : ({pid}) arrêté… puis relancé aussitôt par son service (Restart=always). Neutralise d'abord sa persistance.");
        Mark("terminer");
        return ShellResult.Ok($"Processus {pid} arrêté. Il ne reviendra pas.");
    }

    private void Mark(string step)
    {
        if (!_profile.FinaleFound.Contains(step)) _profile.FinaleFound.Add(step);
        if (Questions.All(q => Found(q.Id)) && Quarantined && Stopped) _profile.FinaleStage = 2;
        Progress?.Invoke(step);
    }

    /// <summary>What the intrusion wrote in the station's journal, after the normal boot lines.</summary>
    internal static IEnumerable<JournalLine> Journal(Func<int, TimeSpan> step) => new[]
    {
        new JournalLine(step(1800), "ghost-update", 1330, "notice", "Paquet ghost-siem-plugin 0.9 installé depuis un miroir non officiel."),
        new JournalLine(step(2), "systemd", 1, "info", "Started ghost-siem-plugin.service (Extension SIEM, miroir communautaire)."),
        new JournalLine(step(1), "kernel", 0, "warning", $"audit: nul1d (pid {Pid}) démarré par ghost-siem-plugin.service, binaire non signé."),
        new JournalLine(step(30), "firewall", 402, "warning", $"BLOCK OUT src=10.0.9.10 dst={Relay} dpt=443 proc=nul1d"),
        new JournalLine(step(60), "firewall", 402, "warning", $"BLOCK OUT src=10.0.9.10 dst={Relay} dpt=443 proc=nul1d"),
        new JournalLine(step(1), "ghost-siem", 812, "crit", "Alerte critique : sortie bloquée répétée depuis le poste de l'opérateur."),
        new JournalLine(step(60), "firewall", 402, "warning", $"BLOCK OUT src=10.0.9.10 dst={Relay} dpt=443 proc=nul1d"),
    };

    internal static string Service =>
        "[Unit]\nDescription=Extension SIEM (miroir communautaire)\nAfter=network.target\n\n" +
        $"[Service]\nExecStart={Binary} --relay {Relay}:443\nRestart=always\nUser=siem\n\n" +
        "[Install]\nWantedBy=multi-user.target\n";
}
