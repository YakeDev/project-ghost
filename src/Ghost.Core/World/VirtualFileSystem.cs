namespace Ghost.Core.World;

public enum WorldStatus { Success, InvalidInput, NotFound, PermissionDenied, NotDirectory, IsDirectory }
public sealed record WorldResult(WorldStatus Status, string Output)
{
    public bool IsSuccess => Status == WorldStatus.Success;
}

public sealed class VirtualIdentity
{
    private readonly HashSet<string> _groups;
    public string Name { get; }
    internal VirtualIdentity(string name, params string[] groups)
    {
        Name = name;
        _groups = new(groups, StringComparer.Ordinal);
    }
    internal bool InGroup(string group) => _groups.Contains(group);
}

internal sealed record VirtualNode(string Path, bool Directory, string Owner,
    string Group, int Mode, string Content = "");

/// <summary>Read-only synthetic POSIX-like tree. No OS path APIs, symlinks or host IO.</summary>
public sealed class VirtualFileSystem
{
    private readonly Dictionary<string, VirtualNode> _nodes;
    internal VirtualFileSystem(IEnumerable<VirtualNode> nodes) =>
        _nodes = nodes.ToDictionary(n => n.Path, StringComparer.Ordinal);

    // Permissions use the nine POSIX rwx bits; no elevated identity bypass.
    private static bool Allows(VirtualNode node, VirtualIdentity user, int bit)
    {
        var shift = node.Owner == user.Name ? 6 : user.InGroup(node.Group) ? 3 : 0;
        return ((node.Mode >> shift) & bit) != 0;
    }

    private (WorldStatus Status, VirtualNode? Node) Resolve(
        VirtualIdentity user, string cwd, string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > 256 ||
            path.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '/' or '.' or '_' or '-')))
            return (WorldStatus.InvalidInput, null);
        var current = path.StartsWith('/') ? "/" : cwd;
        if (!_nodes.ContainsKey(current)) return (WorldStatus.NotFound, null);

        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = _nodes[current];
            if (!directory.Directory) return (WorldStatus.NotDirectory, null);
            if (!Allows(directory, user, 1)) return (WorldStatus.PermissionDenied, null);
            if (part == ".") continue;
            if (part == "..")
            {
                current = current == "/" ? "/" : current[..Math.Max(1, current.LastIndexOf('/'))];
                continue;
            }
            current = current == "/" ? "/" + part : current + "/" + part;
            if (!_nodes.ContainsKey(current)) return (WorldStatus.NotFound, null);
        }
        var node = _nodes[current];
        if (path.EndsWith('/') && !node.Directory) return (WorldStatus.NotDirectory, null);
        return (WorldStatus.Success, node);
    }

    internal WorldResult List(VirtualIdentity user, string cwd, string path = ".")
    {
        var (status, node) = Resolve(user, cwd, path);
        if (node is null) return Failure(status);
        if (!node.Directory) return Failure(WorldStatus.NotDirectory);
        if (!Allows(node, user, 4) || !Allows(node, user, 1))
            return Failure(WorldStatus.PermissionDenied);
        var prefix = node.Path == "/" ? "/" : node.Path + "/";
        var children = _nodes.Keys.Where(p => p != node.Path && p.StartsWith(prefix, StringComparison.Ordinal))
            .Select(p => p[prefix.Length..]).Where(p => !p.Contains('/'))
            .OrderBy(p => p, StringComparer.Ordinal);
        return new(WorldStatus.Success, string.Join("\n", children));
    }

    internal WorldResult Read(VirtualIdentity user, string cwd, string? path)
    {
        var (status, node) = Resolve(user, cwd, path);
        if (node is null) return Failure(status);
        if (node.Directory) return Failure(WorldStatus.IsDirectory);
        if (!Allows(node, user, 4)) return Failure(WorldStatus.PermissionDenied);
        return new(WorldStatus.Success, node.Content);
    }

    internal WorldResult ChangeDirectory(VirtualIdentity user, string cwd, string? path)
    {
        var (status, node) = Resolve(user, cwd, path);
        if (node is null) return Failure(status);
        if (!node.Directory) return Failure(WorldStatus.NotDirectory);
        if (!Allows(node, user, 1)) return Failure(WorldStatus.PermissionDenied);
        return new(WorldStatus.Success, node.Path);
    }

    private static WorldResult Failure(WorldStatus status) => new(status, status switch
    {
        WorldStatus.InvalidInput => "Invalid virtual path.",
        WorldStatus.PermissionDenied => "Permission denied.",
        WorldStatus.NotDirectory => "Not a directory.",
        WorldStatus.IsDirectory => "Is a directory.",
        _ => "Virtual resource not found."
    });
}
