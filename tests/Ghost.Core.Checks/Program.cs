using Ghost.Desktop;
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

void StorageCheck(string name, Func<bool> test)
{
    checks++;
    try
    {
        if (!test()) throw new InvalidOperationException("Unexpected result.");
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {ex.Message}");
    }
}

var sandbox = Path.Combine(Path.GetTempPath(), "ghost-checks-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(sandbox);
try
{
    var saveFile = Path.Combine(sandbox, "session.json");
    var store = new SessionStore(saveFile);
    var first = new SessionSnapshot(1, new[] { "pwd" }, "first synthetic note");
    var second = new SessionSnapshot(1, new[] { "ls" }, "second synthetic note");
    StorageCheck("new session", () => !store.Load().RequiresConfirmation &&
        store.Load().Snapshot.Commands.Length == 0);
    StorageCheck("save and round trip", () => store.Save(first) &&
        store.Load().Snapshot.Note == first.Note &&
        store.Load().Snapshot.Commands.SequenceEqual(first.Commands));
    StorageCheck("previous save backup", () => store.Save(second) &&
        File.Exists(saveFile + ".bak") && store.Load().Snapshot.Note == second.Note);
    StorageCheck("reject invalid snapshot", () => !store.Save(new(2, Array.Empty<string>(), "")) &&
        store.Load().Snapshot.Note == second.Note);
    StorageCheck("reject unsupported command in save", () => !store.Save(new(1, new[] { "unknown" }, "")) &&
        store.Load().Snapshot.Note == second.Note);
    StorageCheck("restore valid backup", () =>
    {
        File.WriteAllText(saveFile, "broken");
        var recovered = store.Load();
        return !recovered.RequiresConfirmation && recovered.Snapshot.Note == first.Note;
    });
    StorageCheck("preserve valid backup when saving after recovery", () =>
    {
        if (!store.Save(second)) return false;
        File.WriteAllText(saveFile, "broken");
        return store.Load().Snapshot.Note == first.Note;
    });
    StorageCheck("invalid primary and backup request confirmation", () =>
    {
        File.WriteAllText(saveFile + ".bak", "broken");
        var recovered = store.Load();
        return recovered.RequiresConfirmation && recovered.Snapshot.Commands.Length == 0;
    });
    StorageCheck("oversize input rejected", () =>
    {
        File.WriteAllText(saveFile, new string('x', 65537));
        return store.Load().RequiresConfirmation;
    });
    StorageCheck("oversize note rejected", () => !store.Save(new(1, Array.Empty<string>(),
        new string('x', SessionStore.MaxNoteLength + 1))));
}
finally { Directory.Delete(sandbox, recursive: true); }

Console.WriteLine($"{checks - failures}/{checks} checks passed.");
return failures == 0 ? 0 : 1;
