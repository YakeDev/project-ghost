using Ghost.Core.Terminal;

var terminal = new VirtualTerminal();
var checks = 0;
var failures = 0;

void Check(string name, string? input, TerminalStatus status, string? expected = null)
{
    checks++;
    var result = terminal.Execute(input);
    var repeated = terminal.Execute(input);
    if (result.Status != status || (expected is not null && result.Output != expected)
        || result != repeated)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {result.Status} / {result.Output}");
    }
    else
    {
        Console.WriteLine($"PASS {name}");
    }
}

Check("pwd", "pwd", TerminalStatus.Success, "/home/operator");
Check("ls", "ls", TerminalStatus.Success, "brief.txt\nnotes.txt");
Check("relative file", "cat brief.txt", TerminalStatus.Success,
    "GHOST training environment. Observe, document, report.");
Check("absolute virtual file", "cat /home/operator/notes.txt", TerminalStatus.Success,
    "All resources in this session are simulated.");
Check("spaces", "  cat  notes.txt  ", TerminalStatus.Success,
    "All resources in this session are simulated.");
Check("help", "help", TerminalStatus.Success, "pwd\nls\ncat <file>\nhelp");
Check("unknown file", "cat missing.txt", TerminalStatus.NotFound);
Check("case sensitive", "cat Brief.txt", TerminalStatus.NotFound);
Check("fictional permission", "cat restricted.txt", TerminalStatus.PermissionDenied);
Check("absolute outside virtual tree", "cat /outside.txt", TerminalStatus.NotFound);
Check("parent traversal unsupported", "cat ../notes.txt", TerminalStatus.NotFound);
Check("host-like path not resolved", @"cat C:\ghost-sentinel.txt", TerminalStatus.NotFound);
Check("unsupported command", "echo hello", TerminalStatus.UnsupportedCommand);
Check("compound command rejected", "pwd; ls", TerminalStatus.UnsupportedCommand);
Check("extra arguments", "pwd extra", TerminalStatus.InvalidArguments);
Check("missing argument", "cat", TerminalStatus.InvalidArguments);
Check("unsupported option", "ls -l", TerminalStatus.InvalidArguments);
Check("empty input", "", TerminalStatus.InvalidInput);
Check("null input", null, TerminalStatus.InvalidInput);
Check("control character", "pwd\nls", TerminalStatus.InvalidInput);
Check("oversized input", new string('a', 257), TerminalStatus.InvalidInput);
Check("post-refusal state", "pwd", TerminalStatus.Success, "/home/operator");
Console.WriteLine($"{checks - failures}/{checks} checks passed.");
return failures == 0 ? 0 : 1;
