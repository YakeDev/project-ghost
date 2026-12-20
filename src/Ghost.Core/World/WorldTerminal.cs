using Ghost.Core.Shell;

namespace Ghost.Core.World;

/// <summary>
/// Read-only simulated shell over the virtual world: navigation, reading, find and text filters
/// joined by pipes. Built on <see cref="CommandShell"/>; never reaches the host.
/// </summary>
public sealed class WorldTerminal
{
    private readonly WorldShellFileSystem _fileSystem;
    private readonly CommandShell _shell;

    public string WorkingDirectory => _fileSystem.WorkingDirectory;

    public WorldTerminal(VirtualWorld world) : this(world.Files, world.Operator) { }

    internal WorldTerminal(VirtualFileSystem files, VirtualIdentity user, string home = "/home/operator")
    {
        _fileSystem = new WorldShellFileSystem(files, user, home);
        _shell = new CommandShell(_fileSystem, FileCommands.All.Concat(TextCommands.All));
    }

    public WorldResult Execute(string? input)
    {
        var result = _shell.Execute(input);
        return new(ToWorld(result.Status), result.Output);
    }

    internal static WorldStatus ToWorld(ShellStatus status) => status switch
    {
        ShellStatus.Success => WorldStatus.Success,
        ShellStatus.NotFound => WorldStatus.NotFound,
        ShellStatus.PermissionDenied => WorldStatus.PermissionDenied,
        ShellStatus.NotDirectory => WorldStatus.NotDirectory,
        ShellStatus.IsDirectory => WorldStatus.IsDirectory,
        _ => WorldStatus.InvalidInput
    };

    internal static ShellStatus ToShell(WorldStatus status) => status switch
    {
        WorldStatus.Success => ShellStatus.Success,
        WorldStatus.NotFound => ShellStatus.NotFound,
        WorldStatus.PermissionDenied => ShellStatus.PermissionDenied,
        WorldStatus.NotDirectory => ShellStatus.NotDirectory,
        WorldStatus.IsDirectory => ShellStatus.IsDirectory,
        _ => ShellStatus.InvalidInput
    };
}

/// <summary>Adapts the permission-checked virtual file system to the shell port.</summary>
internal sealed class WorldShellFileSystem : IShellFileSystem
{
    private readonly VirtualFileSystem _files;
    private readonly VirtualIdentity _user;

    public WorldShellFileSystem(VirtualFileSystem files, VirtualIdentity user, string home)
    {
        _files = files;
        _user = user;
        WorkingDirectory = home;
    }

    public string User => _user.Name;
    public string WorkingDirectory { get; private set; }

    public ShellResult ChangeDirectory(string path)
    {
        var result = _files.ChangeDirectory(_user, WorkingDirectory, path);
        if (result.IsSuccess) WorkingDirectory = result.Output;
        return Convert(result);
    }

    public ShellResult Read(string path) => Convert(_files.Read(_user, WorkingDirectory, path));

    public (ShellResult Result, IReadOnlyList<ShellEntry> Entries) List(string path)
    {
        var (result, entries) = _files.ListEntries(_user, WorkingDirectory, path);
        return (Convert(result), entries);
    }

    public (ShellResult Result, IReadOnlyList<ShellEntry> Entries) Walk(string path)
    {
        var (result, entries) = _files.Walk(_user, WorkingDirectory, path);
        return (Convert(result), entries);
    }

    private static ShellResult Convert(WorldResult result) => new(WorldTerminal.ToShell(result.Status), result.Output);
}
