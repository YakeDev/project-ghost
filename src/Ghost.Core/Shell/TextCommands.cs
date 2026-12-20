using System.Globalization;
using System.Text.RegularExpressions;

namespace Ghost.Core.Shell;

/// <summary>
/// Text filters that behave like their Unix namesakes on simulated data:
/// grep, head, tail, sort, uniq, wc and cut. They read piped input or virtual files only.
/// </summary>
public static class TextCommands
{
    private const int MaxLineCount = 10_000;
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);

    public static IReadOnlyList<IShellCommand> All { get; } = new IShellCommand[]
    {
        new DelegateCommand("grep", GrepUsage, Grep),
        new DelegateCommand("egrep", "egrep <motif> [fichier...]  (grep -E)", i => Grep(i with { Arguments = i.Arguments.Prepend("-E").ToArray() })),
        new DelegateCommand("head", "head [-n N] [file]", i => Slice(i, "head", fromEnd: false)),
        new DelegateCommand("tail", "tail [-n N] [file]", i => Slice(i, "tail", fromEnd: true)),
        new DelegateCommand("sort", "sort [-r] [-n] [-u] [-f] [-k N] [-t SEP] [file]", Sort),
        new DelegateCommand("uniq", "uniq [-c] [-d] [-u] [-i] [file]", Uniq),
        new DelegateCommand("wc", "wc [-l] [-w] [-c] [file]", WordCount),
        new DelegateCommand("cut", "cut -f LIST [-d DELIM] [file]", Cut)
    };

    internal static string[] Lines(string text) =>
        text.Length == 0 ? Array.Empty<string>() : text.TrimEnd('\n').Split('\n');

    internal static string Join(IEnumerable<string> lines) => string.Join("\n", lines);

    /// <summary>Reads named virtual files, or the piped input when no file is named.</summary>
    internal static ShellResult Source(ShellInvocation invocation, IReadOnlyList<string> files, string command)
    {
        if (files.Count == 0)
            return invocation.Input is null
                ? ShellResult.Fail(ShellStatus.InvalidArguments, $"{command} : donne un fichier ou envoie-lui une sortie avec |.")
                : ShellResult.Ok(invocation.Input);
        if (invocation.FileSystem is null)
            return ShellResult.Fail(ShellStatus.NotFound, $"{command} : pas de fichiers ici. Envoie-lui une sortie avec |.");
        var parts = new List<string>();
        foreach (var file in files)
        {
            var read = invocation.FileSystem.Read(file);
            if (!read.IsSuccess) return read with { Output = $"{command}: {file}: {read.Output}" };
            parts.Add(read.Output.TrimEnd('\n'));
        }
        return ShellResult.Ok(Join(parts));
    }

    private static ShellResult Usage(string usage) => ShellResult.Fail(ShellStatus.InvalidArguments, "usage: " + usage);

    /// <summary>Splits short flags (-in) from operands; returns false on an unknown flag.</summary>
    internal static bool Flags(IReadOnlyList<string> args, string allowed, out HashSet<char> flags, out List<string> operands)
    {
        flags = new HashSet<char>();
        operands = new List<string>();
        foreach (var arg in args)
        {
            if (arg.Length > 1 && arg[0] == '-' && operands.Count == 0)
            {
                foreach (var c in arg[1..])
                {
                    if (!allowed.Contains(c)) return false;
                    flags.Add(c);
                }
            }
            else operands.Add(arg);
        }
        return true;
    }

    /// <summary>Basic regular expressions (grep, sed without -E): ( ) | + ? { } are literal unless escaped.</summary>
    internal static string Basic(string pattern)
    {
        var result = new System.Text.StringBuilder();
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '\\' && i + 1 < pattern.Length && "()|+?{}".Contains(pattern[i + 1])) { result.Append(pattern[++i]); continue; }
            if ("()|+?{}".Contains(c)) { result.Append('\\').Append(c); continue; }
            if (c == '*' && (i == 0 || pattern[i - 1] == '^')) { result.Append("\\*"); continue; }
            result.Append(c);
        }
        return result.ToString();
    }

    private const string GrepUsage = "grep [-i] [-v] [-c] [-n] [-o] [-w] [-l] [-h] [-E] [-F] [-r] [-m N] [-A N] [-B N] [-C N] [-e] <motif> [fichier...]";

    private static ShellResult Grep(ShellInvocation invocation)
    {
        var flags = new HashSet<char>();
        var operands = new List<string>();
        string? pattern = null;
        int max = int.MaxValue, after = 0, before = 0;
        var args = invocation.Arguments;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg.Length > 1 && arg[0] == '-' && pattern is null && operands.Count == 0)
            {
                for (var k = 1; k < arg.Length; k++)
                {
                    var c = arg[k];
                    if (c is 'm' or 'A' or 'B' or 'C' or 'e')
                    {
                        var value = k + 1 < arg.Length ? arg[(k + 1)..] : i + 1 < args.Count ? args[++i] : null;
                        if (value is null) return Usage(GrepUsage);
                        if (c == 'e') pattern = value;
                        else
                        {
                            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n > MaxLineCount) return Usage(GrepUsage);
                            if (c == 'm') max = n; else if (c == 'A') after = n; else if (c == 'B') before = n; else after = before = n;
                        }
                        break;
                    }
                    if (!"ivcnowlhEFrRsH".Contains(c)) return Usage(GrepUsage);
                    flags.Add(c == 'R' ? 'r' : c);
                }
            }
            else if (pattern is null) pattern = arg;
            else operands.Add(arg);
        }
        if (pattern is null || (flags.Contains('o') && flags.Contains('v'))) return Usage(GrepUsage);
        var files = operands.ToList();
        if (flags.Contains('r'))
        {
            if (invocation.FileSystem is null) return Usage(GrepUsage);
            var expanded = new List<string>();
            foreach (var root in files.Count == 0 ? new List<string> { "." } : files)
            {
                var (walked, entries) = invocation.FileSystem.Walk(root);
                if (!walked.IsSuccess)
                {
                    if (invocation.FileSystem.Read(root).IsSuccess) { expanded.Add(root); continue; }
                    return walked;
                }
                expanded.AddRange(entries.Where(e => !e.Directory && invocation.FileSystem.Read(e.Name).IsSuccess).Select(e => e.Name));
            }
            files = expanded;
        }

        Regex regex;
        try
        {
            var options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
            if (flags.Contains('i')) options |= RegexOptions.IgnoreCase;
            var source = flags.Contains('F') ? Regex.Escape(pattern) : flags.Contains('E') ? pattern : Basic(pattern);
            regex = new Regex(source, options, RegexTimeout);
        }
        catch (ArgumentException)
        {
            if (flags.Contains('E')) return ShellResult.Fail(ShellStatus.InvalidArguments, "grep : expression régulière invalide.");
            // A basic pattern that is not a valid expression is searched as plain text, like most greps do with stray brackets.
            regex = new Regex(Regex.Escape(pattern), RegexOptions.NonBacktracking | RegexOptions.CultureInvariant |
                (flags.Contains('i') ? RegexOptions.IgnoreCase : RegexOptions.None), RegexTimeout);
        }

        var words = flags.Contains('w');
        static bool WordChar(string line, int at) => at >= 0 && at < line.Length && (char.IsLetterOrDigit(line[at]) || line[at] == '_');
        IEnumerable<Match> Hits(string line) => regex.Matches(line).Where(m =>
            !words || (m.Length > 0 && !WordChar(line, m.Index - 1) && !WordChar(line, m.Index + m.Length)));

        var output = new List<string>();
        var total = 0;
        var showNames = (files.Count > 1 || flags.Contains('r') || flags.Contains('H')) && !flags.Contains('h');
        var sources = files.Count == 0 ? new string?[] { null } : files.Cast<string?>().ToArray();
        foreach (var file in sources)
        {
            var text = Source(invocation, file is null ? Array.Empty<string>() : new[] { file }, "grep");
            if (!text.IsSuccess)
            {
                if (flags.Contains('s')) continue;
                return text;
            }
            var lines = Lines(text.Output);
            var count = 0;
            var lastPrinted = -1;
            var pendingAfter = 0;
            for (var n = 0; n < lines.Length && (count < max || pendingAfter > 0); n++)
            {
                bool hit;
                try { hit = count < max && Hits(lines[n]).Any() != flags.Contains('v'); }
                catch (RegexMatchTimeoutException) { return ShellResult.Fail(ShellStatus.InvalidArguments, "grep : motif trop coûteux."); }
                string Prefix(int line, char mark) => (showNames ? file + mark : "") + (flags.Contains('n') ? (line + 1).ToString(CultureInfo.InvariantCulture) + mark : "");
                if (!hit)
                {
                    if (pendingAfter > 0 && !flags.Contains('c') && !flags.Contains('l') && !flags.Contains('o'))
                    {
                        output.Add(Prefix(n, '-') + lines[n]);
                        lastPrinted = n;
                        pendingAfter--;
                    }
                    continue;
                }
                count++;
                if (flags.Contains('c') || flags.Contains('l')) continue;
                if ((before > 0 || after > 0) && lastPrinted >= 0 && n - before > lastPrinted + 1) output.Add("--");
                for (var b = Math.Max(lastPrinted + 1, n - before); b < n; b++) output.Add(Prefix(b, '-') + lines[b]);
                if (flags.Contains('o')) output.AddRange(Hits(lines[n]).Select(m => m.Value).Where(v => v.Length > 0).Select(v => Prefix(n, ':') + v));
                else output.Add(Prefix(n, ':') + lines[n]);
                lastPrinted = n;
                pendingAfter = after;
            }
            total += count;
            if (flags.Contains('l') && count > 0) output.Add(file ?? "(entrée standard)");
            else if (flags.Contains('c') && sources.Length > 1) output.Add($"{file}:{count}");
        }
        if (flags.Contains('c') && sources.Length == 1) return ShellResult.Ok(total.ToString(CultureInfo.InvariantCulture));
        return ShellResult.Ok(Join(output));
    }

    private static IEnumerable<string> Occurrences(string line, string pattern, StringComparison comparison)
    {
        if (pattern.Length == 0) yield break;
        for (var at = line.IndexOf(pattern, comparison); at >= 0; at = line.IndexOf(pattern, at + pattern.Length, comparison))
            yield return line.Substring(at, pattern.Length);
    }

    private static bool TryCount(IReadOnlyList<string> args, out int count, out List<string> rest)
    {
        count = 10;
        rest = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            string? value = null;
            if (arg == "-n" && i + 1 < args.Count) value = args[++i];
            else if (arg.StartsWith("-n", StringComparison.Ordinal) && arg.Length > 2) value = arg[2..];
            else if (arg.Length > 1 && arg[0] == '-' && arg[1..].All(char.IsAsciiDigit)) value = arg[1..];
            else if (arg.StartsWith('-')) return false;
            else { rest.Add(arg); continue; }
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count > MaxLineCount)
                return false;
        }
        return true;
    }

    private static ShellResult Slice(ShellInvocation invocation, string name, bool fromEnd)
    {
        if (!TryCount(invocation.Arguments, out var count, out var files) || files.Count > 1)
            return Usage($"{name} [-n N] [file]");
        var text = Source(invocation, files, name);
        if (!text.IsSuccess) return text;
        var lines = Lines(text.Output);
        return ShellResult.Ok(Join(fromEnd ? lines.Skip(Math.Max(0, lines.Length - count)) : lines.Take(count)));
    }

    private static ShellResult Sort(ShellInvocation invocation)
    {
        const string usage = "sort [-r] [-n] [-u] [-f] [-k N] [-t SEP] [file]";
        var flags = new HashSet<char>();
        var files = new List<string>();
        int key = 0;
        char? separator = null;
        var args = invocation.Arguments;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg.Length > 1 && arg[0] == '-')
            {
                for (var k = 1; k < arg.Length; k++)
                {
                    var c = arg[k];
                    if (c is 'k' or 't')
                    {
                        var value = k + 1 < arg.Length ? arg[(k + 1)..] : i + 1 < args.Count ? args[++i] : null;
                        if (value is null) return Usage(usage);
                        if (c == 't') { if (value.Length != 1) return Usage(usage); separator = value[0]; }
                        else
                        {
                            // -k2, -k2,2 and -k2n are all read as "sort on field 2".
                            var digits = new string(value.TakeWhile(char.IsAsciiDigit).ToArray());
                            if (!int.TryParse(digits, out key) || key is < 1 or > 64) return Usage(usage);
                            foreach (var extra in value[digits.Length..].Where(ch => ch is 'n' or 'r')) flags.Add(extra);
                        }
                        break;
                    }
                    if (!"rnufh".Contains(c)) return Usage(usage);
                    flags.Add(c == 'h' ? 'n' : c);
                }
            }
            else files.Add(arg);
        }
        if (files.Count > 1) return Usage(usage);
        var text = Source(invocation, files, "sort");
        if (!text.IsSuccess) return text;
        string Key(string line)
        {
            if (key == 0) return line;
            var parts = separator is null ? line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries) : line.Split(separator.Value);
            return key <= parts.Length ? string.Join(separator?.ToString() ?? " ", parts.Skip(key - 1)) : "";
        }
        var comparer = flags.Contains('f') ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        IEnumerable<string> lines = Lines(text.Output);
        IOrderedEnumerable<string> ordered = flags.Contains('n')
            ? lines.OrderBy(l => LeadingNumber(Key(l))).ThenBy(l => l, StringComparer.Ordinal)
            : lines.OrderBy(Key, comparer).ThenBy(l => l, StringComparer.Ordinal);
        lines = ordered;
        if (flags.Contains('r')) lines = lines.Reverse();
        if (flags.Contains('u')) lines = lines.Distinct(comparer);
        return ShellResult.Ok(Join(lines));
    }

    private static double LeadingNumber(string line)
    {
        var trimmed = line.TrimStart();
        var end = 0;
        while (end < trimmed.Length && (char.IsAsciiDigit(trimmed[end]) || (end == 0 && trimmed[end] == '-') || trimmed[end] == '.'))
            end++;
        return double.TryParse(trimmed[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    private static ShellResult Uniq(ShellInvocation invocation)
    {
        if (!Flags(invocation.Arguments, "cdui", out var flags, out var files) || files.Count > 1)
            return Usage("uniq [-c] [-d] [-u] [-i] [file]");
        var text = Source(invocation, files, "uniq");
        if (!text.IsSuccess) return text;
        var comparison = flags.Contains('i') ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var output = new List<string>();
        string? previous = null;
        var run = 0;
        void Flush()
        {
            if (previous is null) return;
            if (flags.Contains('d') && run < 2) return;
            if (flags.Contains('u') && run > 1) return;
            output.Add(flags.Contains('c') ? $"{run,7} {previous}" : previous);
        }
        foreach (var line in Lines(text.Output))
        {
            if (previous is not null && string.Equals(line, previous, comparison)) { run++; continue; }
            Flush();
            previous = line;
            run = 1;
        }
        Flush();
        return ShellResult.Ok(Join(output));
    }

    private static ShellResult WordCount(ShellInvocation invocation)
    {
        if (!Flags(invocation.Arguments, "lwc", out var flags, out var files) || files.Count > 1)
            return Usage("wc [-l] [-w] [-c] [file]");
        var text = Source(invocation, files, "wc");
        if (!text.IsSuccess) return text;
        var lines = Lines(text.Output).Length;
        var words = text.Output.Split(new[] { ' ', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
        var chars = text.Output.Length;
        if (flags.Count == 0) return ShellResult.Ok($"{lines} {words} {chars}");
        var parts = new List<string>();
        if (flags.Contains('l')) parts.Add(lines.ToString(CultureInfo.InvariantCulture));
        if (flags.Contains('w')) parts.Add(words.ToString(CultureInfo.InvariantCulture));
        if (flags.Contains('c')) parts.Add(chars.ToString(CultureInfo.InvariantCulture));
        return ShellResult.Ok(string.Join(" ", parts));
    }

    private static ShellResult Cut(ShellInvocation invocation)
    {
        const string usage = "cut -f LIST [-d DELIM] [file]";
        var delimiter = "\t";
        string? list = null;
        var files = new List<string>();
        var args = invocation.Arguments;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg == "-d" && i + 1 < args.Count) delimiter = args[++i];
            else if (arg.StartsWith("-d", StringComparison.Ordinal) && arg.Length > 2) delimiter = arg[2..];
            else if (arg == "-f" && i + 1 < args.Count) list = args[++i];
            else if (arg.StartsWith("-f", StringComparison.Ordinal) && arg.Length > 2) list = arg[2..];
            else if (arg.StartsWith('-')) return Usage(usage);
            else files.Add(arg);
        }
        if (list is null || delimiter.Length != 1 || files.Count > 1 || !TryFields(list, out var fields)) return Usage(usage);
        var text = Source(invocation, files, "cut");
        if (!text.IsSuccess) return text;
        var output = Lines(text.Output).Select(line =>
        {
            var parts = line.Split(delimiter[0]);
            if (parts.Length == 1) return line;
            return string.Join(delimiter, fields.Where(f => f <= parts.Length).Select(f => parts[f - 1]));
        });
        return ShellResult.Ok(Join(output));
    }

    private static bool TryFields(string list, out SortedSet<int> fields)
    {
        fields = new SortedSet<int>();
        foreach (var part in list.Split(','))
        {
            var range = part.Split('-');
            if (range.Length == 1 && int.TryParse(range[0], out var single) && single is > 0 and <= 64) fields.Add(single);
            else if (range.Length == 2 && int.TryParse(range[0], out var from) && int.TryParse(range[1], out var to) &&
                     from > 0 && to >= from && to <= 64)
                for (var f = from; f <= to; f++) fields.Add(f);
            else return false;
        }
        return fields.Count > 0;
    }
}
