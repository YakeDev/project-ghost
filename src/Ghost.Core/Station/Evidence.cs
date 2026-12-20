using System.Globalization;
using System.Text.RegularExpressions;
using Ghost.Core.Operations;

namespace Ghost.Core.Station;

/// <summary>One parsed log line: when, where, which program, what it said, and the fields it carried.</summary>
public sealed record EvidenceEvent(
    int Index, string Source, DateTime? At, string Host, string Process, string Message,
    IReadOnlyDictionary<string, string> Fields, IReadOnlyList<string> Addresses, string Raw);

/// <summary>
/// The mission's evidence as a SIEM sees it: every line of every log file, parsed into events. Understands the
/// three formats the missions use (syslog, Apache access log, Windows-style key=value with an ISO date).
/// </summary>
public sealed class EvidenceIndex
{
    private static readonly Regex Syslog = new(@"^(?<mon>[A-Z][a-z]{2}) +(?<day>\d{1,2}) (?<time>\d\d:\d\d:\d\d) (?<host>\S+) (?<proc>[^:\[\s]+)(?:\[(?<pid>\d+)\])?: ?(?<msg>.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex Apache = new(@"^(?<ip>\S+) \S+ \S+ \[(?<date>[^\]]+)\] ""(?<req>[^""]*)"" (?<status>\d{3}) (?<size>\S+)(?: ""(?<ref>[^""]*)"" ""(?<agent>[^""]*)"")?", RegexOptions.CultureInvariant);
    private static readonly Regex Iso = new(@"^(?<date>\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ) (?<host>\S+) (?<msg>.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex Pair = new(@"(?<k>[A-Za-z_][\w.-]*)=(?:""(?<v>[^""]*)""|<(?<v>[^>]*)>|(?<v>[^\s;]+))", RegexOptions.CultureInvariant);
    private static readonly Regex Address = new(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.CultureInvariant);
    private static readonly Regex Phrase = new(@"\b(?:for(?: invalid user)?|user) (?<user>[\w.-]+) from (?<ip>[\d.]+)", RegexOptions.CultureInvariant);
    private static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

    public IReadOnlyList<EvidenceEvent> Events { get; }
    public IReadOnlyList<OperationFile> Files { get; }

    public EvidenceIndex(IEnumerable<OperationFile> files, int year = 2026)
    {
        Files = files.OrderBy(f => f.Path, StringComparer.Ordinal).ToArray();
        var events = new List<EvidenceEvent>();
        foreach (var file in Files.Where(f => f.Path.StartsWith("/var/log/", StringComparison.Ordinal)))
            foreach (var line in file.Content.Split('\n'))
                if (line.Trim().Length > 0) events.Add(Parse(events.Count, file.Path, line, year));
        Events = events.OrderBy(e => e.At ?? DateTime.MaxValue).ThenBy(e => e.Index).ToArray();
    }

    public static EvidenceEvent Parse(int index, string source, string line, int year = 2026)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        DateTime? at = null;
        string host = "", process = "", message = line;
        Match m;
        if ((m = Syslog.Match(line)).Success)
        {
            var month = Array.IndexOf(Months, m.Groups["mon"].Value) + 1;
            if (month > 0 && TimeSpan.TryParse(m.Groups["time"].Value, CultureInfo.InvariantCulture, out var time))
                at = new DateTime(year, month, int.Parse(m.Groups["day"].Value, CultureInfo.InvariantCulture), 0, 0, 0, DateTimeKind.Utc) + time;
            host = m.Groups["host"].Value;
            process = m.Groups["proc"].Value;
            message = m.Groups["msg"].Value;
        }
        else if ((m = Apache.Match(line)).Success)
        {
            if (DateTime.TryParseExact(m.Groups["date"].Value, "dd/MMM/yyyy:HH:mm:ss zzz", CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal, out var date)) at = DateTime.SpecifyKind(date, DateTimeKind.Utc);
            process = "httpd";
            message = $"{m.Groups["req"].Value} {m.Groups["status"].Value}";
            fields["src"] = m.Groups["ip"].Value;
            fields["status"] = m.Groups["status"].Value;
            var request = m.Groups["req"].Value.Split(' ');
            if (request.Length > 1) { fields["method"] = request[0]; fields["path"] = request[1]; }
            if (m.Groups["agent"].Success) fields["agent"] = m.Groups["agent"].Value;
        }
        else if ((m = Iso.Match(line)).Success)
        {
            if (DateTime.TryParse(m.Groups["date"].Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var date))
                at = DateTime.SpecifyKind(date, DateTimeKind.Utc);
            host = m.Groups["host"].Value;
            process = "eventlog";
            message = m.Groups["msg"].Value;
        }
        foreach (Match pair in Pair.Matches(message)) fields.TryAdd(pair.Groups["k"].Value, pair.Groups["v"].Value);
        if (Phrase.Match(message) is { Success: true } phrase)
        {
            fields.TryAdd("user", phrase.Groups["user"].Value);
            fields.TryAdd("src", phrase.Groups["ip"].Value);
        }
        var addresses = Address.Matches(line).Select(a => a.Value).Distinct().ToArray();
        if (host.Length == 0) host = source.Contains("apache", StringComparison.Ordinal) ? "web" : "";
        return new EvidenceEvent(index, source, at, host, process, message, fields, addresses, line);
    }
}

/// <summary>
/// SIEM search over an <see cref="EvidenceIndex"/>. A query is words separated by spaces, all required:
/// <c>texte</c> (anywhere in the line), <c>champ:valeur</c> (host, source, process, ip, or any key=value field;
/// * matches anything), and <c>-mot</c> or <c>-champ:valeur</c> to exclude.
/// </summary>
public static class Siem
{
    public const int MaxResults = 500;

    public static IReadOnlyList<EvidenceEvent> Search(EvidenceIndex index, string? query, out string error)
    {
        error = "";
        var terms = (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (terms.Length > 12) { error = "12 termes au plus."; return Array.Empty<EvidenceEvent>(); }
        var tests = new List<Func<EvidenceEvent, bool>>();
        foreach (var raw in terms)
        {
            var negate = raw.StartsWith('-') && raw.Length > 1;
            var term = negate ? raw[1..] : raw;
            Func<EvidenceEvent, bool> test;
            var colon = term.IndexOf(':');
            if (colon > 0 && colon < term.Length - 1 && !term.Contains("://", StringComparison.Ordinal))
            {
                var field = term[..colon];
                var pattern = Wildcard(term[(colon + 1)..]);
                test = e => Values(e, field).Any(pattern.IsMatch);
            }
            else test = e => e.Raw.Contains(term, StringComparison.OrdinalIgnoreCase);
            tests.Add(negate ? e => !test(e) : test);
        }
        return index.Events.Where(e => tests.All(t => t(e))).Take(MaxResults).ToArray();
    }

    private static IEnumerable<string> Values(EvidenceEvent e, string field) => field.ToLowerInvariant() switch
    {
        "host" or "machine" => new[] { e.Host },
        "source" or "fichier" => new[] { e.Source },
        "process" or "processus" => new[] { e.Process },
        "ip" => e.Addresses,
        _ => e.Fields.TryGetValue(field, out var v) ? new[] { v } : Array.Empty<string>()
    };

    private static Regex Wildcard(string value) => new("^" + Regex.Escape(value).Replace(@"\*", ".*") + "$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    /// <summary>Events per hour of the day (24 buckets), for the timeline.</summary>
    public static int[] Timeline(IEnumerable<EvidenceEvent> events)
    {
        var buckets = new int[24];
        foreach (var e in events) if (e.At is { } at) buckets[at.Hour]++;
        return buckets;
    }

    /// <summary>The most frequent values of a field among events (top N), like a SIEM's "valeurs principales".</summary>
    public static IReadOnlyList<(string Value, int Count)> Top(IEnumerable<EvidenceEvent> events, string field, int count = 5) =>
        events.SelectMany(e => Values(e, field).Take(1)).Where(v => v.Length > 0)
            .GroupBy(v => v, StringComparer.Ordinal).Select(g => (g.Key, g.Count()))
            .OrderByDescending(g => g.Item2).ThenBy(g => g.Key, StringComparer.Ordinal).Take(count).ToArray();
}

/// <summary>One packet of a simulated capture.</summary>
public sealed record CapturedPacket(int Number, DateTime At, string Source, string Destination, string Protocol, int Port, int Length, string Info);

/// <summary>
/// A network capture reconstructed from the mission's logs: each logged connection becomes the packet that
/// carried it (client to the server's address, on the service's port). Read-only analysis, Wireshark-style filters:
/// <c>ip.addr==X</c>, <c>ip.src==X</c>, <c>ip.dst==X</c>, <c>tcp.port==N</c>, <c>proto==ssh</c>, joined by <c>&amp;&amp;</c>.
/// </summary>
public static class Capture
{
    public static IReadOnlyList<CapturedPacket> Build(EvidenceIndex index)
    {
        var servers = new Dictionary<string, string>(StringComparer.Ordinal);
        string Server(string host) => servers.TryGetValue(host, out var ip) ? ip : servers[host] = $"10.0.{9 + servers.Count}.10";
        var packets = new List<CapturedPacket>();
        foreach (var e in index.Events)
        {
            if (e.At is not { } at) continue;
            var client = e.Fields.TryGetValue("src", out var src) ? src : e.Fields.TryGetValue("SourceIp", out var sip) ? sip : e.Addresses.FirstOrDefault();
            if (client is null || !EvidenceIndexAddress(client)) continue;
            var (protocol, port) = Service(e);
            var length = e.Fields.TryGetValue("bytes", out var b) && int.TryParse(b, out var n) ? n
                : e.Fields.TryGetValue("bytes_out", out var bo) && int.TryParse(bo, out var no) ? no : 60 + e.Raw.Length;
            packets.Add(new CapturedPacket(packets.Count + 1, at, client, Server(e.Host.Length > 0 ? e.Host : e.Source), protocol, port, length,
                e.Message.Length > 90 ? e.Message[..90] + "…" : e.Message));
        }
        return packets;
    }

    private static bool EvidenceIndexAddress(string value) => System.Net.IPAddress.TryParse(value, out _) && value.Count(c => c == '.') == 3;

    private static (string Protocol, int Port) Service(EvidenceEvent e) => e.Process switch
    {
        "sshd" => ("SSH", 22),
        "httpd" => ("HTTP", 80),
        "squid" => ("HTTP", 3128),
        "openvpn" => ("OpenVPN", 1194),
        "smbd" => ("SMB", 445),
        "eventlog" => ("Kerberos", 88),
        _ when e.Process.StartsWith("postfix", StringComparison.Ordinal) => ("SMTP", 25),
        _ => ("TCP", 443)
    };

    public static IReadOnlyList<CapturedPacket> Filter(IReadOnlyList<CapturedPacket> packets, string? expression, out string error)
    {
        error = "";
        var text = (expression ?? "").Trim();
        if (text.Length == 0) return packets;
        var tests = new List<Func<CapturedPacket, bool>>();
        foreach (var part in text.Split("&&", StringSplitOptions.TrimEntries))
        {
            var m = Regex.Match(part, @"^(?<f>ip\.addr|ip\.src|ip\.dst|tcp\.port|proto)\s*(?<op>==|!=)\s*(?<v>\S+)$", RegexOptions.CultureInvariant);
            if (!m.Success)
            {
                error = $"Filtre incompris : « {part} ». Exemples : ip.addr==203.0.113.7 && tcp.port==22, proto==ssh.";
                return Array.Empty<CapturedPacket>();
            }
            var v = m.Groups["v"].Value;
            Func<CapturedPacket, bool> test = m.Groups["f"].Value switch
            {
                "ip.addr" => p => p.Source == v || p.Destination == v,
                "ip.src" => p => p.Source == v,
                "ip.dst" => p => p.Destination == v,
                "tcp.port" => p => p.Port.ToString(CultureInfo.InvariantCulture) == v,
                _ => p => p.Protocol.Equals(v, StringComparison.OrdinalIgnoreCase)
            };
            tests.Add(m.Groups["op"].Value == "==" ? test : p => !test(p));
        }
        return packets.Where(p => tests.All(t => t(p))).ToArray();
    }

    /// <summary>Conversations: one row per client, server and port, with packets, bytes, first and last time.</summary>
    public static IReadOnlyList<(string Source, string Destination, int Port, int Packets, int Bytes, DateTime First, DateTime Last)> Conversations(
        IEnumerable<CapturedPacket> packets) =>
        packets.GroupBy(p => (p.Source, p.Destination, p.Port))
            .Select(g => (g.Key.Source, g.Key.Destination, g.Key.Port, g.Count(), g.Sum(p => p.Length), g.Min(p => p.At), g.Max(p => p.At)))
            .OrderByDescending(c => c.Item4).ThenBy(c => c.Source, StringComparer.Ordinal).ToArray();
}
