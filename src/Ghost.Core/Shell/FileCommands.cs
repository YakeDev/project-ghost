using System.Text.RegularExpressions;

namespace Ghost.Core.Shell;

/// <summary>Navigation and reading commands over an <see cref="IShellFileSystem"/>: pwd, whoami, ls, cd, cat, find.</summary>
public static class FileCommands
{
    public static IReadOnlyList<IShellCommand> All { get; } = new IShellCommand[]
    {
        new DelegateCommand("pwd", "pwd", i => i.Arguments.Count == 0 && i.FileSystem is not null
            ? ShellResult.Ok(i.FileSystem.WorkingDirectory) : Usage("pwd")),
        new DelegateCommand("whoami", "whoami", i => i.Arguments.Count == 0 && i.FileSystem is not null
            ? ShellResult.Ok(i.FileSystem.User) : Usage("whoami")),
        new DelegateCommand("ls", ListUsage, List),
        new DelegateCommand("cd", "cd <path>", ChangeDirectory),
        new DelegateCommand("cat", "cat [file...]", Concatenate),
        new DelegateCommand("find", "find [path] [-name PATTERN] [-type f|d]", Find)
    };

    private static ShellResult Usage(string usage) => ShellResult.Fail(ShellStatus.InvalidArguments, "usage: " + usage);

    private const string ListUsage = "ls [-lah1] [path...]";

    private static ShellResult List(ShellInvocation invocation)
    {
        if (invocation.FileSystem is null || !TextCommands.Flags(invocation.Arguments, "lah1AFtrS", out var flags, out var paths))
            return Usage(ListUsage);
        var fs = invocation.FileSystem;
        var longFormat = flags.Contains('l');
        var all = flags.Contains('a');
        if (paths.Count == 0) paths.Add(".");
        var files = new List<string>();
        var blocks = new List<(string Path, IReadOnlyList<ShellEntry> Entries)>();
        ShellResult? failure = null;
        foreach (var path in paths)
        {
            var (result, entries) = fs.List(path);
            if (result.IsSuccess) { blocks.Add((path, entries)); continue; }
            var read = fs.Read(path);
            if (read.IsSuccess)
                files.Add(longFormat
                    ? $"-rw-r--r-- {fs.User,-8} {fs.User,-8} {System.Text.Encoding.UTF8.GetByteCount(read.Output),6} {path}"
                    : path);
            else failure ??= result;
        }
        if (files.Count == 0 && blocks.Count == 0) return failure ?? Usage(ListUsage);
        var lines = new List<string>(files);
        foreach (var (path, entries) in blocks)
        {
            if (paths.Count > 1)
            {
                if (lines.Count > 0) lines.Add("");
                lines.Add(path + ":");
            }
            if (all)
                lines.AddRange(longFormat
                    ? new[] { "drwxr-xr-x " + $"{fs.User,-8} {fs.User,-8} {4096,6} .", "drwxr-xr-x " + $"{"root",-8} {"root",-8} {4096,6} .." }
                    : new[] { ".", ".." });
            lines.AddRange(longFormat ? entries.Select(Long) : entries.Select(e => e.Name));
        }
        return ShellResult.Ok(TextCommands.Join(lines));
    }

    internal static string Long(ShellEntry entry) =>
        $"{(entry.Directory ? 'd' : '-')}{Permissions(entry.Mode)} {entry.Owner,-8} {entry.Group,-8} {entry.Size,6} {entry.Name}";

    internal static string Permissions(int mode)
    {
        var chars = new char[9];
        for (var i = 0; i < 9; i++)
            chars[i] = ((mode >> (8 - i)) & 1) == 0 ? '-' : "rwx"[i % 3];
        return new string(chars);
    }

    private static ShellResult ChangeDirectory(ShellInvocation invocation)
    {
        if (invocation.FileSystem is null || invocation.Arguments.Count != 1) return Usage("cd <path>");
        var result = invocation.FileSystem.ChangeDirectory(invocation.Arguments[0]);
        return result.IsSuccess ? ShellResult.Ok("") : result;
    }

    private static ShellResult Concatenate(ShellInvocation invocation)
    {
        if (invocation.Arguments.Count == 0 && invocation.Input is not null) return ShellResult.Ok(invocation.Input);
        if (invocation.Arguments.Count == 0) return Usage("cat [file...]");
        if (invocation.FileSystem is null) return Usage("cat [file...]");
        var parts = new List<string>();
        foreach (var file in invocation.Arguments)
        {
            var read = invocation.FileSystem.Read(file);
            if (!read.IsSuccess) return read;
            parts.Add(read.Output.TrimEnd('\n'));
        }
        return ShellResult.Ok(TextCommands.Join(parts));
    }

    private static ShellResult Find(ShellInvocation invocation)
    {
        const string usage = "find [path] [-name PATTERN] [-type f|d]";
        if (invocation.FileSystem is null) return Usage(usage);
        var args = invocation.Arguments;
        var root = ".";
        Regex? name = null;
        char? type = null;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "-name" && i + 1 < args.Count) name = Glob(args[++i]);
            else if (args[i] == "-type" && i + 1 < args.Count && args[i + 1] is "f" or "d") type = args[++i][0];
            else if (i == 0 && !args[i].StartsWith('-')) root = args[i];
            else return Usage(usage);
        }
        var (result, entries) = invocation.FileSystem.Walk(root);
        if (!result.IsSuccess) return result;
        var hits = entries.Where(e =>
            (type is null || (type == 'd') == e.Directory) &&
            (name is null || name.IsMatch(e.Name[(e.Name.LastIndexOf('/') + 1)..])));
        return ShellResult.Ok(TextCommands.Join(hits.Select(e => e.Name)));
    }

    private static Regex Glob(string pattern) => new(
        "^" + Regex.Escape(pattern).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
        RegexOptions.NonBacktracking | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
}
