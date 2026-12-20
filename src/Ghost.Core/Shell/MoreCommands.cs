using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Ghost.Core.Shell;

/// <summary>
/// The rest of an analyst's daily toolbox, simulated: echo, awk, sed, tr, nl, rev, column, tee, less, hashes,
/// base64, file management in the player's own folder, and system information about the simulated host.
/// </summary>
public static class MoreCommands
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);
    private const RegexOptions Options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;

    public static IReadOnlyList<IShellCommand> All { get; } = new IShellCommand[]
    {
        new DelegateCommand("echo", "echo [-n] [texte...]", i => ShellResult.Ok(string.Join(" ", i.Arguments.SkipWhile(a => a == "-n")))),
        new DelegateCommand("awk", "awk [-F SEP] '[/motif/] {print $1, $3}' [fichier]", Awk),
        new DelegateCommand("sed", "sed [-n] [-E] 's/motif/remplacement/g' | '/motif/d' | '/motif/p' [fichier]", Sed),
        new DelegateCommand("tr", "tr [-d] [-s] JEU1 [JEU2]", Translate),
        new DelegateCommand("nl", "nl [fichier]", i => Map(i, "nl", lines => lines.Select((l, n) => $"{n + 1,6}\t{l}"))),
        new DelegateCommand("rev", "rev [fichier]", i => Map(i, "rev", lines => lines.Select(l => new string(l.Reverse().ToArray())))),
        new DelegateCommand("column", "column -t [-s SEP] [fichier]", Column),
        new DelegateCommand("tee", "tee [-a] fichier", Tee),
        new DelegateCommand("less", "less fichier  (affiche tout, sans pagination)", i => Map(i, "less", l => l)),
        new DelegateCommand("more", "more fichier  (affiche tout, sans pagination)", i => Map(i, "more", l => l)),
        new DelegateCommand("md5sum", "md5sum fichier", i => Hash(i, "md5sum", MD5.HashData)),
        new DelegateCommand("sha1sum", "sha1sum fichier", i => Hash(i, "sha1sum", SHA1.HashData)),
        new DelegateCommand("sha256sum", "sha256sum fichier", i => Hash(i, "sha256sum", SHA256.HashData)),
        new DelegateCommand("base64", "base64 [-d] [fichier]", Base64),
        new DelegateCommand("touch", "touch fichier", Touch),
        new DelegateCommand("rm", "rm fichier...", Remove),
        new DelegateCommand("cp", "cp source destination", Copy),
        new DelegateCommand("stat", "stat fichier", Stat),
        new DelegateCommand("file", "file fichier", Kind),
        new DelegateCommand("date", "date", _ => ShellResult.Ok("ven. 19 déc. 2026 03:47:12 CAT")),
        new DelegateCommand("uname", "uname [-a]", i => ShellResult.Ok(i.Arguments.Contains("-a")
            ? $"Linux {Host(i)} 6.8.0-ghost #1 SMP x86_64 GNU/Linux" : "Linux")),
        new DelegateCommand("hostname", "hostname", i => ShellResult.Ok(Host(i))),
        new DelegateCommand("id", "id", i => ShellResult.Ok($"uid=1000({User(i)}) gid=1000(analysts) groupes=1000(analysts),4(adm)")),
        new DelegateCommand("uptime", "uptime", _ => ShellResult.Ok(" 03:47:12 up 41 days,  6:02,  1 user,  load average: 0,12, 0,09, 0,05")),
        new DelegateCommand("true", "true", _ => ShellResult.Ok("")),
        new DelegateCommand("false", "false", _ => ShellResult.Fail(ShellStatus.InvalidArguments, ""))
    };

    private static string Host(ShellInvocation i) =>
        i.FileSystem?.Read("/etc/hostname") is { IsSuccess: true } h && h.Output.Trim().Length > 0 ? h.Output.Trim() : "soc-collecteur";

    private static string User(ShellInvocation i) => i.FileSystem?.User ?? "operator";

    private static ShellResult Usage(string usage) => ShellResult.Fail(ShellStatus.InvalidArguments, "usage: " + usage);

    private static ShellResult Map(ShellInvocation invocation, string name, Func<string[], IEnumerable<string>> map)
    {
        if (invocation.Arguments.Count > 1) return Usage(name + " [fichier]");
        var text = TextCommands.Source(invocation, invocation.Arguments, name);
        return text.IsSuccess ? ShellResult.Ok(TextCommands.Join(map(TextCommands.Lines(text.Output)))) : text;
    }

    private static Regex? Pattern(string pattern, bool extended)
    {
        try { return new Regex(extended ? pattern : TextCommands.Basic(pattern), Options, RegexTimeout); }
        catch (ArgumentException) { return null; }
    }

    // ---------- awk ----------

    private sealed record AwkProgram(Regex? Filter, bool Negate, (int Field, string Op, string Value)? Test, IReadOnlyList<string>? Print, bool End);

    private static ShellResult Awk(ShellInvocation invocation)
    {
        const string usage = "awk [-F SEP] '[/motif/] {print $1, $3}' [fichier]";
        string? separator = null;
        var rest = new List<string>();
        var args = invocation.Arguments;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "-F" && i + 1 < args.Count) separator = args[++i];
            else if (args[i].StartsWith("-F", StringComparison.Ordinal) && args[i].Length > 2) separator = args[i][2..];
            else rest.Add(args[i]);
        }
        if (rest.Count is 0 or > 2 || !TryAwk(rest[0], out var program)) return Usage(usage);
        var text = TextCommands.Source(invocation, rest.Skip(1).ToArray(), "awk");
        if (!text.IsSuccess) return text;
        var output = new List<string>();
        var lines = TextCommands.Lines(text.Output);
        var nr = 0;
        string[] Fields(string line) => separator is null
            ? line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
            : line.Split(separator == "\\t" ? "\t" : separator);
        string Value(string token, string line, string[] fields)
        {
            if (token == "$0") return line;
            if (token == "NR") return nr.ToString(CultureInfo.InvariantCulture);
            if (token == "NF") return fields.Length.ToString(CultureInfo.InvariantCulture);
            if (token == "$NF") return fields.Length > 0 ? fields[^1] : "";
            var back = Regex.Match(token, @"^\$\(NF-(\d+)\)$");
            if (back.Success)
            {
                var index = fields.Length - int.Parse(back.Groups[1].Value, CultureInfo.InvariantCulture);
                return index >= 1 && index <= fields.Length ? fields[index - 1] : "";
            }
            if (token.StartsWith('$') && int.TryParse(token[1..], out var n)) return n >= 1 && n <= fields.Length ? fields[n - 1] : "";
            return token.Trim('"');
        }
        foreach (var line in lines)
        {
            nr++;
            if (program.End) continue;
            var fields = Fields(line);
            bool selected;
            try
            {
                selected = program.Filter is null || program.Filter.IsMatch(line) != program.Negate;
            }
            catch (RegexMatchTimeoutException) { return ShellResult.Fail(ShellStatus.InvalidArguments, "awk : motif trop coûteux."); }
            if (selected && program.Test is { } test)
            {
                var left = Value("$" + test.Field, line, fields);
                selected = test.Op switch
                {
                    "==" => left == test.Value,
                    "!=" => left != test.Value,
                    "~" => left.Contains(test.Value, StringComparison.Ordinal),
                    _ => double.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) &&
                         double.TryParse(test.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var b) &&
                         test.Op switch { ">" => a > b, "<" => a < b, ">=" => a >= b, "<=" => a <= b, _ => false }
                };
            }
            if (!selected) continue;
            output.Add(program.Print is null ? line : string.Join(" ", program.Print.Select(t => Value(t, line, fields))));
        }
        if (program.End)
            output.Add(program.Print is null ? "" : string.Join(" ", program.Print.Select(t => Value(t, "", Array.Empty<string>()))));
        return ShellResult.Ok(TextCommands.Join(output));
    }

    private static readonly Regex AwkShape = new(
        @"^\s*(?:(?<end>END)|(?<neg>!)?/(?<re>(?:[^/\\]|\\.)*)/|\$(?<field>\d+)\s*(?<op>==|!=|>=|<=|>|<|~)\s*(?<val>""[^""]*""|[^\s{]+))?\s*(?:\{\s*print\s*(?<args>[^}]*)\}\s*)?$",
        RegexOptions.CultureInvariant);

    private static bool TryAwk(string source, out AwkProgram program)
    {
        program = new AwkProgram(null, false, null, null, false);
        var m = AwkShape.Match(source);
        if (!m.Success || source.Trim().Length == 0) return false;
        Regex? filter = null;
        if (m.Groups["re"].Success && (filter = Pattern(m.Groups["re"].Value, extended: true)) is null) return false;
        (int, string, string)? test = m.Groups["field"].Success
            ? (int.Parse(m.Groups["field"].Value, CultureInfo.InvariantCulture), m.Groups["op"].Value, m.Groups["val"].Value.Trim('"'))
            : null;
        IReadOnlyList<string>? print = null;
        if (m.Groups["args"].Success)
        {
            var raw = m.Groups["args"].Value.Trim();
            print = raw.Length == 0 ? null : Regex.Matches(raw, @"""[^""]*""|[^\s,]+").Select(x => x.Value).ToArray();
            if (print is not null && print.Any(t => !(t.StartsWith('"') || t is "$0" or "NR" or "NF" or "$NF" || Regex.IsMatch(t, @"^\$(\d+|\(NF-\d+\))$"))))
                return false;
        }
        else if (m.Groups["end"].Success) return false;
        program = new AwkProgram(filter, m.Groups["neg"].Success, test, print, m.Groups["end"].Success);
        return true;
    }

    // ---------- sed ----------

    private static readonly Regex SedSubstitute = new(@"^s(.)(?<re>.*?)(?<!\\)\1(?<to>.*?)(?<!\\)\1(?<flags>[gI]*)$", RegexOptions.CultureInvariant);
    private static readonly Regex SedAddress = new(@"^(?:/(?<re>(?:[^/\\]|\\.)*)/|(?<line>\d+))(?<cmd>[dp])$", RegexOptions.CultureInvariant);

    private static ShellResult Sed(ShellInvocation invocation)
    {
        const string usage = "sed [-n] [-E] 's/motif/remplacement/g' | '/motif/d' | '/motif/p' [fichier]";
        if (!TextCommands.Flags(invocation.Arguments, "nEr", out var flags, out var operands) || operands.Count is 0 or > 2) return Usage(usage);
        var extended = flags.Contains('E') || flags.Contains('r');
        var script = operands[0];
        var text = TextCommands.Source(invocation, operands.Skip(1).ToArray(), "sed");
        if (!text.IsSuccess) return text;
        var lines = TextCommands.Lines(text.Output);
        var output = new List<string>();
        try
        {
            if (SedSubstitute.Match(script) is { Success: true } s)
            {
                var options = Options | (s.Groups["flags"].Value.Contains('I') ? RegexOptions.IgnoreCase : RegexOptions.None);
                Regex regex;
                try { regex = new Regex(extended ? s.Groups["re"].Value : TextCommands.Basic(s.Groups["re"].Value), options, RegexTimeout); }
                catch (ArgumentException) { return ShellResult.Fail(ShellStatus.InvalidArguments, "sed : expression régulière invalide."); }
                var to = Regex.Replace(s.Groups["to"].Value, @"\\(\d)", "$$$1").Replace("&", "$0");
                var global = s.Groups["flags"].Value.Contains('g');
                foreach (var line in lines)
                {
                    var changed = global ? regex.Replace(line, to) : regex.Replace(line, to, 1);
                    if (!flags.Contains('n')) output.Add(changed);
                }
                return ShellResult.Ok(TextCommands.Join(output));
            }
            if (SedAddress.Match(script) is { Success: true } a)
            {
                Regex? regex = null;
                if (a.Groups["re"].Success && (regex = Pattern(a.Groups["re"].Value, extended)) is null)
                    return ShellResult.Fail(ShellStatus.InvalidArguments, "sed : expression régulière invalide.");
                var lineNumber = a.Groups["line"].Success ? int.Parse(a.Groups["line"].Value, CultureInfo.InvariantCulture) : -1;
                var delete = a.Groups["cmd"].Value == "d";
                for (var n = 0; n < lines.Length; n++)
                {
                    var hit = regex?.IsMatch(lines[n]) ?? n + 1 == lineNumber;
                    if (delete) { if (!hit) output.Add(lines[n]); }
                    else
                    {
                        if (!flags.Contains('n')) output.Add(lines[n]);
                        if (hit) output.Add(lines[n]);
                    }
                }
                return ShellResult.Ok(TextCommands.Join(output));
            }
        }
        catch (RegexMatchTimeoutException) { return ShellResult.Fail(ShellStatus.InvalidArguments, "sed : motif trop coûteux."); }
        return Usage(usage);
    }

    // ---------- tr, column ----------

    private static string Expand(string set)
    {
        set = set.Replace("[:lower:]", "a-z").Replace("[:upper:]", "A-Z").Replace("[:digit:]", "0-9").Replace("[:space:]", " \t").Replace("\\n", "\n").Replace("\\t", "\t");
        var chars = new StringBuilder();
        for (var i = 0; i < set.Length; i++)
        {
            if (i + 2 < set.Length && set[i + 1] == '-' && set[i] <= set[i + 2])
            {
                for (var c = set[i]; c <= set[i + 2]; c++) chars.Append(c);
                i += 2;
            }
            else chars.Append(set[i]);
        }
        return chars.ToString();
    }

    private static ShellResult Translate(ShellInvocation invocation)
    {
        const string usage = "tr [-d] [-s] JEU1 [JEU2]";
        if (!TextCommands.Flags(invocation.Arguments, "ds", out var flags, out var sets) || sets.Count is 0 or > 2 || invocation.Input is null)
            return Usage(usage);
        var from = Expand(sets[0]);
        var to = sets.Count == 2 ? Expand(sets[1]) : "";
        var result = new StringBuilder();
        foreach (var c in invocation.Input)
        {
            var index = from.IndexOf(c);
            char? next = index < 0 ? c : flags.Contains('d') ? null : to.Length == 0 ? c : to[Math.Min(index, to.Length - 1)];
            if (next is null) continue;
            if (flags.Contains('s') && result.Length > 0 && result[^1] == next && (to.Length > 0 ? to : from).Contains(next.Value)) continue;
            result.Append(next.Value);
        }
        return ShellResult.Ok(result.ToString().TrimEnd('\n'));
    }

    private static ShellResult Column(ShellInvocation invocation)
    {
        const string usage = "column -t [-s SEP] [fichier]";
        string? separator = null;
        var files = new List<string>();
        var table = false;
        var args = invocation.Arguments;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "-t") table = true;
            else if (args[i] == "-s" && i + 1 < args.Count) separator = args[++i];
            else if (args[i].StartsWith('-')) return Usage(usage);
            else files.Add(args[i]);
        }
        if (!table || files.Count > 1) return Usage(usage);
        var text = TextCommands.Source(invocation, files, "column");
        if (!text.IsSuccess) return text;
        var rows = TextCommands.Lines(text.Output).Select(l => separator is null
            ? l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
            : l.Split(separator)).ToArray();
        var widths = new int[rows.Length == 0 ? 0 : rows.Max(r => r.Length)];
        foreach (var row in rows) for (var c = 0; c < row.Length; c++) widths[c] = Math.Max(widths[c], row[c].Length);
        return ShellResult.Ok(TextCommands.Join(rows.Select(r => string.Join("  ", r.Select((v, c) => c == r.Length - 1 ? v : v.PadRight(widths[c]))))));
    }

    // ---------- files ----------

    private static IWritableShellFileSystem? Writable(ShellInvocation i) => i.FileSystem as IWritableShellFileSystem;

    private static ShellResult Tee(ShellInvocation invocation)
    {
        var append = invocation.Arguments.Contains("-a");
        var files = invocation.Arguments.Where(a => a != "-a").ToArray();
        if (files.Length != 1 || invocation.Input is null || Writable(invocation) is not { } fs) return Usage("tee [-a] fichier");
        var written = fs.Write(files[0], invocation.Input + "\n", append);
        return written.IsSuccess ? ShellResult.Ok(invocation.Input) : written;
    }

    private static ShellResult Touch(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count == 0 || Writable(invocation) is not { } fs) return Usage("touch fichier");
        foreach (var file in invocation.Arguments)
        {
            if (fs.Read(file).IsSuccess) continue;
            var written = fs.Write(file, "", append: true);
            if (!written.IsSuccess) return written;
        }
        return ShellResult.Ok("");
    }

    private static ShellResult Remove(ShellInvocation invocation)
    {
        var files = invocation.Arguments.Where(a => a is not "-f" and not "-i").ToArray();
        if (files.Length == 0 || Writable(invocation) is not { } fs) return Usage("rm fichier...");
        foreach (var file in files)
        {
            var removed = fs.Remove(file);
            if (!removed.IsSuccess) return removed;
        }
        return ShellResult.Ok("");
    }

    private static ShellResult Copy(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count != 2 || Writable(invocation) is not { } fs) return Usage("cp source destination");
        var read = fs.Read(invocation.Arguments[0]);
        if (!read.IsSuccess) return read;
        var target = invocation.Arguments[1];
        var (listed, entries) = fs.List(target);
        if (listed.IsSuccess && entries.Count > 0 || target.EndsWith('/') || target is "." or "~")
            target = target.TrimEnd('/') + "/" + invocation.Arguments[0][(invocation.Arguments[0].LastIndexOf('/') + 1)..];
        return fs.Write(target, read.Output, append: false);
    }

    private static ShellResult Stat(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count != 1 || invocation.FileSystem is null) return Usage("stat fichier");
        var path = invocation.Arguments[0];
        var (result, entries) = invocation.FileSystem.List(path);
        var name = path[(path.TrimEnd('/').LastIndexOf('/') + 1)..];
        var entry = entries.FirstOrDefault(e => e.Name == name) ?? (entries.Count == 1 ? entries[0] : null);
        if (!result.IsSuccess || entry is null)
        {
            var parent = path.Contains('/') ? path[..Math.Max(1, path.LastIndexOf('/'))] : ".";
            (result, entries) = invocation.FileSystem.List(parent);
            entry = entries.FirstOrDefault(e => e.Name == name);
            if (entry is null) return result.IsSuccess ? ShellResult.Fail(ShellStatus.NotFound, $"stat : {path} : introuvable.") : result;
        }
        return ShellResult.Ok(
            $"  Fichier : {path}\n" +
            $"   Taille : {entry.Size,-10} Type : {(entry.Directory ? "répertoire" : "fichier")}\n" +
            $"   Accès : ({Convert.ToString(entry.Mode, 8).PadLeft(4, '0')}/{(entry.Directory ? 'd' : '-')}{FileCommands.Permissions(entry.Mode)})  Propriétaire : {entry.Owner}  Groupe : {entry.Group}");
    }

    private static ShellResult Kind(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count != 1 || invocation.FileSystem is null) return Usage("file fichier");
        var read = invocation.FileSystem.Read(invocation.Arguments[0]);
        if (!read.IsSuccess) return read.Status == ShellStatus.IsDirectory ? ShellResult.Ok($"{invocation.Arguments[0]}: directory") : read;
        var text = read.Output;
        var kind = text.Length == 0 ? "empty"
            : text.StartsWith("#!", StringComparison.Ordinal) ? "script, ASCII text executable"
            : text.TrimStart().StartsWith('{') ? "JSON data"
            : text.Any(c => c > 127) ? "UTF-8 Unicode text" : "ASCII text";
        return ShellResult.Ok($"{invocation.Arguments[0]}: {kind}");
    }

    // ---------- hashes, base64 ----------

    private static ShellResult Hash(ShellInvocation invocation, string name, Func<byte[], byte[]> hash)
    {
        if (invocation.Arguments.Count == 0)
            return invocation.Input is null ? Usage(name + " fichier") : ShellResult.Ok(Convert.ToHexStringLower(hash(Encoding.UTF8.GetBytes(invocation.Input + "\n"))) + "  -");
        if (invocation.FileSystem is null) return Usage(name + " fichier");
        var lines = new List<string>();
        foreach (var file in invocation.Arguments)
        {
            var read = invocation.FileSystem.Read(file);
            if (!read.IsSuccess) return read;
            lines.Add($"{Convert.ToHexStringLower(hash(Encoding.UTF8.GetBytes(read.Output)))}  {file}");
        }
        return ShellResult.Ok(TextCommands.Join(lines));
    }

    private static ShellResult Base64(ShellInvocation invocation)
    {
        if (!TextCommands.Flags(invocation.Arguments, "d", out var flags, out var files) || files.Count > 1) return Usage("base64 [-d] [fichier]");
        var text = TextCommands.Source(invocation, files, "base64");
        if (!text.IsSuccess) return text;
        if (!flags.Contains('d')) return ShellResult.Ok(Convert.ToBase64String(Encoding.UTF8.GetBytes(text.Output + "\n")));
        try { return ShellResult.Ok(Encoding.UTF8.GetString(Convert.FromBase64String(text.Output.Trim())).TrimEnd('\n')); }
        catch (FormatException) { return ShellResult.Fail(ShellStatus.InvalidArguments, "base64 : entrée invalide."); }
    }
}
