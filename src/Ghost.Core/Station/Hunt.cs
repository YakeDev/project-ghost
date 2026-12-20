using Ghost.Core.Operations;
using static Ghost.Core.Station.Missions.MissionKit;

namespace Ghost.Core.Station;

/// <summary>
/// "Chasse": no alert, only hypotheses. A day of logs from a whole company, and three questions a threat hunter asks.
/// Played in the terminal with the same verbs (objectives, submit, hint). Unlike missions, nothing has fired yet.
/// </summary>
public static class Hunt
{
    public const string Id = "HUNT";
    private const string Auth = "/var/log/chasse/auth.log";
    private const string Proxy = "/var/log/chasse/proxy.log";
    private const string Edr = "/var/log/chasse/edr.log";
    private static readonly string[] Staff = { "awa", "bilal", "chloe", "david", "esther", "fatou", "gael", "hugo", "irene", "jonas", "karim", "lina" };
    private static readonly string[] ServiceAccounts = { "svc-backup", "svc-report", "svc-sync", "svc-monitor" };
    private static readonly string[] Hosts = { "PC-ACCUEIL-01", "PC-COMPTA-04", "PC-RH-02", "PC-DIR-01", "PC-LOGI-07", "PC-VENTE-11", "PC-VENTE-12", "PC-TECH-03" };
    private static readonly string[] Domains = { "intranet.entreprise.example", "mail.entreprise.example", "actu.example.net", "meteo.example.com", "docs.example.org", "cdn.example.com" };
    private static readonly string[] Beacons = { "maj-service.example", "telemetrie-app.example", "sync-cloud.example" };
    private static readonly string[] Implants = { "/tmp/.cache/upd", "/tmp/.x11/agent", "/tmp/systemd-helper" };

    public static OperationScenario Generate(ulong seed)
    {
        var random = new DeterministicRandom(seed ^ 0x48554E54UL);
        var service = random.Pick(ServiceAccounts);
        var beacon = random.Pick(Beacons);
        var implant = random.Pick(Implants);
        var hosts = random.Shuffle(Hosts);
        var infected = hosts[0];
        var ips = hosts.ToDictionary(h => h, _ => "10.90.0." + N(random.Next(100, 200)));
        while (ips.Values.Distinct().Count() < ips.Count) ips[hosts[random.Next(0, hosts.Count)]] = "10.90.0." + N(random.Next(100, 200));
        var taken = new HashSet<string>();
        var outside = Address(random, taken);

        var auth = new List<(int, string)>();
        var proxy = new List<(int, string)>();
        var edr = new List<(int, string)>();
        foreach (var account in ServiceAccounts)
            for (var h = 0; h < 24; h += 4)
                auth.Add((h * 3600 + random.Next(0, 300), $"srv-app CRON[{N(random.Next(1000, 9999))}]: pam_unix(cron:session): session opened for user {account}"));
        for (var i = 0; i < 40; i++)
        {
            var user = random.Pick(Staff);
            auth.Add((7 * 3600 + random.Next(0, 11 * 3600), $"srv-app sshd[{N(random.Next(1000, 9999))}]: Accepted publickey for {user} from 10.90.0.{N(random.Next(10, 99))} port {N(random.Next(40000, 65000))} ssh2"));
        }
        for (var i = 0; i < random.Next(2, 4); i++)
            auth.Add((random.Next(0, 5 * 3600), $"srv-app sshd[{N(random.Next(1000, 9999))}]: Accepted password for {service} from {outside} port {N(random.Next(30000, 65000))} ssh2"));

        for (var i = 0; i < 160; i++)
        {
            var host = random.Pick(hosts);
            proxy.Add((7 * 3600 + random.Next(0, 11 * 3600), $"src={ips[host]} host={random.Pick(Domains)} method=GET status=200"));
        }
        for (var t = random.Next(0, 300); t < 86400; t += 300)
            proxy.Add((t, $"src={ips[infected]} host={beacon} method=GET status=204"));

        foreach (var host in hosts)
            for (var i = 0; i < 6; i++)
                edr.Add((7 * 3600 + random.Next(0, 11 * 3600), $"host={host} user={random.Pick(Staff)} process=C:\\Program Files\\{random.Pick(new[] { "Office\\word.exe", "Navigateur\\nav.exe", "Messagerie\\mail.exe" })}"));
        var first = random.Next(0, 3600);
        for (var i = 0; i < 4; i++)
            edr.Add((first + i * 21600, $"host={infected} user=SYSTEM process={implant} parent=/usr/bin/cron"));
        edr.Add((3 * 3600 + 33 * 60 + 33, $"host=PC-TECH-03 user=nobody event=file_create path=/tmp/{Signature} size=0"));

        string Line(int s, string l) => $"Dec 19 {Clock(s)} {l}";
        var files = new[]
        {
            new OperationFile("/home/operator/brief.txt", "operator", "analysts", 416,
                "CHASSE\n" +
                "Aucune alerte n'a sonné. C'est justement le moment de chercher.\n" +
                $"Une journée complète de journaux d'une entreprise fictive : {Auth}, {Proxy}, {Edr}.\n" +
                "Trois hypothèses à vérifier. Pour chacune, une réponse que les journaux prouvent.\n" +
                "Tape objectives pour voir les hypothèses, submit <n°> <réponse> pour enregistrer une preuve."),
            new OperationFile("/home/operator/notes.txt", "operator", "analysts", 416,
                "Les comptes svc-* sont des comptes de service : ils ne servent qu'aux tâches planifiées (CRON).\n" +
                "Une balise contacte toujours la même adresse, à intervalle fixe, jour et nuit.\n" +
                "Un programme légitime ne s'exécute presque jamais depuis /tmp."),
            new OperationFile(Auth, "system", "analysts", 416, Missions.MissionKit.Log(auth, Line)),
            new OperationFile(Proxy, "system", "analysts", 416, Missions.MissionKit.Log(proxy, Line)),
            new OperationFile(Edr, "system", "analysts", 416, Missions.MissionKit.Log(edr, Line)),
            new OperationFile("/etc/hostname", "system", "system", 420, "ghost-chasse")
        };
        var objectives = new[]
        {
            new OperationObjective("1", "Hypothèse 1 : un compte de service ouvre des sessions par mot de passe. Lequel ?", service, false, new[]
            {
                "Rappel : un compte de service n'ouvre que des sessions CRON.",
                "Piste : cherche les connexions SSH par mot de passe, puis les comptes svc-.",
                $"Démonstration : grep 'Accepted password' {Auth}"
            }),
            new OperationObjective("2", "Hypothèse 2 : un poste contacte une balise à intervalle fixe. Quel domaine ?", beacon, false, new[]
            {
                "Rappel : une balise revient toutes les quelques minutes, même la nuit.",
                "Piste : compte les destinations du proxy : la balise écrase tout le reste.",
                $"Démonstration : cut -d ' ' -f 5 {Proxy} | sort | uniq -c | sort -rn | head -n 3"
            }),
            new OperationObjective("3", "Hypothèse 3 : un programme s'exécute depuis /tmp. Sur quel poste ?", infected, false, new[]
            {
                "Rappel : l'EDR note chaque programme lancé et son chemin.",
                "Piste : cherche les processus dont le chemin commence par /tmp.",
                $"Démonstration : grep process=/tmp {Edr}"
            })
        };
        return new OperationScenario(Id, "Chasse", "Chasse aux menaces sur une journée de journaux, sans alerte.",
            new[] { "T1078", "T1071.001", "T1059" }, files, objectives)
        {
            Facts = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["service"] = service, ["beacon"] = beacon, ["infected"] = infected, ["implant"] = implant, ["outside"] = outside
            }
        };
    }

    public static OperationSession Open(ulong seed) => new(Generate(seed), seed, OperationMode.Expert);
}
