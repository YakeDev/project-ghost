namespace Ghost.Core.Terminal;

public enum TerminalStatus
{
    Success,
    InvalidInput,
    UnsupportedCommand,
    InvalidArguments,
    NotFound,
    PermissionDenied
}

public sealed record TerminalResult(TerminalStatus Status, string Output, string? SourceId = null)
{
    public bool IsSuccess => Status == TerminalStatus.Success;
}

public sealed class VirtualTerminal
{
    public const int MaxInputLength = 256;
    public const string WorkingDirectory = "/home/operator";
    public const string Prompt = "operator@ghost:~$";

    // Synthetic fixtures, not paths or data from the host.
    private const string Brief = "GHOST training environment. Observe, document, report.";
    private const string Note = "All resources in this session are simulated.";

    public TerminalResult Execute(string? input)
    {
        if (input is null || input.Length > MaxInputLength ||
            input.Any(char.IsControl))
            return Fail(TerminalStatus.InvalidInput, "Invalid or oversized input.");

        // This spike supports a single command and unquoted space-separated
        // arguments. No shell grammar, substitution, expansion or dispatch.
        var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return Fail(TerminalStatus.InvalidInput, "Enter a command.");

        return parts[0] switch
        {
            "pwd" => parts.Length == 1
                ? Ok(WorkingDirectory) : Usage("pwd"),
            "ls" => parts.Length == 1
                ? Ok("brief.txt\nnotes.txt") : Usage("ls"),
            "cat" => parts.Length == 2
                ? ReadVirtualFile(parts[1]) : Usage("cat <file>"),
            "help" => parts.Length == 1
                ? Ok("pwd\nls\ncat <file>\nhelp") : Usage("help"),
            _ => Fail(TerminalStatus.UnsupportedCommand,
                "Command not supported. Type help.")
        };
    }

    private static TerminalResult ReadVirtualFile(string name) => name switch
    {
        "brief.txt" or "/home/operator/brief.txt" => new(TerminalStatus.Success, Brief, "doc:brief"),
        "notes.txt" or "/home/operator/notes.txt" => new(TerminalStatus.Success, Note, "doc:notes"),
        // An explicit fictional denial for exercising feedback.
        "/restricted.txt" or "restricted.txt" =>
            Fail(TerminalStatus.PermissionDenied, "Permission denied."),
        _ => Fail(TerminalStatus.NotFound, "Virtual file not found.")
    };

    private static TerminalResult Ok(string text) =>
        new(TerminalStatus.Success, text);
    private static TerminalResult Fail(TerminalStatus status, string text) =>
        new(status, text);
    private static TerminalResult Usage(string syntax) =>
        Fail(TerminalStatus.InvalidArguments, $"Usage: {syntax}");
}
