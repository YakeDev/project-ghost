namespace Ghost.Core.Shell;

public sealed record Completion(string Text, IReadOnlyList<string> Candidates);

/// <summary>
/// Tab completion for the simulated terminal: command names in command position, virtual paths elsewhere.
/// Completes to the longest common prefix and lists the candidates when several remain.
/// </summary>
public static class ShellCompletion
{
    public static Completion Complete(string input, IEnumerable<string> commands, IEnumerable<ShellEntry> paths, string workingDirectory)
    {
        input ??= "";
        var start = Math.Max(input.LastIndexOf(' '), input.LastIndexOf('|')) + 1;
        var head = input[..start];
        var token = input[start..];
        var commandPosition = head.TrimEnd().Length == 0 || head.TrimEnd().EndsWith('|');

        List<string> matches;
        var directories = new HashSet<string>(StringComparer.Ordinal);
        if (commandPosition)
        {
            matches = commands.Where(c => c.StartsWith(token, StringComparison.Ordinal)).Distinct().OrderBy(c => c, StringComparer.Ordinal).ToList();
        }
        else
        {
            var cwd = workingDirectory.TrimEnd('/') + "/";
            matches = new List<string>();
            foreach (var entry in paths)
            {
                var name = token.StartsWith('/') ? entry.Name
                    : entry.Name.StartsWith(cwd, StringComparison.Ordinal) ? entry.Name[cwd.Length..] : null;
                if (string.IsNullOrEmpty(name) || !name.StartsWith(token, StringComparison.Ordinal)) continue;
                // Offer the next path segment only, as a real shell does.
                var slash = name.IndexOf('/', Math.Max(token.Length, name.StartsWith('/') ? 1 : 0));
                if (slash >= 0) { name = name[..slash]; directories.Add(name); }
                else if (entry.Directory) directories.Add(name);
                if (!matches.Contains(name)) matches.Add(name);
            }
            matches.Sort(StringComparer.Ordinal);
        }

        if (matches.Count == 0) return new(input, Array.Empty<string>());
        if (matches.Count == 1)
        {
            var only = matches[0];
            return new(head + only + (directories.Contains(only) ? "/" : " "), matches);
        }
        var prefix = matches[0];
        foreach (var m in matches.Skip(1))
        {
            var i = 0;
            while (i < prefix.Length && i < m.Length && prefix[i] == m[i]) i++;
            prefix = prefix[..i];
        }
        return new(head + (prefix.Length > token.Length ? prefix : token), matches);
    }
}
