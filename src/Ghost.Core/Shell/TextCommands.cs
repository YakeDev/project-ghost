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
        new DelegateCommand("grep", "grep [-i] [-v] [-c] [-n] [-o] [-E] <pattern> [file...]", Grep),
        new DelegateCommand("head", "head [-n N] [file]", i => Slice(i, "head", fromEnd: false)),
        new DelegateCommand("tail", "tail [-n N] [file]", i => Slice(i, "tail", fromEnd: true)),
        new DelegateCommand("sort", "sort [-r] [-n] [-u] [file]", Sort),
        new DelegateCommand("uniq", "uniq [-c] [file]", Uniq),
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

    private static ShellResult Grep(ShellInvocation invocation)
    {
        const string usage = "grep [-i] [-v] [-c] [-n] [-o] [-E] <pattern> [file...]";
        if (!Flags(invocation.Arguments, "ivcnoE", out var flags, out var operands) || operands.Count == 0 ||
            (flags.Contains('o') && flags.Contains('v')))
            return Usage(usage);
        var pattern = operands[0];
        var files = operands.Skip(1).ToArray();
        Func<string, bool> matches;
        Func<string, IEnumerable<string>> parts;
        if (flags.Contains('E'))
        {
            Regex regex;
            try
            {
                var options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
                if (flags.Contains('i')) options |= RegexOptions.IgnoreCase;
                regex = new Regex(pattern, options, RegexTimeout);
            }
            catch (ArgumentException)
            {
                return ShellResult.Fail(ShellStatus.InvalidArguments, "grep : expression régulière invalide.");
            }
            matches = line => regex.IsMatch(line);
            parts = line => regex.Matches(line).Select(m => m.Value).Where(v => v.Length > 0);
        }
        else
        {
            var comparison = flags.Contains('i') ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            matches = line => pattern.Length == 0 || line.Contains(pattern, comparison);
            parts = line => Occurrences(line, pattern, comparison);
        }

        var output = new List<string>();
        var count = 0;
        var sources = files.Length == 0 ? new string?[] { null } : files;
        foreach (var file in sources)
        {
            var text = Source(invocation, file is null ? Array.Empty<string>() : new[] { file }, "grep");
            if (!text.IsSuccess) return text;
            var lines = Lines(text.Output);
            for (var n = 0; n < lines.Length; n++)
            {
                bool hit;
                try { hit = matches(lines[n]) != flags.Contains('v'); }
                catch (RegexMatchTimeoutException) { return ShellResult.Fail(ShellStatus.InvalidArguments, "grep : motif trop coûteux."); }
                if (!hit) continue;
                count++;
                var prefix = (files.Length > 1 ? file + ":" : "") + (flags.Contains('n') ? (n + 1) + ":" : "");
                if (flags.Contains('o')) output.AddRange(parts(lines[n]).Select(p => prefix + p));
                else output.Add(prefix + lines[n]);
            }
        }
        return ShellResult.Ok(flags.Contains('c') ? count.ToString(CultureInfo.InvariantCulture) : Join(output));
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
        if (!Flags(invocation.Arguments, "rnu", out var flags, out var files) || files.Count > 1)
            return Usage("sort [-r] [-n] [-u] [file]");
        var text = Source(invocation, files, "sort");
        if (!text.IsSuccess) return text;
        IEnumerable<string> lines = Lines(text.Output);
        IOrderedEnumerable<string> ordered = flags.Contains('n')
            ? lines.OrderBy(LeadingNumber).ThenBy(l => l, StringComparer.Ordinal)
            : lines.OrderBy(l => l, StringComparer.Ordinal);
        lines = ordered;
        if (flags.Contains('r')) lines = lines.Reverse();
        if (flags.Contains('u')) lines = lines.Distinct(StringComparer.Ordinal);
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
        if (!Flags(invocation.Arguments, "c", out var flags, out var files) || files.Count > 1)
            return Usage("uniq [-c] [file]");
        var text = Source(invocation, files, "uniq");
        if (!text.IsSuccess) return text;
        var output = new List<string>();
        string? previous = null;
        var run = 0;
        void Flush()
        {
            if (previous is null) return;
            output.Add(flags.Contains('c') ? $"{run,7} {previous}" : previous);
        }
        foreach (var line in Lines(text.Output))
        {
            if (line == previous) { run++; continue; }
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
