using System.Globalization;
using System.Text.RegularExpressions;
using Ghost.Core.Operations;

namespace Ghost.Core.Station;

/// <summary>Read-only projection of the simulated OP-01 journal. No access to the answer key.</summary>
public static class NightShiftJournal
{
    public sealed record Entry(string Time, string Account, string Source, bool Success, string Original);

    private static readonly Regex Login = new(
        @"^Dec +\d+ (\d\d:\d\d:\d\d) kivu-gw sshd\[\d+\]: (Accepted|Failed) (?:password|publickey) for (?:invalid user )?(\S+) from (\S+) port \d+ ssh2$",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static IReadOnlyList<Entry> Read(OperationScenario scenario)
    {
        var log = scenario.Files.FirstOrDefault(f => f.Path == "/var/log/auth.log")?.Content;
        if (log is null) return Array.Empty<Entry>();
        var entries = new List<Entry>();
        foreach (var line in log.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var match = Login.Match(line);
            if (!match.Success || !TimeOnly.TryParseExact(match.Groups[1].Value, "HH:mm:ss",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) continue;
            entries.Add(new Entry(match.Groups[1].Value, match.Groups[3].Value, match.Groups[4].Value,
                match.Groups[2].Value == "Accepted", line));
        }
        return entries;
    }
}
