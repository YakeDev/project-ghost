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

    private static readonly string[] Staff = { "mira", "sam", "echo", "lena", "tomas", "ines", "kofi", "yara" };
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
                "OPERATION NIGHT SHIFT\n" +
                "Kivu Systems reports unusual SSH activity on gateway kivu-gw overnight (Dec 19).\n" +
                "The gateway's authentication log is in /var/log/auth.log.\n" +
                "Establish what happened. Every answer must come from the evidence.\n" +
                "Type objectives to see what to prove, submit <id> <answer> to record a finding."),
            new OperationFile("/home/operator/notes.txt", "operator", "analysts", 416,
                "Office VPN range is 10.20.0.0/24. Staff log in with SSH keys (publickey).\n" +
                "Password logins should not be used by staff."),
            new OperationFile("/var/log/auth.log", "system", "analysts", 416, log.ToString()),
            new OperationFile("/etc/passwd", "system", "system", 420, passwd.ToString()),
            new OperationFile("/etc/hostname", "system", "system", 420, "kivu-gw")
        };

        var objectives = new[]
        {
            new OperationObjective("1", "Which IP address is behind the brute-force attack?", attacker, true, new[]
            {
                "Failed SSH logins are recorded as 'Failed password'.",
                "Isolate the source address of each failure, then count how often each appears: sort | uniq -c | sort -rn.",
                "grep Failed /var/log/auth.log | grep -oE 'from [0-9.]+' | sort | uniq -c | sort -rn | head -n 3"
            }),
            new OperationObjective("2", "Which account was compromised?", victim, false, new[]
            {
                "A brute force ends when a guess works. Look for a successful login from the attacker.",
                "grep Accepted /var/log/auth.log | grep <attacker-ip>"
            }),
            new OperationObjective("3", "At what time (HH:MM:SS) did the attacker first log in successfully?", Clock(breach), true, new[]
            {
                "The time is the third field of each log line.",
                "grep Accepted /var/log/auth.log | grep <attacker-ip> | head -n 1"
            }),
            new OperationObjective("4", "How many failed login attempts did the attacker make?",
                failures.ToString(CultureInfo.InvariantCulture), true, new[]
            {
                "Count only failures from the attacker's address.",
                "grep Failed /var/log/auth.log | grep -c <attacker-ip>"
            })
        };

        return new OperationScenario(Id, "Night Shift",
            "Unusual SSH activity on a fictional gateway. Reconstruct the intrusion from the authentication log.",
            new[] { "T1110.001 Brute Force: Password Guessing", "T1078 Valid Accounts" },
            files, objectives);
    }

    private static string Clock(int seconds) =>
        TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
}
