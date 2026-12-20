using System.Globalization;
using System.Text;
using Ghost.Core.Operations;

namespace Ghost.Core.Station.Missions;

/// <summary>Shared helpers for the generated defensive missions (fictional names, documentation address ranges).</summary>
internal static class MissionKit
{
    /// <summary>Public documentation ranges (RFC 5737): never a real machine.</summary>
    public static readonly string[] Ranges = { "192.0.2.", "198.51.100.", "203.0.113." };

    public static string Clock(int seconds) =>
        TimeSpan.FromSeconds(((seconds % 86400) + 86400) % 86400).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);

    public static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A fresh public address, distinct from every address in <paramref name="taken"/>, which it joins.
    /// 203.0.113.33 is reserved for NULL's signature.</summary>
    public static string Address(DeterministicRandom random, ISet<string> taken)
    {
        while (true)
        {
            var address = random.Pick(Ranges) + N(random.Next(2, 254));
            // No address may be the prefix of another: grep 198.51.100.12 must not match 198.51.100.123.
            if ("203.0.113.33".StartsWith(address, StringComparison.Ordinal) || taken.Any(t => t.StartsWith(address, StringComparison.Ordinal) || address.StartsWith(t, StringComparison.Ordinal))) continue;
            taken.Add(address);
            return address;
        }
    }

    /// <summary>Sorts events by time and formats them as log lines.</summary>
    public static string Log(IEnumerable<(int Second, string Line)> events, Func<int, string, string> format)
    {
        var text = new StringBuilder();
        foreach (var (second, line) in events.OrderBy(e => e.Second).ThenBy(e => e.Line, StringComparer.Ordinal))
            text.Append(format(second, line)).Append('\n');
        return text.ToString();
    }

    public static string[] Lines(OperationScenario scenario, string path) =>
        scenario.Files.First(f => f.Path == path).Content.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public static OperationFile Brief(string text) => new("/home/operator/brief.txt", "operator", "analysts", 416, text);
    public static OperationFile Notes(string text) => new("/home/operator/notes.txt", "operator", "analysts", 416, text);
    public static OperationFile Log(string path, string content) => new(path, "system", "analysts", 416, content);
    public static OperationFile Host(string name) => new("/etc/hostname", "system", "system", 420, name);

    public static void Wrong(IDictionary<string, string> into, IEnumerable<string> targets, string reason)
    {
        foreach (var target in targets) into.TryAdd(target, reason);
    }

    /// <summary>The three Echo/Mira/Sam lines every defensive mission shares, around its own story.</summary>
    public static StoryMessage Echo(string text, MissionStage stage) => new("ECHO", text, stage);
    public static StoryMessage Mira(string text, MissionStage stage) => new("MIRA", text, stage);
    public static StoryMessage Sam(string text, MissionStage stage) => new("SAM", text, stage);

    public const string Signature = NightShiftOperation.Signature;
}
