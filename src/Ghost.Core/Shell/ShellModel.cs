namespace Ghost.Core.Shell;

public enum ShellStatus
{
    Success,
    InvalidInput,
    UnsupportedCommand,
    InvalidArguments,
    NotFound,
    PermissionDenied,
    NotDirectory,
    IsDirectory
}

public sealed record ShellResult(ShellStatus Status, string Output)
{
    public bool IsSuccess => Status == ShellStatus.Success;
    public static ShellResult Ok(string output) => new(ShellStatus.Success, output);
    public static ShellResult Fail(ShellStatus status, string output) => new(status, output);
}

/// <summary>A visible entry of the virtual file system, as ls -l shows it.</summary>
public sealed record ShellEntry(string Name, bool Directory, int Mode, string Owner, string Group, int Size);

/// <summary>
/// The simulated world as the shell sees it. Implementations resolve only virtual paths
/// and enforce their own permissions; nothing here maps to the host file system.
/// </summary>
public interface IShellFileSystem
{
    string User { get; }
    string WorkingDirectory { get; }
    ShellResult ChangeDirectory(string path);
    ShellResult Read(string path);
    (ShellResult Result, IReadOnlyList<ShellEntry> Entries) List(string path);
    /// <summary>Every entry under <paramref name="path"/> the user may traverse, sorted, with full paths as names.</summary>
    (ShellResult Result, IReadOnlyList<ShellEntry> Entries) Walk(string path);
}

/// <summary>What one pipeline stage receives.</summary>
public sealed record ShellInvocation(IReadOnlyList<string> Arguments, string? Input, IShellFileSystem? FileSystem)
{
    public bool HasInput => Input is not null;
}

public interface IShellCommand
{
    string Name { get; }
    string Usage { get; }
    ShellResult Execute(ShellInvocation invocation);
}

/// <summary>Command defined by a delegate, for mission-specific verbs.</summary>
public sealed class DelegateCommand : IShellCommand
{
    private readonly Func<ShellInvocation, ShellResult> _run;
    public string Name { get; }
    public string Usage { get; }

    public DelegateCommand(string name, string usage, Func<ShellInvocation, ShellResult> run)
    {
        Name = name;
        Usage = usage;
        _run = run;
    }

    public ShellResult Execute(ShellInvocation invocation) => _run(invocation);
}
