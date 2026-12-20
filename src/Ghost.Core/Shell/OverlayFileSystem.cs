namespace Ghost.Core.Shell;

/// <summary>A file system the player can write to (redirections, tee, touch, cp, rm).</summary>
public interface IWritableShellFileSystem : IShellFileSystem
{
    string Home { get; }
    /// <summary>Absolute, normalised form of a path typed in the terminal.</summary>
    string Resolve(string path);
    ShellResult Write(string path, string content, bool append);
    ShellResult Remove(string path);
}

/// <summary>
/// Adds the player's own files on top of a read-only simulated system. Only the home directory and /tmp are
/// writable; evidence files can never be changed. Everything stays in memory, in the simulated world.
/// </summary>
public sealed class OverlayFileSystem : IWritableShellFileSystem
{
    public const int MaxFiles = 64;
    public const int MaxFileLength = 256 * 1024;

    private readonly IShellFileSystem _inner;
    private readonly SortedDictionary<string, string> _files = new(StringComparer.Ordinal);

    public OverlayFileSystem(IShellFileSystem inner)
    {
        _inner = inner;
        Home = inner.WorkingDirectory;
    }

    public string Home { get; }
    public string User => _inner.User;
    public string WorkingDirectory => _inner.WorkingDirectory;
    public IReadOnlyDictionary<string, string> Files => _files;

    public string Resolve(string path)
    {
        if (path == "~" || path.StartsWith("~/", StringComparison.Ordinal)) path = Home + path[1..];
        var parts = new List<string>();
        var full = path.StartsWith('/') ? path : WorkingDirectory.TrimEnd('/') + "/" + path;
        foreach (var part in full.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".") continue;
            if (part == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); continue; }
            parts.Add(part);
        }
        return "/" + string.Join("/", parts);
    }

    private static string Parent(string path) => path.LastIndexOf('/') <= 0 ? "/" : path[..path.LastIndexOf('/')];

    private bool Writable(string path)
    {
        var parent = Parent(path);
        return parent == Home || parent == "/tmp";
    }

    public ShellResult ChangeDirectory(string path) =>
        Resolve(path) == "/tmp" ? ShellResult.Fail(ShellStatus.PermissionDenied, "cd : /tmp sert aux fichiers de travail, reste dans ton dossier.") : _inner.ChangeDirectory(path);

    public ShellResult Read(string path) =>
        _files.TryGetValue(Resolve(path), out var content) ? ShellResult.Ok(content) : _inner.Read(path);

    public (ShellResult Result, IReadOnlyList<ShellEntry> Entries) List(string path)
    {
        var full = Resolve(path);
        if (_files.TryGetValue(full, out var single))
            return (ShellResult.Ok(""), new[] { Entry(full[(full.LastIndexOf('/') + 1)..], single) });
        var mine = _files.Where(f => Parent(f.Key) == full).Select(f => Entry(f.Key[(f.Key.LastIndexOf('/') + 1)..], f.Value)).ToArray();
        var (result, entries) = _inner.List(path);
        if (!result.IsSuccess) return mine.Length > 0 || full == "/tmp" ? (ShellResult.Ok(""), mine) : (result, entries);
        return (result, entries.Where(e => mine.All(m => m.Name != e.Name)).Concat(mine).OrderBy(e => e.Name, StringComparer.Ordinal).ToArray());
    }

    public (ShellResult Result, IReadOnlyList<ShellEntry> Entries) Walk(string path)
    {
        var full = Resolve(path);
        var (result, entries) = _inner.Walk(path);
        var prefix = full == "/" ? "/" : full + "/";
        var mine = _files.Where(f => f.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(f => Entry(f.Key, f.Value));
        return result.IsSuccess
            ? (result, entries.Concat(mine).OrderBy(e => e.Name, StringComparer.Ordinal).ToArray())
            : (result, entries);
    }

    private ShellEntry Entry(string name, string content) => new(name, false, 420, User, User, content.Length);

    public ShellResult Write(string path, string content, bool append)
    {
        var full = Resolve(path);
        if (_inner.Read(full).IsSuccess && !_files.ContainsKey(full))
            return ShellResult.Fail(ShellStatus.PermissionDenied, $"{path} : les preuves sont en lecture seule. Écris dans ton dossier ({Home}) ou dans /tmp.");
        if (!Writable(full))
            return ShellResult.Fail(ShellStatus.PermissionDenied, $"{path} : permission refusée. Écris dans ton dossier ({Home}) ou dans /tmp.");
        if (!_files.ContainsKey(full) && _files.Count >= MaxFiles)
            return ShellResult.Fail(ShellStatus.InvalidArguments, "Trop de fichiers personnels : supprime-en avec rm.");
        var next = append && _files.TryGetValue(full, out var existing) ? existing + content : content;
        if (next.Length > MaxFileLength) return ShellResult.Fail(ShellStatus.InvalidArguments, $"{path} : fichier trop gros pour la simulation.");
        _files[full] = next;
        return ShellResult.Ok("");
    }

    public ShellResult Remove(string path)
    {
        var full = Resolve(path);
        if (_files.Remove(full)) return ShellResult.Ok("");
        return _inner.Read(full).IsSuccess
            ? ShellResult.Fail(ShellStatus.PermissionDenied, $"rm : {path} : les preuves ne se suppriment pas.")
            : ShellResult.Fail(ShellStatus.NotFound, $"rm : {path} : fichier introuvable.");
    }
}
