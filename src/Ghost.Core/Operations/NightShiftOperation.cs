using System.Globalization;
using System.Text;

namespace Ghost.Core.Operations;

/// <summary>
/// OP-01 "Night Shift": an SSH brute-force against a fictional gateway, reconstructed from auth.log.
/// Every address comes from the documentation ranges (RFC 5737), every name is fictional,
/// and each seed produces a different attacker, victim account and timeline.
/// </summary>
public static class NightShiftOperation
{
    public const string Id = "OP-01";

    private static readonly string[] Staff = { "mira", "sam", "noah", "lena", "tomas", "ines", "kofi", "yara" };
    private static readonly string[] Probed = { "root", "admin", "test", "oracle", "backup", "deploy", "guest", "ubuntu", "pi", "support" };
    private static readonly string[] Ranges = { "192.0.2.", "198.51.100.", "203.0.113." };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed);
        var staff = random.Shuffle(Staff);
        var victim = staff[0];
        string Address() => random.Pick(Ranges) + random.Next(2, 254).ToString(CultureInfo.InvariantCulture);

        var attacker = Address();
        var noise = Enumerable.Range(0, 4).Select(_ => Address()).Where(a => a != attacker).Distinct().ToArray();
        var office = Enumerable.Range(0, 3).Select(_ => "10.20.0." + random.Next(10, 200)).Distinct().ToArray();

        var events = new List<(int Second, string Line)>();
        var start = 1 * 3600 + random.Next(0, 1800); // between 01:00 and 01:30
        var pid = random.Next(1200, 4000);

        // Legitimate staff activity over the night.
        for (var i = 0; i < 26; i++)
        {
            var user = staff[random.Next(1, staff.Count)];
            var at = random.Next(0, 6 * 3600);
            events.Add((at, $"Accepted publickey for {user} from {random.Pick(office)} port {random.Next(40000, 65000)} ssh2"));
            if (random.Next(0, 4) == 0)
                events.Add((at - 7, $"Failed password for {user} from {random.Pick(office)} port {random.Next(40000, 65000)} ssh2"));
        }
        // Background internet scanning: a few attempts from several sources.
        foreach (var source in noise)
            for (int i = 0, n = random.Next(3, 9); i < n; i++)
                events.Add((random.Next(0, 6 * 3600), $"Failed password for invalid user {random.Pick(Probed)} from {source} port {random.Next(30000, 65000)} ssh2"));

        // The attack: a burst of guesses, then the victim's password works.
        var failures = random.Next(38, 71);
        var t = start;
        for (var i = 0; i < failures; i++)
        {
            t += random.Next(1, 4);
            var target = i % 5 == 4 ? victim : random.Pick(Probed);
            var prefix = target == victim ? "" : "invalid user ";
            events.Add((t, $"Failed password for {prefix}{target} from {attacker} port {random.Next(30000, 65000)} ssh2"));
        }
        t += random.Next(2, 6);
        var breach = t;
        events.Add((breach, $"Accepted password for {victim} from {attacker} port {random.Next(30000, 65000)} ssh2"));
        events.Add((breach + 1, $"pam_unix(sshd:session): session opened for user {victim}"));
        events.Add((breach + random.Next(40, 120), $"pam_unix(sudo:auth): authentication failure; user={victim}"));

        var log = new StringBuilder();
        foreach (var (second, line) in events.OrderBy(e => e.Second).ThenBy(e => e.Line, StringComparer.Ordinal))
        {
            var clock = Clock(Math.Max(0, second));
            log.Append("Dec 19 ").Append(clock).Append(" kivu-gw sshd[")
               .Append((pid + second % 997).ToString(CultureInfo.InvariantCulture)).Append("]: ").Append(line).Append('\n');
        }

        var passwd = new StringBuilder("root:x:0:0:root:/root:/bin/bash\n");
        var uid = 1000;
        foreach (var user in Staff) passwd.Append($"{user}:x:{uid}:{uid++}:Kivu Systems staff:/home/{user}:/bin/bash\n");

        var files = new[]
        {
            new OperationFile("/home/operator/brief.txt", "operator", "analysts", 416,
                "OPÉRATION NIGHT SHIFT\n" +
                "Kivu Systems signale une activité SSH anormale cette nuit (19 déc.) sur sa passerelle kivu-gw.\n" +
                "Le journal d'authentification de la passerelle se trouve dans /var/log/auth.log.\n" +
                "Établis ce qui s'est passé. Chaque réponse doit venir des preuves.\n" +
                "Tape objectives pour voir ce qu'il faut prouver, submit <n°> <réponse> pour enregistrer une preuve."),
            new OperationFile("/home/operator/notes.txt", "operator", "analysts", 416,
                "Le VPN du bureau utilise la plage 10.20.0.0/24. Le personnel se connecte en SSH par clé (publickey).\n" +
                "Le personnel ne doit jamais se connecter par mot de passe."),
            new OperationFile("/var/log/auth.log", "system", "analysts", 416, log.ToString()),
            new OperationFile("/etc/passwd", "system", "system", 420, passwd.ToString()),
            new OperationFile("/etc/hostname", "system", "system", 420, "kivu-gw"),
            // The previous night, rotated. Quiet, except for one line that should not be there (NULL's signature).
            new OperationFile("/var/log/auth.log.1", "system", "analysts", 416, RotatedLog(staff, office))
        };

        var objectives = new[]
        {
            new OperationObjective("1", "Quelle adresse IP mène l'attaque par force brute ?", attacker, true, new[]
            {
                "Rappel : sshd écrit « Failed password » à chaque échec de connexion.",
                "Piste : isole l'adresse source de chaque échec, puis compte combien de fois chacune revient avec sort | uniq -c | sort -rn.",
                "Démonstration : grep Failed /var/log/auth.log | grep -oE 'from [0-9.]+' | sort | uniq -c | sort -rn | head -n 3"
            }),
            new OperationObjective("2", "Quel compte a été compromis ?", victim, false, new[]
            {
                "Rappel : une force brute s'arrête quand un essai réussit. sshd écrit alors « Accepted ».",
                "Piste : cherche une connexion acceptée qui vient de l'adresse de l'attaquant.",
                "Démonstration : grep Accepted /var/log/auth.log | grep <ip-de-l-attaquant>"
            }),
            new OperationObjective("3", "À quelle heure (HH:MM:SS) l'attaquant s'est-il connecté pour la première fois ?", Clock(breach), true, new[]
            {
                "Rappel : l'heure est le troisième champ de chaque ligne du journal.",
                "Piste : garde la première connexion acceptée de l'attaquant, puis lis son heure.",
                "Démonstration : grep Accepted /var/log/auth.log | grep <ip-de-l-attaquant> | head -n 1"
            }),
            new OperationObjective("4", "Combien de tentatives échouées l'attaquant a-t-il faites ?",
                failures.ToString(CultureInfo.InvariantCulture), true, new[]
            {
                "Rappel : ne compte que les échecs qui viennent de l'adresse de l'attaquant.",
                "Piste : grep -c compte les lignes qui correspondent au lieu de les afficher.",
                "Démonstration : grep Failed /var/log/auth.log | grep -c <ip-de-l-attaquant>"
            })
        };

        // Drawn last so earlier seeds keep the same log: the address the attacker falls back to once blocked.
        var relay = Address();
        while (relay == attacker || noise.Contains(relay)) relay = Address();

        string LogLine(int second, string line) => $"Dec 19 {Clock(second)} kivu-gw sshd[{(pid + second % 997).ToString(CultureInfo.InvariantCulture)}]: {line}";
        var firstFailure = events.Where(e => e.Line.Contains("from " + attacker + " ", StringComparison.Ordinal)).OrderBy(e => e.Second).First();
        var accepted = events.First(e => e.Second == breach && e.Line.StartsWith("Accepted password", StringComparison.Ordinal));
        var sudo = events.First(e => e.Line.StartsWith("pam_unix(sudo", StringComparison.Ordinal));
        var acceptedLine = LogLine(accepted.Second, accepted.Line);

        return new OperationScenario(Id, "Night Shift",
            "Activité SSH anormale sur une passerelle fictive. Reconstitue l'intrusion à partir du journal d'authentification.",
            new[] { "T1110.001 Brute Force: Password Guessing", "T1078 Valid Accounts" },
            files, objectives)
        {
            Proofs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["1"] = LogLine(firstFailure.Second, firstFailure.Line),
                ["2"] = acceptedLine,
                ["3"] = acceptedLine,
                ["4"] = $"{failures.ToString(CultureInfo.InvariantCulture)} lignes « Failed password » depuis {attacker}"
            },
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["attacker"] = attacker,
                ["victim"] = victim,
                ["first_failure"] = Clock(firstFailure.Second),
                ["breach"] = Clock(breach),
                ["sudo"] = Clock(sudo.Second),
                ["failures"] = failures.ToString(CultureInfo.InvariantCulture),
                ["office"] = string.Join(' ', office),
                ["noise"] = string.Join(' ', noise),
                ["staff"] = string.Join(' ', staff.Skip(1)),
                ["relay"] = relay,
                ["anomaly"] = Signature
            }
        };
    }

    /// <summary>NULL's recurring signature. It never appears in a question; only a careful operator notices it.</summary>
    public const string Signature = "0x4E554C4C";

    /// <summary>Built without the random generator, so every seed keeps the exact world it had before.</summary>
    private static string RotatedLog(IReadOnlyList<string> staff, IReadOnlyList<string> office)
    {
        var lines = new List<(int Second, string Line)>();
        for (var i = 0; i < 12; i++)
        {
            var user = staff[1 + i % (staff.Count - 1)];
            lines.Add((i * 1700 + 420, $"Accepted publickey for {user} from {office[i % office.Count]} port {41000 + i * 977} ssh2"));
        }
        lines.Add((3 * 3600 + 33 * 60 + 33, $"Bad protocol version identification '{Signature}' from 203.0.113.33 port 3333"));
        var text = new StringBuilder();
        foreach (var (second, line) in lines.OrderBy(l => l.Second))
            text.Append("Dec 18 ").Append(Clock(second)).Append(" kivu-gw sshd[")
                .Append((2000 + second % 997).ToString(CultureInfo.InvariantCulture)).Append("]: ").Append(line).Append('\n');
        return text.ToString();
    }

    private static string Clock(int seconds) =>
        TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
}
